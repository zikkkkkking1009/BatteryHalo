using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // 对外入口：蓝牙/BLE 与 HID/XInput 双路并行扫描
        // 同名设备优先级：2.4GHz > HID > XInput > 蓝牙
        // ==================================================================
        public static List<DeviceInfo> ScanAll()
        {
            var btList = new List<DeviceInfo>();
            var hidList = new List<DeviceInfo>();

            Task btTask = Task.Factory.StartNew(delegate
            {
                try { ScanBluetooth(btList); }
                catch (Exception ex) { Log.Warn("ScanBluetooth", ex); }
            });

            Task hidTask = Task.Factory.StartNew(delegate
            {
                List<HidIface> ifaces = null;
                try { ifaces = EnumerateHidInterfaces(); }
                catch (Exception ex) { Log.Warn("EnumerateHidInterfaces", ex); ifaces = new List<HidIface>(); }

                try { ScanAsusHid(ifaces, hidList); }
                catch (Exception ex) { Log.Warn("ScanAsusHid", ex); }

                try { ScanCompxHid(ifaces, hidList); }
                catch (Exception ex) { Log.Warn("ScanCompxHid", ex); }

                try { ScanLogitech(ifaces, hidList); }
                catch (Exception ex) { Log.Warn("ScanLogitech", ex); }

                try { ScanRazerHid(ifaces, hidList); }
                catch (Exception ex) { Log.Warn("ScanRazerHid", ex); }

                try { ScanHeadsetsHid(ifaces, hidList); }
                catch (Exception ex) { Log.Warn("ScanHeadsetsHid", ex); }

                try { ScanPlayStationHid(ifaces, hidList); }
                catch (Exception ex) { Log.Warn("ScanPlayStationHid", ex); }

                try { ScanStandardHidBattery(ifaces, hidList); }
                catch (Exception ex) { Log.Warn("ScanStandardHidBattery", ex); }

                try { ScanXInput(hidList); }
                catch (Exception ex) { Log.Warn("ScanXInput", ex); }
            });

            try { Task.WaitAll(btTask, hidTask); }
            catch (Exception ex) { Log.Warn("ScanAll.WaitAll", ex); }

            var list = new List<DeviceInfo>(hidList.Count + btList.Count);
            list.AddRange(hidList);
            list.AddRange(btList);

            var byKey = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();

            foreach (var d in list)
            {
                string key = NormalizeName(d.Name) + "|" + d.DeviceType;
                DeviceInfo existing;
                if (byKey.TryGetValue(key, out existing))
                {
                    if (TransportRank(d.Transport) > TransportRank(existing.Transport))
                    {
                        byKey[key] = d;
                    }
                    continue;
                }
                byKey[key] = d;
                order.Add(key);
            }

            var result = new List<DeviceInfo>(order.Count);
            foreach (var key in order)
            {
                result.Add(byKey[key]);
            }

            result.Sort(delegate(DeviceInfo a, DeviceInfo b)
            {
                if (a.Priority != b.Priority) return a.Priority.CompareTo(b.Priority);
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }

        private static int TransportRank(string transport)
        {
            if (transport == "2.4GHz") return 4;
            if (transport == "HID") return 3;
            if (transport == "XInput") return 2;
            return 1;
        }

        private static string NormalizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            string cleaned = Regex.Replace(name, @"\s+(3\.0|4\.0|5\.0)\s*$", "", RegexOptions.IgnoreCase);
            return Regex.Replace(cleaned.ToLowerInvariant(), @"[\s\-_]+", "");
        }
    }
}
