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
        // CompX / 狼蛛等 2.4GHz 键盘接收器（VID=0x3554, UsagePage=0xFF02, 0x13/0x4A 协议）
        // ==================================================================
        private const ushort CompxVid = 0x3554;

        private static void ScanCompxHid(List<HidIface> ifaces, List<DeviceInfo> output)
        {
            if (ifaces == null || ifaces.Count == 0) return;

            var seenGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var iface in ifaces)
            {
                if (iface.Vid != CompxVid) continue;
                if (iface.UsagePage != 0xFF02 || iface.Usage != 0x0002) continue;
                if (iface.InLen < 20 || iface.OutLen < 20) continue;
                if (iface.Path.IndexOf("bth", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (!seenGroups.Add(iface.GroupKey)) continue;

                byte[] req = new byte[20];
                req[0] = 0x13;
                req[1] = 0x4A;
                req[19] = (byte)((req[0] + req[1]) & 0xFF);

                byte[] resp = QueryMatchedRetry(iface, req, 600, IsCompxBatteryMatch);
                if (!IsValidCompxBatteryResponse(resp)) continue;

                int battery = resp[5];
                bool charging = (resp[6] & 0x10) != 0;

                string name = ResolveCompxDeviceName(iface);
                string type, category;
                Classify(name, out type, out category);
                if (type == "other")
                {
                    type = "keyboard";
                    category = "无线键盘";
                }

                var d = new DeviceInfo();
                d.Id = "compx:" + iface.GroupKey;
                d.Name = name;
                d.BatteryLevel = battery;
                d.IsCharging = charging;
                d.Transport = "2.4GHz";
                d.DeviceType = type;
                d.CategoryName = category;
                d.UpdateTime = DateTime.Now;
                output.Add(d);
            }
        }

        private static bool IsCompxBatteryMatch(byte[] buf, int read)
        {
            return read >= 20 && buf[0] == 0x13 && (buf[1] & 0x7F) == 0x4A;
        }

        internal static bool IsValidCompxBatteryResponse(byte[] r)
        {
            if (r == null || r.Length < 20) return false;
            if (r[0] != 0x13 || (r[1] & 0x7F) != 0x4A) return false;

            int sum = 0;
            for (int i = 0; i < 19; i++) sum += r[i];
            if ((sum & 0xFF) != r[19]) return false;

            // r[2] == 0 表示键盘未在线 / 未响应接收器
            if (r[2] == 0) return false;

            int battery = r[5];
            return battery >= 1 && battery <= 100;
        }

        private static string ResolveCompxDeviceName(HidIface iface)
        {
            string prod = CleanName(iface.Product);
            if (!string.IsNullOrEmpty(prod) && !IsGenericReceiverName(prod))
            {
                return prod;
            }

            // 同 VID 在蓝牙配对记录里通常保留着完整型号名（如 AULA-F87Pro 5.0）
            string pairedName = GetPairedDeviceNameByVid(iface.Vid);
            if (!string.IsNullOrEmpty(pairedName))
            {
                string trimmed = Regex.Replace(CleanName(pairedName), @"\s+(3\.0|4\.0|5\.0)\s*$", "", RegexOptions.IgnoreCase).Trim();
                if (!string.IsNullOrEmpty(trimmed)) return trimmed;
            }

            return "2.4G 无线键盘";
        }

        private static bool IsGenericReceiverName(string name)
        {
            string n = (name ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(n)) return true;
            return n == "2.4g wireless receiver" ||
                   n == "wireless receiver" ||
                   n == "2.4g receiver" ||
                   n == "usb receiver" ||
                   n == "gaming receiver" ||
                   n == "compx 2.4g wireless receiver";
        }
    }
}
