using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        private class PnpDevice
        {
            public string InstanceId;
            public uint DevInst;
            public string Name;
            public string DeviceDesc;
            public string Class;
            public string ParentId;
            public int? Battery;
            public bool Started;
        }

        private class BtGroup
        {
            public string Mac;
            public bool Le;
            public string Name;
            public int? Battery;
            public bool AncestorStarted;
            public bool HasKeyboardClass;
            public bool HasMouseClass;
            public bool HasAudioClass;
            public bool HasGamepadClass;
            public bool HasHidClass;
        }

        // ==================================================================
        // 通用蓝牙/BLE 扫描：按 PnP 硬件类 + 电池属性识别，支持多电池 GATT
        // ==================================================================
        private static List<BtGroup> CollectBluetoothGroups()
        {
            var result = new List<BtGroup>();
            var devices = EnumeratePnp();
            if (devices.Count == 0) return result;

            var byId = new Dictionary<string, PnpDevice>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in devices) byId[d.InstanceId] = d;

            var paired = GetPairedDevices();
            var groups = new Dictionary<string, BtGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (var dev in devices)
            {
                BtGroup info;
                string mac;
                bool le;
                if (!TryFindBtAncestor(dev, byId, out info, out mac, out le)) continue;

                BtGroup group;
                if (!groups.TryGetValue(mac, out group))
                {
                    group = new BtGroup();
                    group.Mac = mac;
                    group.Le = le;
                    group.Name = CleanName(info.Name);
                    group.AncestorStarted = info.AncestorStarted;
                    groups[mac] = group;
                }

                string cls = (dev.Class ?? "").Trim().ToLowerInvariant();
                string desc = (dev.DeviceDesc ?? "").ToLowerInvariant();
                if (cls == "keyboard") group.HasKeyboardClass = true;
                else if (cls == "mouse") group.HasMouseClass = true;
                else if (cls == "audioendpoint" || cls == "media" || cls == "audioprocessingobject") group.HasAudioClass = true;
                else if (cls == "xboxcomposite" || desc.Contains("gamepad") || desc.Contains("controller") ||
                         desc.Contains("xbox") || desc.Contains("dualsense"))
                {
                    group.HasGamepadClass = true;
                }
                else if (cls == "hidclass") group.HasHidClass = true;

                if (dev.Battery.HasValue)
                {
                    int b = dev.Battery.Value;
                    if (b >= 0 && b <= 100 && (!group.Battery.HasValue || (group.Battery.Value == 0 && b > 0)))
                    {
                        group.Battery = b;
                    }
                }
            }

            foreach (var kv in groups)
            {
                var g = kv.Value;
                if (string.IsNullOrEmpty(g.Name) || g.Name == "蓝牙设备" || g.Name == "Bluetooth Device" || g.Name == "蓝牙 LE 设备")
                {
                    string pairedName;
                    if (paired.TryGetValue(g.Mac, out pairedName)) g.Name = CleanName(pairedName);
                }
                if (string.IsNullOrEmpty(g.Name)) g.Name = "蓝牙设备";
                result.Add(g);
            }

            return result;
        }

        private static void ScanBluetooth(List<DeviceInfo> output)
        {
            var groups = CollectBluetoothGroups();
            foreach (var g in groups)
            {
                string type, category;
                if (!ResolveBluetoothKind(
                    g.Name,
                    g.HasKeyboardClass,
                    g.HasMouseClass,
                    g.HasAudioClass,
                    g.HasGamepadClass,
                    g.HasHidClass,
                    g.Battery.HasValue,
                    out type,
                    out category))
                {
                    continue;
                }

                BluetoothLEDevice leDev = null;
                try
                {
                    bool connected = ResolveBtConnection(g, out leDev);
                    if (!connected) continue;

                    int? battery = g.Battery;
                    try
                    {
                        if (g.Le && leDev != null)
                        {
                            int? live = ReadBleBattery(leDev);
                            if (live.HasValue) battery = live.Value;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("ScanBluetooth.ReadBleBattery", ex);
                    }

                    if (battery.HasValue && (battery.Value < 0 || battery.Value > 100)) battery = null;

                    var di = new DeviceInfo();
                    di.Id = "bt:" + g.Mac;
                    di.Name = g.Name;
                    di.BatteryLevel = battery;
                    di.IsCharging = false;
                    di.Transport = "蓝牙";
                    di.DeviceType = type;
                    di.CategoryName = category;
                    di.UpdateTime = DateTime.Now;
                    output.Add(di);
                }
                finally
                {
                    if (leDev != null)
                    {
                        try { leDev.Dispose(); } catch { }
                    }
                }
            }
        }

        private static bool TryFindBtAncestor(PnpDevice dev, Dictionary<string, PnpDevice> byId, out BtGroup info, out string mac, out bool le)
        {
            info = null;
            mac = null;
            le = false;

            PnpDevice cur = dev;
            for (int depth = 0; depth < 12 && cur != null; depth++)
            {
                Match m = BtInstanceRegex.Match(cur.InstanceId ?? "");
                if (m.Success)
                {
                    mac = m.Groups[2].Value.ToLowerInvariant();
                    le = m.Groups[1].Value.Equals("BTHLE", StringComparison.OrdinalIgnoreCase);
                    info = new BtGroup();
                    info.Mac = mac;
                    info.Le = le;
                    info.Name = string.IsNullOrEmpty(cur.Name) ? cur.DeviceDesc : cur.Name;
                    info.AncestorStarted = cur.Started;
                    return true;
                }

                if (string.IsNullOrEmpty(cur.ParentId)) break;
                PnpDevice parent;
                if (!byId.TryGetValue(cur.ParentId, out parent)) break;
                cur = parent;
            }
            return false;
        }

        private static bool ResolveBtConnection(BtGroup g, out BluetoothLEDevice connectedLeDev)
        {
            connectedLeDev = null;

            ulong address;
            if (!ulong.TryParse(g.Mac, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address))
                return g.AncestorStarted;

            bool resolved = false;
            bool connected = false;

            try
            {
                if (g.Le)
                {
                    var dev = AwaitOp(BluetoothLEDevice.FromBluetoothAddressAsync(address), 2500);
                    if (dev != null)
                    {
                        resolved = true;
                        connected = dev.ConnectionStatus == BluetoothConnectionStatus.Connected;
                        if (connected) connectedLeDev = dev;
                        else dev.Dispose();
                    }
                }

                if (!resolved || (!connected && !g.Le))
                {
                    var cdev = AwaitOp(BluetoothDevice.FromBluetoothAddressAsync(address), 2500);
                    if (cdev != null)
                    {
                        resolved = true;
                        connected = cdev.ConnectionStatus == BluetoothConnectionStatus.Connected;
                        cdev.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("ScanBluetooth.ResolveBtConnection", ex);
                if (connectedLeDev != null)
                {
                    try { connectedLeDev.Dispose(); } catch { }
                    connectedLeDev = null;
                }
            }

            if (!resolved) return g.AncestorStarted;
            return connected;
        }

        // 读取所有 Battery Service / Characteristic，多电池设备（TWS/分体键盘）取最低有效电量
        private static int? ReadBleBattery(BluetoothLEDevice dev)
        {
            if (dev == null || dev.ConnectionStatus != BluetoothConnectionStatus.Connected) return null;

            GattDeviceServicesResult svcResult = null;
            try
            {
                svcResult = AwaitOp(dev.GetGattServicesForUuidAsync(BatteryServiceUuid), 2500);
                if (svcResult == null || svcResult.Status != GattCommunicationStatus.Success) return null;
                if (svcResult.Services == null || svcResult.Services.Count == 0) return null;

                int? minNonZero = null;
                bool sawZero = false;

                foreach (var svc in svcResult.Services)
                {
                    if (svc == null) continue;
                    var chResult = AwaitOp(svc.GetCharacteristicsForUuidAsync(BatteryCharUuid), 2000);
                    if (chResult == null || chResult.Status != GattCommunicationStatus.Success || chResult.Characteristics == null)
                        continue;

                    foreach (var ch in chResult.Characteristics)
                    {
                        if (ch == null) continue;
                        var read = AwaitOp(ch.ReadValueAsync(BluetoothCacheMode.Uncached), 2000);
                        if (read == null || read.Status != GattCommunicationStatus.Success) continue;
                        if (read.Value == null || read.Value.Length < 1) continue;

                        var reader = DataReader.FromBuffer(read.Value);
                        byte value = reader.ReadByte();
                        if (value > 100) continue;

                        if (value == 0)
                        {
                            sawZero = true;
                        }
                        else if (!minNonZero.HasValue || value < minNonZero.Value)
                        {
                            minNonZero = value;
                        }
                    }
                }

                if (minNonZero.HasValue) return minNonZero.Value;
                if (sawZero) return 0;
                return null;
            }
            catch (Exception ex)
            {
                Log.Warn("ScanBluetooth.ReadBleBatteryGatt", ex);
                return null;
            }
            finally
            {
                if (svcResult != null && svcResult.Services != null)
                {
                    foreach (var s in svcResult.Services)
                    {
                        try { s.Dispose(); } catch { }
                    }
                }
            }
        }

        private static T AwaitOp<T>(IAsyncOperation<T> op, int timeoutMs) where T : class
        {
            if (op == null) return null;
            var sw = Stopwatch.StartNew();
            while (op.Status == AsyncStatus.Started)
            {
                if (sw.ElapsedMilliseconds > timeoutMs)
                {
                    try { op.Cancel(); } catch { }
                    return null;
                }
                Thread.Sleep(15);
            }
            if (op.Status != AsyncStatus.Completed) return null;
            try { return op.GetResults(); }
            catch { return null; }
        }
    }
}
