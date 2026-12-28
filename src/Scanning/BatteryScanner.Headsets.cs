using System;
using System.Collections.Generic;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // 主流无线游戏耳机协议（基于 Sapd/HeadsetControl 上游字节规范）
        // SteelSeries (0x1038) / Corsair (0x1B1C) / HyperX (0x03F0, 0x0951)
        // ATK / MCHOSE (0x373B, 0x3837, 0x291D)
        // ==================================================================
        private const ushort SteelSeriesVid = 0x1038;
        private const ushort CorsairVid = 0x1B1C;
        private const ushort HpHyperXVid = 0x03F0;
        private const ushort KingstonHyperXVid = 0x0951;
        private const ushort AtkVid = 0x373B;
        private const ushort MchoseX9Vid = 0x3837;
        private const ushort MchoseV9Vid = 0x291D;

        private static void ScanHeadsetsHid(List<HidIface> ifaces, List<DeviceInfo> output)
        {
            if (ifaces == null || ifaces.Count == 0) return;

            var seenGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var iface in ifaces)
            {
                if (iface == null || string.IsNullOrEmpty(iface.Path)) continue;
                if (iface.OutLen == 0) continue;
                if (iface.Path.IndexOf("bth", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (seenGroups.Contains(iface.GroupKey)) continue;

                DeviceInfo found = null;

                if (iface.Vid == SteelSeriesVid)
                {
                    found = TryScanSteelSeries(iface);
                }
                else if (iface.Vid == CorsairVid)
                {
                    found = TryScanCorsair(iface);
                }
                else if (iface.Vid == HpHyperXVid || iface.Vid == KingstonHyperXVid)
                {
                    found = TryScanHyperX(iface);
                }
                else if (iface.Vid == AtkVid || iface.Vid == MchoseX9Vid || iface.Vid == MchoseV9Vid)
                {
                    found = TryScanAtkMchose(iface);
                }

                if (found != null)
                {
                    seenGroups.Add(iface.GroupKey);
                    output.Add(found);
                }
            }
        }

        private static DeviceInfo MakeHeadsetDevice(string id, string name, int battery, bool charging)
        {
            var d = new DeviceInfo();
            d.Id = id;
            d.Name = name;
            d.BatteryLevel = battery;
            d.IsCharging = charging;
            d.Transport = "2.4GHz";
            d.DeviceType = "headphone";
            d.CategoryName = "无线耳机";
            d.UpdateTime = DateTime.Now;
            return d;
        }

        // -------------------- SteelSeries (0x1038) --------------------
        private static DeviceInfo TryScanSteelSeries(HidIface iface)
        {
            ushort pid = iface.Pid;
            int level;
            bool charging = false;

            if (IsSteelSeriesNova7Pid(pid))
            {
                if (iface.UsagePage != 0xFFC0) return null;
                byte[] resp = QueryMatchedRetry(iface, new byte[] { 0x00, 0xB0 }, 500, delegate(byte[] b, int r) { return r >= 4; });
                byte[] data = NormalizeHidInputPayload(resp, resp != null ? resp.Length : 0, true);
                if (!TryParseSteelSeriesNova7(data, pid, out level, out charging)) return null;
                return MakeHeadsetDevice("ss:" + iface.GroupKey, ResolveHeadsetName(iface, "SteelSeries Arctis Nova 7"), level, charging);
            }

            if (IsSteelSeriesArctis7PlusPid(pid))
            {
                if (iface.UsagePage != 0xFFC0) return null;
                byte[] resp = QueryMatchedRetry(iface, new byte[] { 0x00, 0xB0 }, 500, delegate(byte[] b, int r) { return r >= 4; });
                byte[] data = NormalizeHidInputPayload(resp, resp != null ? resp.Length : 0, true);
                if (!TryParseSteelSeriesArctis7Plus(data, out level, out charging)) return null;
                return MakeHeadsetDevice("ss:" + iface.GroupKey, ResolveHeadsetName(iface, "SteelSeries Arctis 7+"), level, charging);
            }

            if (IsSteelSeriesNova5Or3Pid(pid))
            {
                if (iface.UsagePage != 0xFFC0) return null;
                byte[] resp = QueryMatchedRetry(iface, new byte[] { 0x00, 0xB0 }, 500, delegate(byte[] b, int r) { return r >= 5; });
                byte[] data = NormalizeHidInputPayload(resp, resp != null ? resp.Length : 0, true);
                if (!TryParseSteelSeriesNova5Or3(data, out level, out charging)) return null;
                string fallback = (pid == 0x2269 || pid == 0x226D) ? "SteelSeries Arctis Nova 3" : "SteelSeries Arctis Nova 5";
                return MakeHeadsetDevice("ss:" + iface.GroupKey, ResolveHeadsetName(iface, fallback), level, charging);
            }

            if (pid == 0x12E0 || pid == 0x12E5)
            {
                if (iface.UsagePage < 0xFF00) return null;
                byte[] resp = QueryMatchedRetry(iface, new byte[] { 0x06, 0xB0 }, 500, delegate(byte[] b, int r) { return r >= 16; });
                if (!TryParseSteelSeriesNovaPro(resp, out level, out charging)) return null;
                return MakeHeadsetDevice("ss:" + iface.GroupKey, ResolveHeadsetName(iface, "SteelSeries Arctis Nova Pro Wireless"), level, charging);
            }

            if (pid == 0x1260 || pid == 0x12AD || pid == 0x1252 || pid == 0x1280)
            {
                if (iface.UsagePage != 0xFF43) return null;
                byte[] resp = QueryMatchedRetry(iface, new byte[] { 0x06, 0x18 }, 500, delegate(byte[] b, int r) { return r >= 3; });
                if (!TryParseSteelSeriesArctis7Legacy(resp, out level)) return null;
                return MakeHeadsetDevice("ss:" + iface.GroupKey, ResolveHeadsetName(iface, "SteelSeries Arctis 7/Pro"), level, false);
            }

            if (pid == 0x12B3 || pid == 0x12B6 || pid == 0x12D7 || pid == 0x12D5)
            {
                if (iface.UsagePage != 0xFF43) return null;
                byte[] resp = QueryMatchedRetry(iface, new byte[] { 0x06, 0x12 }, 500, delegate(byte[] b, int r) { return r >= 4; });
                if (!TryParseSteelSeriesArctis1(resp, out level)) return null;
                return MakeHeadsetDevice("ss:" + iface.GroupKey, ResolveHeadsetName(iface, "SteelSeries Arctis Wireless"), level, false);
            }

            if (pid == 0x12C2 || pid == 0x12C4)
            {
                if (iface.UsagePage < 0xFF00) return null;
                byte[] resp = QueryMatchedRetry(iface, new byte[] { 0x00, 0x20 }, 500, delegate(byte[] b, int r) { return r >= 5; });
                byte[] data = NormalizeHidInputPayload(resp, resp != null ? resp.Length : 0, true);
                if (!TryParseSteelSeriesArctis9(data, out level, out charging)) return null;
                return MakeHeadsetDevice("ss:" + iface.GroupKey, ResolveHeadsetName(iface, "SteelSeries Arctis 9"), level, charging);
            }

            return null;
        }

        private static bool IsSteelSeriesNova7Pid(ushort pid)
        {
            switch (pid)
            {
                case 0x2202: case 0x2206: case 0x220A: case 0x223A: case 0x227A: case 0x22A4:
                case 0x22A1: case 0x227E: case 0x2258: case 0x229E: case 0x22AD: case 0x22A9:
                case 0x22A5: case 0x22A7: case 0x2298:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsSteelSeriesNova7DiscretePid(ushort pid)
        {
            switch (pid)
            {
                case 0x2202: case 0x2206: case 0x220A: case 0x223A: case 0x227A: case 0x22A4:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsSteelSeriesArctis7PlusPid(ushort pid)
        {
            return pid == 0x220E || pid == 0x2212 || pid == 0x2216 || pid == 0x2236;
        }

        private static bool IsSteelSeriesNova5Or3Pid(ushort pid)
        {
            return pid == 0x2232 || pid == 0x2253 || pid == 0x2269 || pid == 0x226D;
        }

        internal static bool TryParseSteelSeriesNova7(byte[] data, ushort pid, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || data.Length < 4) return false;
            if (data[3] == 0x00) return false; // headset offline

            charging = data[3] == 0x01 || data[3] == 0x02;
            if (IsSteelSeriesNova7DiscretePid(pid))
            {
                int raw = data[2];
                if (raw <= 0 || raw > 4) return false;
                level = Math.Min(100, raw * 25);
                return true;
            }

            level = data[2];
            return level >= 1 && level <= 100;
        }

        internal static bool TryParseSteelSeriesArctis7Plus(byte[] data, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || data.Length < 4) return false;
            if (data[1] == 0x01) return false; // offline

            charging = data[3] == 0x01;
            int raw = data[2];
            if (raw <= 0 || raw > 4) return false;
            level = Math.Min(100, raw * 25);
            return true;
        }

        internal static bool TryParseSteelSeriesNova5Or3(byte[] data, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || data.Length < 5) return false;
            if (data[1] == 0x02) return false; // offline

            charging = data[4] == 0x01;
            level = data[3];
            return level >= 1 && level <= 100;
        }

        internal static bool TryParseSteelSeriesNovaPro(byte[] data, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || data.Length < 16) return false;
            if (data[15] == 0x01) return false; // offline

            charging = data[15] == 0x02;
            int raw = data[6];
            if (raw <= 0) return false;
            level = (int)Math.Round(Math.Min(8, raw) * 100.0 / 8.0);
            return level >= 1 && level <= 100;
        }

        internal static bool TryParseSteelSeriesArctis7Legacy(byte[] data, out int level)
        {
            level = 0;
            if (data == null || data.Length < 3) return false;
            level = data[2];
            return level >= 1 && level <= 100;
        }

        internal static bool TryParseSteelSeriesArctis1(byte[] data, out int level)
        {
            level = 0;
            if (data == null || data.Length < 4) return false;
            if (data[2] == 0x01) return false; // offline
            level = data[3];
            return level >= 1 && level <= 100;
        }

        internal static bool TryParseSteelSeriesArctis9(byte[] data, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || data.Length < 5) return false;
            charging = data[4] == 0x01;
            int raw = data[3];
            if (raw < 0x64) return false;
            int mapped = (int)Math.Round((raw - 0x64) * 100.0 / (0x9A - 0x64));
            if (mapped > 100) mapped = 100;
            if (mapped < 1) mapped = 1;
            level = mapped;
            return true;
        }

        // -------------------- Corsair (0x1B1C) --------------------
        private static DeviceInfo TryScanCorsair(HidIface iface)
        {
            if (!IsCorsairVoidPid(iface.Pid)) return null;
            if (iface.UsagePage != 0xFF00 && iface.UsagePage != 0xFFC5) return null;

            byte[] resp = QueryMatchedRetry(iface, new byte[] { 0xC9, 0x64 }, 500, delegate(byte[] b, int r)
            {
                return r >= 5 && b[0] == 0x64;
            });

            int level;
            bool charging;
            if (!TryParseCorsairVoidBattery(resp, out level, out charging)) return null;
            return MakeHeadsetDevice("corsair:" + iface.GroupKey, ResolveHeadsetName(iface, "Corsair Wireless Headset"), level, charging);
        }

        private static bool IsCorsairVoidPid(ushort pid)
        {
            switch (pid)
            {
                case 0x1B27: case 0x0A14: case 0x0A16: case 0x0A17: case 0x0A1D: case 0x0A1A:
                case 0x1B2A: case 0x1B23: case 0x1B29: case 0x0A55: case 0x0A51: case 0x0A52:
                case 0x0A38: case 0x0A4F: case 0x0A2B: case 0x0A75: case 0x0A56:
                    return true;
                default:
                    return false;
            }
        }

        internal static bool TryParseCorsairVoidBattery(byte[] data, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || data.Length < 5 || data[0] != 0x64) return false;

            byte status = data[4];
            if (status == 0) return false; // disconnected
            if (status != 1 && status != 2 && status != 4 && status != 5) return false;

            charging = status == 4 || status == 5;
            level = data[2] & 0x7F; // 清除 bit 7（麦克风上翻静音标志）
            return level >= 1 && level <= 100;
        }

        // -------------------- HyperX (0x03F0 / 0x0951) --------------------
        private static DeviceInfo TryScanHyperX(HidIface iface)
        {
            // Cloud Alpha Wireless (HP 0x03F0:0x098D)
            if (iface.Vid == HpHyperXVid && iface.Pid == 0x098D && iface.UsagePage >= 0xFF00)
            {
                byte[] linkReq = new byte[31];
                linkReq[0] = 0x21; linkReq[1] = 0xBB; linkReq[2] = 0x03;
                byte[] linkResp = QueryMatched(iface, linkReq, 500, delegate(byte[] b, int r)
                {
                    return r >= 4 && b[0] == 0x21 && b[1] == 0xBB && b[2] == 0x03;
                });
                if (linkResp == null || linkResp[3] == 0x01) return null;

                bool charging = false;
                byte[] chgReq = new byte[31];
                chgReq[0] = 0x21; chgReq[1] = 0xBB; chgReq[2] = 0x0C;
                byte[] chgResp = QueryMatched(iface, chgReq, 500, delegate(byte[] b, int r)
                {
                    return r >= 4 && b[0] == 0x21 && b[1] == 0xBB && b[2] == 0x0C;
                });
                if (chgResp != null && chgResp[3] == 0x01) charging = true;

                byte[] batReq = new byte[31];
                batReq[0] = 0x21; batReq[1] = 0xBB; batReq[2] = 0x0B;
                byte[] batResp = QueryMatched(iface, batReq, 500, delegate(byte[] b, int r)
                {
                    return r >= 4 && b[0] == 0x21 && b[1] == 0xBB && b[2] == 0x0B;
                });
                if (batResp == null) return null;
                int level = batResp[3];
                if (level < 1 || level > 100) return null;

                return MakeHeadsetDevice("hyperx:" + iface.GroupKey, ResolveHeadsetName(iface, "HyperX Cloud Alpha Wireless"), level, charging);
            }

            // Cloud II Wireless (HP 0x03F0:0x0696 / 0x018B)
            if (iface.Vid == HpHyperXVid && (iface.Pid == 0x0696 || iface.Pid == 0x018B) && iface.UsagePage == 0xFF90)
            {
                byte[] batReq = new byte[52];
                batReq[0] = 0x06; batReq[1] = 0xFF; batReq[2] = 0xBB; batReq[3] = 0x02;
                byte[] batResp = QueryMatchedRetry(iface, batReq, 600, delegate(byte[] b, int r)
                {
                    return r >= 8 && b[0] == 0x06 && b[1] == 0xFF && b[2] == 0xBB && b[3] == 0x02;
                });
                if (batResp == null) return null;
                int level = batResp[7];
                if (level < 1 || level > 100) return null;

                bool charging = false;
                byte[] chgReq = new byte[52];
                chgReq[0] = 0x06; chgReq[1] = 0xFF; chgReq[2] = 0xBB; chgReq[3] = 0x03;
                byte[] chgResp = QueryMatched(iface, chgReq, 500, delegate(byte[] b, int r)
                {
                    return r >= 5 && b[0] == 0x06 && b[1] == 0xFF && b[2] == 0xBB && b[3] == 0x03;
                });
                if (chgResp != null) charging = chgResp[4] == 1;

                return MakeHeadsetDevice("hyperx:" + iface.GroupKey, ResolveHeadsetName(iface, "HyperX Cloud II Wireless"), level, charging);
            }

            // Cloud III S Wireless (HP 0x03F0:0x02CC)
            if (iface.Vid == HpHyperXVid && iface.Pid == 0x02CC && iface.UsagePage == 0x01C0)
            {
                byte[] linkReq = new byte[64];
                linkReq[0] = 0x0C; linkReq[1] = 0x02; linkReq[2] = 0x03; linkReq[3] = 0x01; linkReq[5] = 0x02;
                byte[] linkResp = QueryMatched(iface, linkReq, 500, delegate(byte[] b, int r)
                {
                    return r >= 7 && b[0] == 0x0C && b[3] == 0x01 && b[5] == 0x02;
                });
                if (linkResp == null || linkResp[6] != 0x02) return null;

                byte[] batReq = new byte[64];
                batReq[0] = 0x0C; batReq[1] = 0x02; batReq[2] = 0x03; batReq[3] = 0x01; batReq[5] = 0x06;
                byte[] batResp = QueryMatched(iface, batReq, 500, delegate(byte[] b, int r)
                {
                    return r >= 7 && b[0] == 0x0C && b[3] == 0x01 && b[5] == 0x06;
                });
                if (batResp == null) return null;
                int level = batResp[6];
                if (level < 1 || level > 100) return null;

                bool charging = false;
                byte[] chgReq = new byte[64];
                chgReq[0] = 0x0C; chgReq[1] = 0x02; chgReq[2] = 0x03; chgReq[3] = 0x01; chgReq[5] = 0x48;
                byte[] chgResp = QueryMatched(iface, chgReq, 500, delegate(byte[] b, int r)
                {
                    return r >= 7 && b[0] == 0x0C && b[3] == 0x01 && b[5] == 0x48;
                });
                if (chgResp != null) charging = chgResp[6] == 0x01;

                return MakeHeadsetDevice("hyperx:" + iface.GroupKey, ResolveHeadsetName(iface, "HyperX Cloud III S Wireless"), level, charging);
            }

            // Cloud Flight Wireless (Kingston 0x0951:0x16C4 / 0x1723)
            if (iface.Vid == KingstonHyperXVid && (iface.Pid == 0x16C4 || iface.Pid == 0x1723) && iface.UsagePage >= 0xFF00)
            {
                byte[] req = new byte[20];
                req[0] = 0x21; req[1] = 0xFF; req[2] = 0x05;
                byte[] resp = QueryMatched(iface, req, 600, delegate(byte[] b, int r)
                {
                    return r == 15 || r == 20;
                });
                int level;
                bool charging;
                if (!TryParseHyperXCloudFlight(resp, out level, out charging)) return null;
                return MakeHeadsetDevice("hyperx:" + iface.GroupKey, ResolveHeadsetName(iface, "HyperX Cloud Flight Wireless"), level, charging);
            }

            return null;
        }

        internal static bool TryParseHyperXCloudFlight(byte[] data, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || (data.Length != 15 && data.Length != 20)) return false;

            int voltage = (data[3] << 8) | data[4];
            if (voltage <= 0 || voltage > 0x100B) return false; // 充电态高压不携带百分比

            int pct = EstimateHyperXFlightPercent(voltage);
            if (pct < 1 || pct > 100) return false;
            level = pct;
            return true;
        }

        private static int EstimateHyperXFlightPercent(int voltage)
        {
            if (voltage <= 3648) return Math.Max(0, (int)Math.Round(0.00125 * voltage));
            if (voltage > 3975) return 100;

            double v = voltage;
            double est = 0.00000002547505 * Math.Pow(v, 4)
                       - 0.0003900299 * Math.Pow(v, 3)
                       + 2.238321 * Math.Pow(v, 2)
                       - 5706.256 * v
                       + 5452299.0;
            int pct = (int)Math.Round(est);
            if (pct < 0) return 0;
            if (pct > 100) return 100;
            return pct;
        }

        // -------------------- ATK / MCHOSE (UsagePage 0xFF90, Report 0x55) --------------------
        private static DeviceInfo TryScanAtkMchose(HidIface iface)
        {
            string fallback;
            if (iface.Vid == AtkVid && iface.Pid == 0x12D6) fallback = "ATK Neptune N9 V2 Ultra";
            else if (iface.Vid == MchoseX9Vid && iface.Pid == 0x6045) fallback = "MCHOSE X9 Wireless";
            else if (iface.Vid == MchoseV9Vid && iface.Pid == 0x385D) fallback = "MCHOSE V9 Pro Wireless";
            else return null;

            if (iface.UsagePage != 0xFF90) return null;

            byte[] req = new byte[64];
            req[0] = 0x55; req[1] = 0x65; req[2] = 0x01;
            byte[] resp = QueryMatchedRetry(iface, req, 500, delegate(byte[] b, int r)
            {
                return r >= 4 && b[0] == 0x55 && b[1] == 0x65;
            });

            int level;
            bool charging;
            if (!TryParseAtkMchoseHeadset(resp, out level, out charging)) return null;
            return MakeHeadsetDevice("hs:" + iface.GroupKey, ResolveHeadsetName(iface, fallback), level, charging);
        }

        internal static bool TryParseAtkMchoseHeadset(byte[] data, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (data == null || data.Length < 4) return false;
            if (data[0] != 0x55 || data[1] != 0x65) return false;
            if (data[3] != 0x02 && data[3] != 0x03) return false;

            level = data[2];
            if (level < 1 || level > 100) return false;
            charging = data[3] == 0x03;
            return true;
        }

        private static string ResolveHeadsetName(HidIface iface, string fallback)
        {
            string prod = CleanName(iface.Product);
            if (!string.IsNullOrEmpty(prod) && !IsGenericReceiverName(prod))
            {
                return prod;
            }
            return fallback;
        }
    }
}
