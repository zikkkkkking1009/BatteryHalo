using System;
using System.Collections.Generic;
using System.Threading;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // Razer 无线鼠标/键盘（VID=0x1532，OpenRazer 90 字节 Feature Report 协议）
        // Windows HidD_SetFeature/GetFeature 需前置 Report ID 0x00，总长 91 字节
        // ==================================================================
        private const ushort RazerVid = 0x1532;
        private const int RazerReportLen = 91;

        private const byte RazerStatusBusy = 0x01;
        private const byte RazerStatusSuccess = 0x02;

        private const byte RazerCmdClassMisc = 0x07;
        private const byte RazerCmdGetBattery = 0x80;
        private const byte RazerCmdGetCharging = 0x84;

        private static void ScanRazerHid(List<HidIface> ifaces, List<DeviceInfo> output)
        {
            if (ifaces == null || ifaces.Count == 0) return;

            var groups = new Dictionary<string, List<HidIface>>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in ifaces)
            {
                if (i == null || i.Vid != RazerVid) continue;
                if (i.FeatLen != RazerReportLen) continue;
                if (i.Path.IndexOf("bth", StringComparison.OrdinalIgnoreCase) >= 0) continue;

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

                // 优先挑选控制接口（mi_00 / 厂商 UsagePage / Usage 0x02）
                ifs.Sort(delegate(HidIface a, HidIface b)
                {
                    return RazerIfaceScore(b).CompareTo(RazerIfaceScore(a));
                });

                ushort pid = ifs[0].Pid;
                string product = "";
                foreach (var i in ifs)
                {
                    if (!string.IsNullOrEmpty(i.Product)) { product = i.Product; break; }
                }

                byte knownTx;
                string friendlyName;
                string devType;
                bool isKnown = ResolveRazerPid(pid, out knownTx, out friendlyName, out devType);

                var txCandidates = new List<byte>();
                if (isKnown)
                {
                    txCandidates.Add(knownTx);
                }
                else
                {
                    string pl = (product ?? "").ToLowerInvariant();
                    if (!pl.Contains("wireless") && !pl.Contains("hyperspeed") &&
                        !pl.Contains("dongle") && !pl.Contains("receiver") && !pl.Contains("pro"))
                    {
                        continue;
                    }
                    txCandidates.Add(0x1F);
                    if (pl.Contains("keyboard") || pl.Contains("blackwidow") || pl.Contains("deathstalker"))
                    {
                        txCandidates.Add(0x9F);
                    }
                    txCandidates.Add(0x3F);
                }

                bool found = false;
                foreach (var iface in ifs)
                {
                    foreach (byte txId in txCandidates)
                    {
                        byte[] batResp = RazerQueryFeature(iface, txId, RazerCmdClassMisc, RazerCmdGetBattery);
                        int pct;
                        if (!TryParseRazerBatteryResponse(batResp, out pct)) continue;

                        bool charging = false;
                        byte[] chgResp = RazerQueryFeature(iface, txId, RazerCmdClassMisc, RazerCmdGetCharging);
                        bool chgParsed;
                        if (TryParseRazerChargingResponse(chgResp, out chgParsed))
                        {
                            charging = chgParsed;
                        }

                        string name = CleanName(product);
                        if (string.IsNullOrEmpty(name) || IsGenericRazerName(name))
                        {
                            name = !string.IsNullOrEmpty(friendlyName)
                                ? friendlyName
                                : string.Format("Razer 外设 ({0:X4})", pid);
                        }

                        string type = devType;
                        string category;
                        if (string.IsNullOrEmpty(type))
                        {
                            Classify(name, out type, out category);
                        }
                        else
                        {
                            category = CategoryForType(type);
                        }
                        if (type == "other")
                        {
                            type = "mouse";
                            category = "无线鼠标";
                        }

                        string transport = IsRazerWiredPid(pid, name) ? "HID" : "2.4GHz";

                        var d = new DeviceInfo();
                        d.Id = "razer:" + kv.Key;
                        d.Name = name;
                        d.BatteryLevel = pct;
                        d.IsCharging = charging;
                        d.Transport = transport;
                        d.DeviceType = type;
                        d.CategoryName = category;
                        d.UpdateTime = DateTime.Now;
                        output.Add(d);
                        found = true;
                        break;
                    }
                    if (found) break;
                }
            }
        }

        private static int RazerIfaceScore(HidIface iface)
        {
            int score = 0;
            if (iface.Path.IndexOf("mi_00", StringComparison.OrdinalIgnoreCase) >= 0) score += 10;
            if (iface.UsagePage >= 0xFF00) score += 5;
            if (iface.Usage == 0x0002) score += 2;
            return score;
        }

        private static bool IsGenericRazerName(string name)
        {
            string n = (name ?? "").Trim().ToLowerInvariant();
            return string.IsNullOrEmpty(n) || n == "razer" || n == "razer mouse" || n == "razer keyboard";
        }

        private static bool IsRazerWiredPid(ushort pid, string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("wired")) return true;
            switch (pid)
            {
                case 0x0059: case 0x0073: case 0x007C: case 0x008F: case 0x0086:
                case 0x0070: case 0x0080: case 0x00A5: case 0x009E: case 0x00DA:
                case 0x00AF: case 0x00B6: case 0x00C2: case 0x00C4: case 0x00AA:
                case 0x00CC: case 0x00D6: case 0x00A7: case 0x00D3: case 0x00BE:
                case 0x00E5: case 0x00C0: case 0x00DE: case 0x00C7: case 0x00D0:
                case 0x0024: case 0x0044: case 0x007A:
                case 0x0258: case 0x02B9: case 0x0292: case 0x0298: case 0x02D7:
                case 0x02D4: case 0x025A:
                    return true;
                default:
                    return false;
            }
        }

        private static byte[] RazerQueryFeature(HidIface iface, byte txId, byte cmdClass, byte cmdId)
        {
            IntPtr h = CreateFileW(iface.Path, 0x80000000u | 0x40000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == IntPtr.Zero || h.ToInt64() == -1)
            {
                h = CreateFileW(iface.Path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h == IntPtr.Zero || h.ToInt64() == -1) return null;
            }

            try
            {
                byte[] req = BuildRazerFeatureReport(txId, cmdClass, cmdId);
                if (!HidD_SetFeature(h, req, RazerReportLen)) return null;

                Thread.Sleep(35);

                byte[] resp = new byte[RazerReportLen];
                resp[0] = 0x00;
                if (!HidD_GetFeature(h, resp, RazerReportLen)) return null;

                if (resp[1] == RazerStatusBusy)
                {
                    Thread.Sleep(35);
                    resp[0] = 0x00;
                    if (!HidD_GetFeature(h, resp, RazerReportLen)) return null;
                }

                return resp[1] == RazerStatusSuccess ? resp : null;
            }
            catch { return null; }
            finally
            {
                CloseHandle(h);
            }
        }

        internal static byte ComputeRazerCrc(byte[] report91)
        {
            if (report91 == null || report91.Length < RazerReportLen) return 0;
            // report91[0] 为 Windows Report ID；OpenRazer razer_report[2..87] 对应 report91[3..88]
            byte crc = 0;
            for (int i = 3; i <= 88; i++)
            {
                crc ^= report91[i];
            }
            return crc;
        }

        internal static byte[] BuildRazerFeatureReport(byte txId, byte cmdClass, byte cmdId)
        {
            byte[] buf = new byte[RazerReportLen];
            buf[0] = 0x00;      // Windows HID Report ID
            buf[1] = 0x00;      // status: new command
            buf[2] = txId;      // transaction_id
            buf[3] = 0x00;      // remaining_packets hi
            buf[4] = 0x00;      // remaining_packets lo
            buf[5] = 0x00;      // protocol_type
            buf[6] = 0x02;      // data_size
            buf[7] = cmdClass;  // command_class (0x07 misc)
            buf[8] = cmdId;     // command_id (0x80 battery / 0x84 charging)
            buf[89] = ComputeRazerCrc(buf);
            buf[90] = 0x00;     // reserved
            return buf;
        }

        internal static bool TryParseRazerBatteryResponse(byte[] resp, out int percent)
        {
            percent = 0;
            if (resp == null || resp.Length < RazerReportLen) return false;
            if (resp[1] != RazerStatusSuccess) return false;
            if (resp[7] != RazerCmdClassMisc || resp[8] != RazerCmdGetBattery) return false;
            if (resp[89] != ComputeRazerCrc(resp)) return false;

            // arguments[1] 对应 report91[10]，范围 0..255
            int raw = resp[10];
            if (raw <= 0) return false;
            int scaled = (int)Math.Round(raw * 100.0 / 255.0);
            if (scaled < 1) scaled = 1;
            if (scaled > 100) scaled = 100;
            percent = scaled;
            return true;
        }

        internal static bool TryParseRazerChargingResponse(byte[] resp, out bool charging)
        {
            charging = false;
            if (resp == null || resp.Length < RazerReportLen) return false;
            if (resp[1] != RazerStatusSuccess) return false;
            if (resp[7] != RazerCmdClassMisc || resp[8] != RazerCmdGetCharging) return false;
            if (resp[89] != ComputeRazerCrc(resp)) return false;

            charging = resp[10] != 0;
            return true;
        }

        internal static bool ResolveRazerPid(ushort pid, out byte txId, out string friendlyName, out string deviceType)
        {
            txId = 0x1F;
            friendlyName = null;
            deviceType = "mouse";

            switch (pid)
            {
                // ---- Mice (txId = 0x3F) ----
                case 0x0059: txId = 0x3F; friendlyName = "Razer Lancehead"; return true;
                case 0x005A: txId = 0x3F; friendlyName = "Razer Lancehead Wireless"; return true;
                case 0x0072: txId = 0x3F; friendlyName = "Razer Mamba Wireless"; return true;
                case 0x0073: txId = 0x3F; friendlyName = "Razer Mamba Wireless"; return true;
                case 0x007C: txId = 0x3F; friendlyName = "Razer DeathAdder V2 Pro"; return true;
                case 0x007D: txId = 0x3F; friendlyName = "Razer DeathAdder V2 Pro"; return true;

                // ---- Mice (txId = 0xFF) ----
                case 0x001F: txId = 0xFF; friendlyName = "Razer Naga Epic"; return true;
                case 0x0024:
                case 0x0025: txId = 0xFF; friendlyName = "Razer Mamba 2012"; return true;
                case 0x0032: txId = 0xFF; friendlyName = "Razer Ouroboros"; return true;
                case 0x003E:
                case 0x003F: txId = 0xFF; friendlyName = "Razer Naga Epic Chroma"; return true;
                case 0x0044:
                case 0x0045: txId = 0xFF; friendlyName = "Razer Mamba"; return true;
                case 0x007A:
                case 0x007B: txId = 0xFF; friendlyName = "Razer Viper Ultimate"; return true;
                case 0x0083: txId = 0xFF; friendlyName = "Razer Basilisk X HyperSpeed"; return true;

                // ---- Mice (txId = 0x1F) ----
                case 0x0062: friendlyName = "Razer Atheris"; return true;
                case 0x006F:
                case 0x0070: friendlyName = "Razer Lancehead Wireless"; return true;
                case 0x0077:
                case 0x0080: friendlyName = "Razer Pro Click"; return true;
                case 0x0086:
                case 0x0088: friendlyName = "Razer Basilisk Ultimate"; return true;
                case 0x008F:
                case 0x0090: friendlyName = "Razer Naga Pro"; return true;
                case 0x0094:
                case 0x0095:
                case 0x00E0: friendlyName = "Razer Orochi V2"; return true;
                case 0x009A: friendlyName = "Razer Pro Click Mini"; return true;
                case 0x009C: friendlyName = "Razer DeathAdder V2 X HyperSpeed"; return true;
                case 0x009E:
                case 0x009F: friendlyName = "Razer Viper Mini Signature Edition"; return true;
                case 0x00A5:
                case 0x00A6: friendlyName = "Razer Viper V2 Pro"; return true;
                case 0x00A7:
                case 0x00A8: friendlyName = "Razer Naga V2 Pro"; return true;
                case 0x00AA:
                case 0x00AB: friendlyName = "Razer Basilisk V3 Pro"; return true;
                case 0x00AF:
                case 0x00B0: friendlyName = "Razer Cobra Pro"; return true;
                case 0x00B3: friendlyName = "Razer HyperPolling Wireless"; return true;
                case 0x00B4: friendlyName = "Razer Naga V2 HyperSpeed"; return true;
                case 0x00B6:
                case 0x00B7:
                case 0x00C2:
                case 0x00C3: friendlyName = "Razer DeathAdder V3 Pro"; return true;
                case 0x00B8: friendlyName = "Razer Viper V3 HyperSpeed"; return true;
                case 0x00B9: friendlyName = "Razer Basilisk V3 X HyperSpeed"; return true;
                case 0x00BE:
                case 0x00BF: friendlyName = "Razer DeathAdder V4 Pro"; return true;
                case 0x00C0:
                case 0x00C1: friendlyName = "Razer Viper V3 Pro"; return true;
                case 0x00C4:
                case 0x00C5: friendlyName = "Razer DeathAdder V3 HyperSpeed"; return true;
                case 0x00C7:
                case 0x00C8: friendlyName = "Razer Pro Click V2 Vertical"; return true;
                case 0x00CB:
                case 0x00CC:
                case 0x00CD:
                case 0x00D6:
                case 0x00D7: friendlyName = "Razer Basilisk V3 Pro 35K"; return true;
                case 0x00D0:
                case 0x00D1: friendlyName = "Razer Pro Click V2"; return true;
                case 0x00D3:
                case 0x00D4: friendlyName = "Razer Basilisk Mobile"; return true;
                case 0x00DA:
                case 0x00DB: friendlyName = "Razer Cobra HyperSpeed"; return true;
                case 0x00DE:
                case 0x00DF: friendlyName = "Razer Viper V3 Pro SE"; return true;
                case 0x00E5:
                case 0x00E6: friendlyName = "Razer Viper V4 Pro"; return true;

                // ---- Keyboards (txId = 0x1F wired charging) ----
                case 0x0258: txId = 0x1F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V3 Mini"; return true;
                case 0x0292: txId = 0x1F; deviceType = "keyboard"; friendlyName = "Razer DeathStalker V2 Pro"; return true;
                case 0x0298: txId = 0x1F; deviceType = "keyboard"; friendlyName = "Razer DeathStalker V2 Pro TKL"; return true;
                case 0x02B9: txId = 0x1F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V4 Mini"; return true;
                case 0x02CD: txId = 0x1F; deviceType = "keyboard"; friendlyName = "Razer Joro"; return true;
                case 0x02D4: txId = 0x1F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V4 Low Profile TKL"; return true;
                case 0x02D7: txId = 0x1F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V4 TKL HyperSpeed"; return true;

                // ---- Keyboards (txId = 0x9F wireless) ----
                case 0x025C: txId = 0x9F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V3 Pro"; return true;
                case 0x0271: txId = 0x9F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V3 Mini HyperSpeed"; return true;
                case 0x0290: txId = 0x9F; deviceType = "keyboard"; friendlyName = "Razer DeathStalker V2 Pro"; return true;
                case 0x0296: txId = 0x9F; deviceType = "keyboard"; friendlyName = "Razer DeathStalker V2 Pro TKL"; return true;
                case 0x02BA: txId = 0x9F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V4 Mini HyperSpeed"; return true;
                case 0x02D2: txId = 0x9F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V4 Low Profile TKL"; return true;
                case 0x02D5: txId = 0x9F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V4 TKL HyperSpeed"; return true;

                // ---- Keyboards (txId = 0x3F wired) ----
                case 0x025A: txId = 0x3F; deviceType = "keyboard"; friendlyName = "Razer BlackWidow V3 Pro"; return true;

                default:
                    deviceType = null;
                    return false;
            }
        }
    }
}
