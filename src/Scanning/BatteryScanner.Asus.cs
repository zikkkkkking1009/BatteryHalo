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
        // ASUS ROG 2.4GHz（Omni 接收器 / 独立接收器私有 HID 协议）
        // ==================================================================
        private class HidIface
        {
            public string Path;
            public ushort Vid;
            public ushort Pid;
            public string Product;
            public ushort UsagePage;
            public ushort Usage;
            public ushort InLen;
            public ushort OutLen;
            public ushort FeatLen;
            public ushort FeatureValueCapCount;
            public string GroupKey;
        }

        private static void ScanAsusHid(List<HidIface> ifaces, List<DeviceInfo> output)
        {
            if (ifaces == null || ifaces.Count == 0) return;

            var groups = new Dictionary<string, List<HidIface>>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in ifaces)
            {
                if (i.Vid != 0x0B05) continue;
                if (i.OutLen == 0) continue;
                if (i.UsagePage < 0xFF00) continue;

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
                if (ifs.Count == 0) continue;

                ushort pid = ifs[0].Pid;
                string product = "";
                foreach (var i in ifs) { if (!string.IsNullOrEmpty(i.Product)) { product = i.Product; break; } }

                if (pid == 0x1ACE || product.IndexOf("OMNI", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ScanOmni(ifs, output);
                }
                else
                {
                    ScanAsusStandalone(ifs, product, output);
                }
            }
        }

        private static void ScanOmni(List<HidIface> ifs, List<DeviceInfo> output)
        {
            HidIface col01 = FindByPath(ifs, "mi_02&col01");
            HidIface col02 = FindByPath(ifs, "mi_02&col02");
            HidIface col03 = FindByPath(ifs, "mi_02&col03");

            if (col01 == null) return;

            byte[] pairResp = QueryRetry(col01, new byte[] { 0x01, 0xA0, 0x00, 0x00 }, 800);
            if (pairResp == null) return;

            var pids = new List<int>();
            for (int off = 5; off + 1 < pairResp.Length; off += 4)
            {
                int p = pairResp[off] | (pairResp[off + 1] << 8);
                if (p == 0) break;
                pids.Add(p);
            }

            bool probedUnknownMouse = false;
            bool probedUnknownKb = false;

            foreach (int p in pids)
            {
                string mouseName = AsusMouseName(p);
                if (mouseName != null && col03 != null)
                {
                    byte[] r = QueryRetry(col03, new byte[] { 0x03, 0x12, 0x07 }, 700);
                    if (IsValidBatteryResponse(r, 5))
                    {
                        int battery = r[5];
                        bool charging = r.Length > 10 && r[10] > 0;
                        if (battery > 0 && battery <= 100)
                        {
                            output.Add(MakeAsusDevice("asus:" + p, mouseName, battery, charging, "2.4GHz", "mouse", "无线鼠标"));
                        }
                    }
                    continue;
                }

                string keyboardName = AsusKeyboardName(p);
                if (keyboardName != null && col02 != null)
                {
                    byte[] r = QueryRetry(col02, new byte[] { 0x02, 0x12, 0x01 }, 700);
                    if (IsValidKeyboardResponse(r, 6))
                    {
                        int battery = r[6];
                        bool charging = r.Length > 9 && r[9] == 1;
                        if (battery > 0 && battery <= 100)
                        {
                            output.Add(MakeAsusDevice("asus:" + p, keyboardName, battery, charging, "2.4GHz", "keyboard", "无线键盘"));
                        }
                    }
                    continue;
                }

                // 未收录的新款 ROG PID：自动探测鼠标(col03)/键盘(col02)通道，避免漏掉新款外设
                if (!probedUnknownMouse && col03 != null)
                {
                    probedUnknownMouse = true;
                    byte[] r = QueryRetry(col03, new byte[] { 0x03, 0x12, 0x07 }, 600);
                    if (IsValidBatteryResponse(r, 5) && r[5] > 0 && r[5] <= 100)
                    {
                        bool charging = r.Length > 10 && r[10] > 0;
                        output.Add(MakeAsusDevice("asus:" + p, string.Format("ROG 无线鼠标 ({0:X4})", p), r[5], charging, "2.4GHz", "mouse", "无线鼠标"));
                        continue;
                    }
                }
                if (!probedUnknownKb && col02 != null)
                {
                    probedUnknownKb = true;
                    byte[] r = QueryRetry(col02, new byte[] { 0x02, 0x12, 0x01 }, 600);
                    if (IsValidKeyboardResponse(r, 6) && r[6] > 0 && r[6] <= 100)
                    {
                        bool charging = r.Length > 9 && r[9] == 1;
                        output.Add(MakeAsusDevice("asus:" + p, string.Format("ROG 无线键盘 ({0:X4})", p), r[6], charging, "2.4GHz", "keyboard", "无线键盘"));
                    }
                }
            }
        }

        private static void ScanAsusStandalone(List<HidIface> ifs, string product, List<DeviceInfo> output)
        {
            string name = CleanName(product);
            if (string.IsNullOrEmpty(name)) return;

            string type, category;
            Classify(name, out type, out category);

            // 耳机协议：FF00 集合 + reportId 0xCC，电量在 byte[6]
            HidIface ff00 = null;
            foreach (var i in ifs)
            {
                if (i.UsagePage == 0xFF00 && i.OutLen >= 32) { ff00 = i; break; }
            }

            if (ff00 != null)
            {
                byte[] r = QueryRetry(ff00, new byte[] { 0xCC, 0x12, 0x07 }, 800);
                if (IsValidHeadsetResponse(r))
                {
                    int battery = r[6];
                    if (battery > 0 && battery <= 100)
                    {
                        bool charging = false;
                        byte[] c = Query(ff00, new byte[] { 0xCC, 0x12, 0x08 }, 500);
                        if (c != null && c.Length > 5) charging = c[5] == 1;

                        output.Add(MakeAsusDevice("asus:" + name, name, battery, charging, "2.4GHz", "headphone", "无线耳机"));
                        return;
                    }
                }
            }

            if (type == "headphone" || type == "other") return;

            // 鼠标 / 键盘协议：reportId 0x00（Receiver 直连）
            HidIface target = FindByPath(ifs, "mi_02&col03");
            byte rid = 0x03;
            if (target == null)
            {
                target = FindByPath(ifs, "mi_00");
                rid = 0x00;
            }
            if (target == null)
            {
                target = FindByPath(ifs, "mi_01");
                rid = 0x00;
            }
            if (target == null) return;

            byte[] resp = QueryRetry(target, new byte[] { rid, 0x12, 0x07 }, 800);
            if (!IsValidBatteryResponse(resp, 5)) return;

            int bat = resp[5];
            if (bat <= 0 || bat > 100) return;
            bool chg = resp.Length > 10 && resp[10] > 0;

            output.Add(MakeAsusDevice("asus:" + name, name, bat, chg, "2.4GHz", type, category));
        }

        private static DeviceInfo MakeAsusDevice(string id, string name, int battery, bool charging, string transport, string type, string category)
        {
            var d = new DeviceInfo();
            d.Id = id;
            d.Name = name;
            d.BatteryLevel = battery;
            d.IsCharging = charging;
            d.Transport = transport;
            d.DeviceType = type;
            d.CategoryName = category;
            d.UpdateTime = DateTime.Now;
            return d;
        }

        private static bool IsValidBatteryResponse(byte[] r, int batteryIndex)
        {
            if (r == null || r.Length <= batteryIndex) return false;
            if (r.Length > 2 && r[1] == 0xFF && r[2] == 0xAA) return false;
            if (r.Length < 3 || r[1] != 0x12 || r[2] != 0x07) return false;
            if (r.Length > 6 && r[5] == 0xFF && r[6] == 0xAA) return false;
            return true;
        }

        private static bool IsValidKeyboardResponse(byte[] r, int batteryIndex)
        {
            if (r == null || r.Length <= batteryIndex) return false;
            if (r.Length > 2 && r[1] == 0xFF && r[2] == 0xAA) return false;
            if (r.Length < 3 || r[1] != 0x12 || r[2] != 0x01) return false;
            return true;
        }

        private static bool IsValidHeadsetResponse(byte[] r)
        {
            if (r == null || r.Length < 7) return false;
            if (r[1] == 0xFF && r[2] == 0xAA) return false;
            if (r[1] != 0x12 || r[2] != 0x07) return false;
            if (r[5] == 0xFF && r[6] == 0xAA) return false;
            return true;
        }

        private static HidIface FindByPath(List<HidIface> ifs, string token)
        {
            foreach (var i in ifs)
            {
                if (i.Path.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) return i;
            }
            return null;
        }

        private static string AsusMouseName(int pid)
        {
            switch (pid)
            {
                case 0x1B65: return "ROG Harpe Ace Mini";
                case 0x1C0E: return "ROG Keris II Origin";
                case 0x1D4E: return "ROG Keris II Origin KJP";
                case 0x1A94: return "ROG Harpe Ace Aim Lab Edition";
                case 0x1AD7: return "ROG Strix Impact III Wireless";
                case 0x1A72: return "ROG Gladius III Aimpoint";
                case 0x1A68:
                case 0x1A6A: return "ROG Keris Wireless Aimpoint";
                case 0x1B1A:
                case 0x1B18: return "ROG Keris II Ace";
                case 0x1B68:
                case 0x1B69: return "ROG Harpe Ace Extreme";
                default: return null;
            }
        }

        private static string AsusKeyboardName(int pid)
        {
            switch (pid)
            {
                case 0x1A85: return "ROG Azoth";
                case 0x1B42: return "ROG Azoth Extreme";
                case 0x1CF1: return "ROG Azoth Extreme SE";
                case 0x1AB0: return "ROG Strix Scope II 96 Wireless";
                case 0x1B7A: return "ROG Strix Scope II 96 RX Wireless";
                case 0x1B06: return "ROG Falchion RX Low Profile";
                default: return null;
            }
        }
    }
}
