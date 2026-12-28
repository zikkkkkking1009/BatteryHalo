using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // Logitech HID++ 2.0（Unifying / Bolt / Lightspeed 接收器 + 直连设备）
        // ==================================================================
        private const ushort LogitechVid = 0x046D;
        private const byte LgSoftwareId = 0x0B;

        private static readonly object LgSlotsLock = new object();
        private static readonly Dictionary<string, HashSet<byte>> LgKnownSlots =
            new Dictionary<string, HashSet<byte>>(StringComparer.OrdinalIgnoreCase);
        private static DateTime LgLastFullProbe = DateTime.MinValue;

        public static void RequestFullDeviceProbe()
        {
            lock (LgSlotsLock) { LgLastFullProbe = DateTime.MinValue; }
        }

        private static bool IsKnownLogitechHeadsetPid(ushort pid)
        {
            switch (pid)
            {
                case 0x0A66: // G533
                case 0x0AC4: // G535
                case 0x0AB5: case 0x0AFE: case 0x0B1F: // G733
                case 0x0A5B: case 0x0A5C: // G933
                case 0x0A87: case 0x0A89: // G935
                case 0x0AA7: case 0x0AAA: case 0x0ABA: case 0x0AFB: case 0x0AFC: // G Pro / Pro X / Pro X2
                    return true;
                default:
                    return false;
            }
        }

        private static void ScanLogitech(List<HidIface> ifaces, List<DeviceInfo> output)
        {
            if (ifaces == null || ifaces.Count == 0) return;

            var groups = new Dictionary<string, List<HidIface>>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in ifaces)
            {
                if (i.Vid != LogitechVid) continue;
                if (i.OutLen < 7) continue;
                if (i.UsagePage < 0xFF00 && !(IsKnownLogitechHeadsetPid(i.Pid) && i.UsagePage == 0x000C)) continue;
                if (i.Path.IndexOf("bth", StringComparison.OrdinalIgnoreCase) >= 0) continue; // 蓝牙走 WinRT 路径

                List<HidIface> lst;
                if (!groups.TryGetValue(i.GroupKey, out lst))
                {
                    lst = new List<HidIface>();
                    groups[i.GroupKey] = lst;
                }
                lst.Add(i);
            }

            foreach (var kv in groups)
            {
                var ifs = kv.Value;

                // 优先长报文接口（读名字更省请求）
                HidIface target = null;
                foreach (var i in ifs) { if (i.OutLen >= 20) { target = i; break; } }
                if (target == null) target = ifs[0];

                string product = "";
                foreach (var i in ifs) { if (!string.IsNullOrEmpty(i.Product)) { product = i.Product; break; } }

                bool receiver = IsLogitechReceiver(product);

                if (receiver)
                {
                    bool fullProbe;
                    HashSet<byte> known;
                    lock (LgSlotsLock)
                    {
                        fullProbe = (DateTime.Now - LgLastFullProbe).TotalMinutes >= 10;
                        if (!LgKnownSlots.TryGetValue(kv.Key, out known))
                        {
                            known = new HashSet<byte>();
                            LgKnownSlots[kv.Key] = known;
                        }
                        if (fullProbe)
                        {
                            LgLastFullProbe = DateTime.Now;
                            known.Clear();
                        }
                    }

                    var indexes = new List<byte>();
                    if (fullProbe)
                    {
                        for (byte idx = 1; idx <= 6; idx++) indexes.Add(idx);
                    }
                    else
                    {
                        foreach (byte idx in known) indexes.Add(idx);
                        // 已知槽位为空时也探测一次 1 号，防止漏掉首次出现的单设备接收器
                        if (indexes.Count == 0) indexes.Add(1);
                    }

                    foreach (byte idx in indexes)
                    {
                        if (!AddLogitechDevice(target, idx, output)) continue;
                        lock (LgSlotsLock) known.Add(idx);
                    }
                }
                else
                {
                    // 直连（USB 线 / 自带接收器模拟的直连）通常使用 0xFF
                    if (!AddLogitechDevice(target, 0xFF, output))
                    {
                        // 产品名没写 Receiver 的接收器：退回槽位探测
                        for (byte idx = 1; idx <= 6; idx++)
                        {
                            AddLogitechDevice(target, idx, output);
                        }
                    }
                }
            }
        }

        private static bool IsLogitechReceiver(string product)
        {
            if (string.IsNullOrEmpty(product)) return false;
            string p = product.ToLowerInvariant();
            return p.Contains("receiver") || p.Contains("unifying") || p.Contains("bolt") ||
                   p.Contains("lightspeed") || p.Contains("nano") || p.Contains("接收器");
        }

        private static bool AddLogitechDevice(HidIface iface, byte index, List<DeviceInfo> output)
        {
            if (!LgDevicePresent(iface, index)) return false;

            int level;
            bool charging;
            if (!LgReadBattery(iface, index, out level, out charging)) return false;
            if (level <= 0 || level > 100) return false;

            string name = LgReadName(iface, index);
            string kind = LgReadKind(iface, index);

            string type, category;
            if (!string.IsNullOrEmpty(kind))
            {
                type = kind;
                category = CategoryForType(kind);
            }
            else
            {
                Classify(name, out type, out category);
            }

            if (string.IsNullOrEmpty(name))
            {
                string prodName = CleanName(iface.Product);
                if (!string.IsNullOrEmpty(prodName)) name = prodName;
                else name = "Logitech 设备 " + index;
                if (type == "other")
                {
                    if (IsKnownLogitechHeadsetPid(iface.Pid)) { type = "headphone"; category = "无线耳机"; }
                    else { type = "mouse"; category = "无线鼠标"; }
                }
            }
            else if (type == "other" && IsKnownLogitechHeadsetPid(iface.Pid))
            {
                type = "headphone";
                category = "无线耳机";
            }

            var d = new DeviceInfo();
            d.Id = "lg:" + iface.GroupKey + ":" + index;
            d.Name = CleanName(name);
            d.BatteryLevel = level;
            d.IsCharging = charging;
            d.Transport = "2.4GHz";
            d.DeviceType = type == "other" ? "mouse" : type;
            d.CategoryName = string.IsNullOrEmpty(category) ? "无线外设" : category;
            d.UpdateTime = DateTime.Now;
            output.Add(d);
            return true;
        }

        private static string CategoryForType(string type)
        {
            switch (type)
            {
                case "keyboard": return "无线键盘";
                case "mouse": return "无线鼠标";
                case "headphone": return "无线耳机";
                case "gamepad": return "游戏手柄";
                default: return "无线外设";
            }
        }

        private static bool LgDevicePresent(HidIface iface, byte devIndex)
        {
            // Root.GetFeature(0x0000)：能回包就说明该槽位/直连设备在线
            byte[] resp = LgRequest(iface, devIndex, 0x00, 0x00, new byte[] { 0x00, 0x00 }, 260);
            return resp != null && resp.Length >= 5;
        }

        private static byte[] LgRequest(HidIface iface, byte devIndex, byte featureIndex, byte function, byte[] parameters, int timeoutMs)
        {
            int size = iface.OutLen >= 20 ? 20 : (iface.OutLen >= 7 ? 7 : 0);
            if (size == 0) return null;

            byte[] request = new byte[size];
            request[0] = (byte)(size == 20 ? 0x11 : 0x10);
            request[1] = devIndex;
            request[2] = featureIndex;
            request[3] = (byte)(((function & 0x0F) << 4) | LgSoftwareId);

            int maxParams = size - 4;
            if (parameters != null)
            {
                for (int i = 0; i < parameters.Length && i < maxParams; i++)
                    request[4 + i] = parameters[i];
            }

            byte[] resp = Query(iface, request, timeoutMs, true);
            if (resp == null || resp.Length < 5) return null;
            return resp;
        }

        private static int LgGetFeature(HidIface iface, byte devIndex, int featureId)
        {
            byte[] resp = LgRequest(iface, devIndex, 0x00, 0x00,
                new byte[] { (byte)(featureId >> 8), (byte)(featureId & 0xFF) }, 320);
            if (resp == null) return -1;   // 槽位没有设备 / 超时
            return resp[4];                // 0 = 设备不支持该 feature
        }

        private static bool LgReadBattery(HidIface iface, byte devIndex, out int level, out bool charging)
        {
            level = 0;
            charging = false;

            int feature = LgGetFeature(iface, devIndex, 0x1004);
            if (feature > 0)
            {
                byte[] r = LgRequest(iface, devIndex, (byte)feature, 0x01, null, 320);
                int mapped;
                bool chg;
                if (TryParseUnifiedBattery(r, out mapped, out chg))
                {
                    level = mapped;
                    charging = chg;
                    return true;
                }
            }

            feature = LgGetFeature(iface, devIndex, 0x1000);
            if (feature > 0)
            {
                byte[] r = LgRequest(iface, devIndex, (byte)feature, 0x00, null, 320);
                int mapped;
                bool chg;
                if (TryParseBatteryStatus(r, out mapped, out chg))
                {
                    level = mapped;
                    charging = chg;
                    return true;
                }
            }

            feature = LgGetFeature(iface, devIndex, 0x1001);
            if (feature > 0)
            {
                byte[] r = LgRequest(iface, devIndex, (byte)feature, 0x00, null, 320);
                if (r != null && r.Length >= 7)
                {
                    int millivolt = (r[4] << 8) | r[5];
                    int flags = r[6];
                    int mapped = EstimatePercentFromVoltage(millivolt);
                    if (mapped > 0)
                    {
                        level = mapped;
                        charging = (flags & 0x80) != 0;
                        return true;
                    }
                }
            }

            feature = LgGetFeature(iface, devIndex, 0x1F20);
            if (feature > 0)
            {
                byte[] r = LgRequest(iface, devIndex, (byte)feature, 0x00, null, 320);
                int mapped;
                bool chg;
                if (TryParseLogitechAdcBattery(r, out mapped, out chg))
                {
                    level = mapped;
                    charging = chg;
                    return true;
                }
            }

            return false;
        }

        internal static bool TryParseLogitechAdcBattery(byte[] r, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (r == null || r.Length < 7) return false;

            int state = r[6];
            if (state != 0x01 && state != 0x03) return false; // 0x00 = offline / invalid

            int millivolt = (r[4] << 8) | r[5];
            if (millivolt < 3400 || millivolt > 4500) return false;

            int mapped = EstimatePercentFromVoltage(millivolt);
            if (mapped < 1 || mapped > 100) return false;

            level = mapped;
            charging = state == 0x03;
            return true;
        }

        internal static bool TryParseUnifiedBattery(byte[] r, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (r == null || r.Length < 7) return false;

            int discharge = r[4];
            int approx = r[5];
            int status = r[6];

            if (discharge >= 1 && discharge <= 100) level = discharge;
            else if (approx == 8) level = 90;
            else if (approx == 4) level = 50;
            else if (approx == 2) level = 20;
            else if (approx == 1) level = 5;

            if (level <= 0) return false;
            charging = status >= 1 && status <= 4;
            return true;
        }

        internal static bool TryParseBatteryStatus(byte[] r, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (r == null || r.Length < 7) return false;

            int raw = r[4];
            int status = r[6];

            if (raw >= 1 && raw <= 100)
            {
                level = raw;
            }
            else if (status == 3)
            {
                level = 90;          // FULL
            }
            else if (status == 1 || status == 2)
            {
                level = 50;
            }
            else if (status == 4)
            {
                level = 20;
            }

            if (level <= 0) return false;
            charging = status >= 1 && status <= 4;
            return true;
        }

        internal static int EstimatePercentFromVoltage(int millivolt)
        {
            int[] volts = { 4186, 4067, 3989, 3922, 3859, 3811, 3778, 3751, 3717, 3671, 3646, 3579, 3500 };
            int[] pct = { 100, 90, 80, 70, 60, 50, 40, 30, 20, 10, 5, 2, 0 };

            if (millivolt >= volts[0]) return 100;
            if (millivolt <= volts[volts.Length - 1]) return 0;

            for (int i = 0; i < volts.Length - 1; i++)
            {
                if (millivolt <= volts[i] && millivolt >= volts[i + 1])
                {
                    double ratio = (double)(millivolt - volts[i + 1]) / (volts[i] - volts[i + 1]);
                    return (int)Math.Round(pct[i + 1] + ratio * (pct[i] - pct[i + 1]));
                }
            }
            return 0;
        }

        private static string LgReadName(HidIface iface, byte devIndex)
        {
            string name = TryReadNameFeature(iface, devIndex, 0x0005);
            if (!string.IsNullOrEmpty(name)) return name;

            name = TryReadNameFeature(iface, devIndex, 0x0007);
            return name;
        }

        private static string TryReadNameFeature(HidIface iface, byte devIndex, int nameFeatureId)
        {
            int feature = LgGetFeature(iface, devIndex, nameFeatureId);
            if (feature <= 0) return null;

            byte[] head = LgRequest(iface, devIndex, (byte)feature, 0x00, null, 320);
            if (head == null) return null;

            int length = head[4];
            if (length <= 0 || length > 64) return null;

            bool friendly = nameFeatureId == 0x0007;
            int size = iface.OutLen >= 20 ? 20 : 7;
            int capacity = size - (friendly ? 5 : 4);

            var bytes = new List<byte>();
            int guard = 0;

            while (bytes.Count < length && guard++ < 6)
            {
                byte[] chunk = LgRequest(iface, devIndex, (byte)feature, 0x01,
                    new byte[] { (byte)bytes.Count }, 320);
                if (chunk == null) break;

                int start = friendly ? 5 : 4;
                int copied = 0;
                for (int i = start; i < chunk.Length && bytes.Count < length && copied < capacity; i++, copied++)
                    bytes.Add(chunk[i]);

                if (copied == 0) break;
            }

            if (bytes.Count == 0) return null;

            try
            {
                string text = Encoding.UTF8.GetString(bytes.ToArray()).Trim('\0', ' ');
                return string.IsNullOrEmpty(text) ? null : text;
            }
            catch { return null; }
        }

        private static string LgReadKind(HidIface iface, byte devIndex)
        {
            int feature = LgGetFeature(iface, devIndex, 0x0005);
            if (feature <= 0) return null;

            byte[] resp = LgRequest(iface, devIndex, (byte)feature, 0x02, null, 320);
            if (resp == null) return null;

            switch (resp[4])
            {
                case 0x00: return "keyboard";
                case 0x02: return "keyboard";   // numpad
                case 0x03: return "mouse";
                case 0x05: return "mouse";      // trackball
                case 0x06: return "other";      // presenter
                default: return null;
            }
        }
    }
}
