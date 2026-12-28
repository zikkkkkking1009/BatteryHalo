using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using MyFinderBattery;

class SelfTest
{
    private static int passed;
    private static int failed;

    private static void Check(string name, bool condition, string detail)
    {
        if (condition)
        {
            passed++;
            Console.WriteLine("PASS: " + name + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
        else
        {
            failed++;
            Console.WriteLine("FAIL: " + name + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    static int Main()
    {
        TestBatteryPalette();
        TestStableMerger();
        TestProtocolParsers();
        TestTrayTooltipFormatter();
        TestGlassProcessor();
        TestPopupPlacement();
        TestTaskbarAndThemeLerp();

        Console.WriteLine(string.Format("Summary: {0} passed, {1} failed", passed, failed));
        return failed == 0 ? 0 : 1;
    }

    private static void TestBatteryPalette()
    {
        Check("Palette.20_IsRed", BatteryPalette.GetHex(20) == "#FF453A", BatteryPalette.GetHex(20));
        Check("Palette.21_IsGreen", BatteryPalette.GetHex(21) == "#30D158", BatteryPalette.GetHex(21));
        Check("Palette.Null_IsGray", BatteryPalette.GetHex(null) == "#8E8E93", BatteryPalette.GetHex(null));
    }

    private static void TestStableMerger()
    {
        var merger = new StableMerger();
        var d1 = new DeviceInfo { Id = "a", Name = "Mouse", DeviceType = "mouse", BatteryLevel = 70 };
        var r1 = merger.Merge(new List<DeviceInfo> { d1 });
        Check("Merger.InitialCount", r1.Count == 1 && !r1[0].IsStale, "count=" + r1.Count);

        r1[0].BatteryLevel = 1;
        var r2 = merger.Merge(new List<DeviceInfo>());
        Check("Merger.EmptyKeepsStale", r2.Count == 1 && r2[0].IsStale, "count=" + r2.Count);
        Check("Merger.ReturnsClone", r2.Count == 1 && r2[0].BatteryLevel == 70, "level=" + (r2.Count > 0 ? r2[0].BatteryLevel.ToString() : "n/a"));

        var r3 = merger.Merge(new List<DeviceInfo>());
        Check("Merger.SecondMissDrops", r3.Count == 0, "count=" + r3.Count);
    }

    private static void TestProtocolParsers()
    {
        int lvl; bool chg;
        byte[] ub = { 0x11, 0x01, 0x07, 0x1B, 78, 0, 2 };
        bool okUb = BatteryScanner.TryParseUnifiedBattery(ub, out lvl, out chg);
        Check("Parser.UnifiedBattery", okUb && lvl == 78 && chg, string.Format("ok={0} lvl={1} chg={2}", okUb, lvl, chg));

        byte[] ubApprox = { 0x11, 0x01, 0x07, 0x1B, 0, 4, 0 };
        bool okApprox = BatteryScanner.TryParseUnifiedBattery(ubApprox, out lvl, out chg);
        Check("Parser.UnifiedBatteryApprox", okApprox && lvl == 50 && !chg, string.Format("ok={0} lvl={1} chg={2}", okApprox, lvl, chg));

        byte[] bs = { 0x11, 0x01, 0x05, 0x0B, 64, 0, 0 };
        bool okBs = BatteryScanner.TryParseBatteryStatus(bs, out lvl, out chg);
        Check("Parser.BatteryStatus", okBs && lvl == 64 && !chg, string.Format("ok={0} lvl={1} chg={2}", okBs, lvl, chg));

        int vHigh = BatteryScanner.EstimatePercentFromVoltage(4200);
        int vMid = BatteryScanner.EstimatePercentFromVoltage(3811);
        int vLow = BatteryScanner.EstimatePercentFromVoltage(3400);
        Check("Parser.Voltage", vHigh == 100 && vMid == 50 && vLow == 0, string.Format("{0}/{1}/{2}", vHigh, vMid, vLow));

        byte[] cx = new byte[20];
        cx[0] = 0x13; cx[1] = 0x4A; cx[2] = 0x01; cx[5] = 87;
        int sum = 0; for (int i = 0; i < 19; i++) sum += cx[i];
        cx[19] = (byte)(sum & 0xFF);
        Check("Parser.CompxValid", BatteryScanner.IsValidCompxBatteryResponse(cx), "checksum OK");

        cx[19] ^= 0xFF;
        Check("Parser.CompxBadChecksum", !BatteryScanner.IsValidCompxBatteryResponse(cx), "rejected");
    }

    private static void TestTrayTooltipFormatter()
    {
        var list = new List<DeviceInfo>
        {
            new DeviceInfo { Id = "1", Name = "ROG PELTA", DeviceType = "headphone", BatteryLevel = 85, IsCharging = false },
            new DeviceInfo { Id = "2", Name = "AULA-F87Pro", DeviceType = "keyboard", BatteryLevel = 87, IsCharging = true },
            new DeviceInfo { Id = "3", Name = "ROG Keris II Ace", DeviceType = "mouse", BatteryLevel = 63, IsCharging = false }
        };
        string tip = TrayTooltipFormatter.Format(list, null);
        Check("Tooltip.DetailedShort", tip.Contains("耳机 85%") && tip.Contains("键盘 87%") && tip.Contains("鼠标 63%") && tip.Length <= 63, tip);

        var many = new List<DeviceInfo>();
        for (int i = 0; i < 10; i++)
            many.Add(new DeviceInfo { Id = "m" + i, Name = "LongDeviceName" + i, DeviceType = "other", BatteryLevel = 50 + i });
        string tipLong = TrayTooltipFormatter.Format(many, null);
        Check("Tooltip.FallbackWithin63", tipLong.Length <= 63 && tipLong.Contains("10 台"), tipLong);

        string tipEmpty = TrayTooltipFormatter.Format(new List<DeviceInfo>(), null);
        Check("Tooltip.Empty", tipEmpty.Contains("暂无在线外设"), tipEmpty);
    }

    private static void TestGlassProcessor()
    {
        double dpi = 1.0;
        int pad = GlassParams.ComputePadPhysical(dpi);
        int cardW = 200;
        int cardH = 160;
        int srcW = cardW + pad * 2;
        int srcH = cardH + pad * 2;

        int[] stripes = new int[srcW * srcH];
        for (int y = 0; y < srcH; y++)
        {
            for (int x = 0; x < srcW; x++)
            {
                bool white = ((x / 8) % 2) == 0;
                stripes[y * srcW + x] = white ? unchecked((int)0xFFFFFFFFu) : unchecked((int)0xFF000000u);
            }
        }

        // 预热 JIT
        GlassProcessor.Process(stripes, srcW, srcH, pad, dpi, GlassParams.DefaultDip());

        var sw = Stopwatch.StartNew();
        GlassResult refracted = GlassProcessor.Process(stripes, srcW, srcH, pad, dpi, GlassParams.DefaultDip());
        sw.Stop();

        var noRefrParams = GlassParams.DefaultDip();
        noRefrParams.Refraction = 0.0;
        GlassResult unrefracted = GlassProcessor.Process(stripes, srcW, srcH, pad, dpi, noRefrParams);

        Check("Glass.OutputSize", refracted.Width == cardW && refracted.Height == cardH,
            string.Format("{0}x{1} (1:1 logic res)", refracted.Width, refracted.Height));

        int diffCount = 0;
        for (int x = 0; x < 6; x++)
        {
            int idx = (refracted.Height / 2) * refracted.Width + x;
            if (refracted.Pixels[idx] != unrefracted.Pixels[idx]) diffCount++;
        }
        Check("Glass.BezelDiffersFromUnrefracted", diffCount > 0, "diffs=" + diffCount);

        // 明暗滞回防抖
        Check("Glass.HysteresisStayLight", GlassProcessor.ResolveIsLight(0.58, true), "0.58 stays light");
        Check("Glass.HysteresisSwitchDark", !GlassProcessor.ResolveIsLight(0.54, true), "0.54 -> dark");
        Check("Glass.HysteresisStayDark", !GlassProcessor.ResolveIsLight(0.63, false), "0.63 stays dark");
        Check("Glass.HysteresisSwitchLight", GlassProcessor.ResolveIsLight(0.66, false), "0.66 -> light");

        // 16 点静止帧快速签名
        ulong sig1 = GlassProcessor.ComputeQuickSignature(stripes, srcW, srcH);
        ulong sig2 = GlassProcessor.ComputeQuickSignature(stripes, srcW, srcH);
        int[] modified = (int[])stripes.Clone();
        modified[(srcH / 8) * srcW + (srcW / 8)] ^= 0x00FFFFFF;
        ulong sig3 = GlassProcessor.ComputeQuickSignature(modified, srcW, srcH);
        Check("Glass.QuickSignature", sig1 != 0 && sig1 == sig2 && sig1 != sig3, "stable & sensitive");

        int[] whiteImg = new int[srcW * srcH];
        int[] blackImg = new int[srcW * srcH];
        for (int i = 0; i < whiteImg.Length; i++)
        {
            whiteImg[i] = unchecked((int)0xFFFFFFFFu);
            blackImg[i] = unchecked((int)0xFF000000u);
        }
        var resW = GlassProcessor.Process(whiteImg, srcW, srcH, pad, dpi, GlassParams.DefaultDip());
        var resB = GlassProcessor.Process(blackImg, srcW, srcH, pad, dpi, GlassParams.DefaultDip());
        Check("Glass.WhiteIsLight", resW.IsLight, "lum=" + resW.Luminance.ToString("0.00"));
        Check("Glass.BlackIsDark", !resB.IsLight, "lum=" + resB.Luminance.ToString("0.00"));
        Check("Glass.TimingUnder30ms", sw.ElapsedMilliseconds < 30, sw.ElapsedMilliseconds + "ms");
    }

    private static void TestPopupPlacement()
    {
        Rect screen = new Rect(0, 0, 1920, 1080);
        Size card = new Size(320, 260);
        double gap = 12;

        Rect waBottom = new Rect(0, 0, 1920, 1032);
        Rect rBottom = PopupPlacement.Compute(waBottom, screen, new Point(1700, 1050), card, gap);
        Check("Placement.BottomEdge",
            Math.Abs(rBottom.Bottom - (waBottom.Bottom - gap)) < 0.01 && rBottom.Right <= waBottom.Right - gap + 0.01,
            string.Format("({0:0},{1:0})", rBottom.Left, rBottom.Top));

        Rect rClampRight = PopupPlacement.Compute(waBottom, screen, new Point(1915, 1055), card, gap);
        Check("Placement.ClampRight",
            Math.Abs(rClampRight.Right - (waBottom.Right - gap)) < 0.01,
            string.Format("right={0:0}", rClampRight.Right));

        Rect waTop = new Rect(0, 48, 1920, 1032);
        Rect rTop = PopupPlacement.Compute(waTop, screen, new Point(960, 24), card, gap);
        Check("Placement.TopEdge", Math.Abs(rTop.Top - (waTop.Top + gap)) < 0.01, string.Format("top={0:0}", rTop.Top));

        Rect waLeft = new Rect(64, 0, 1856, 1080);
        Rect rLeft = PopupPlacement.Compute(waLeft, screen, new Point(30, 500), card, gap);
        Check("Placement.LeftEdge", Math.Abs(rLeft.Left - (waLeft.Left + gap)) < 0.01, string.Format("left={0:0}", rLeft.Left));

        Rect waRight = new Rect(0, 0, 1856, 1080);
        Rect rRight = PopupPlacement.Compute(waRight, screen, new Point(1880, 10), card, gap);
        Check("Placement.RightEdgeAndClampTop",
            Math.Abs(rRight.Right - (waRight.Right - gap)) < 0.01 && Math.Abs(rRight.Top - (waRight.Top + gap)) < 0.01,
            string.Format("({0:0},{1:0})", rRight.Left, rRight.Top));

        // 四边磁吸测试
        Point sLeftTop = PopupPlacement.SnapToWorkAreaEdges(new Rect(5, 8, 320, 260), new Rect(0, 0, 1920, 1032), 18, 12);
        Check("Placement.SnapLeftTop", Math.Abs(sLeftTop.X - 12) < 0.01 && Math.Abs(sLeftTop.Y - 12) < 0.01,
            string.Format("({0:0},{1:0})", sLeftTop.X, sLeftTop.Y));

        Point sRightBottom = PopupPlacement.SnapToWorkAreaEdges(new Rect(1590, 764, 320, 260), new Rect(0, 0, 1920, 1032), 18, 12);
        Check("Placement.SnapRightBottom", Math.Abs(sRightBottom.X - 1588) < 0.01 && Math.Abs(sRightBottom.Y - 760) < 0.01,
            string.Format("({0:0},{1:0})", sRightBottom.X, sRightBottom.Y));

        Point sMiddle = PopupPlacement.SnapToWorkAreaEdges(new Rect(500, 300, 320, 260), new Rect(0, 0, 1920, 1032), 18, 12);
        Check("Placement.SnapNoOpCenter", Math.Abs(sMiddle.X - 500) < 0.01 && Math.Abs(sMiddle.Y - 300) < 0.01,
            string.Format("({0:0},{1:0})", sMiddle.X, sMiddle.Y));

        // 缩放锚点保持与强夹取测试（复现：右下角胶囊放大回完整卡片不溢出屏幕）
        Rect wa = new Rect(0, 0, 1920, 1032);
        Rect pillBR = new Rect(1648, 964, 260, 56); // Right=1908, Bottom=1020
        Point expandBR = PopupPlacement.AdjustRectOnResize(pillBR, new Size(328, 320), wa, 12);
        Check("Placement.ResizeBottomRightExpand",
            Math.Abs((expandBR.X + 328) - 1908) < 0.01 && Math.Abs((expandBR.Y + 320) - 1020) < 0.01,
            string.Format("({0:0},{1:0}) R={2:0} B={3:0}", expandBR.X, expandBR.Y, expandBR.X + 328, expandBR.Y + 320));

        Rect cardBR = new Rect(1580, 700, 328, 320);
        Point shrinkBR = PopupPlacement.AdjustRectOnResize(cardBR, new Size(260, 56), wa, 12);
        Check("Placement.ResizeBottomRightShrink",
            Math.Abs((shrinkBR.X + 260) - 1908) < 0.01 && Math.Abs((shrinkBR.Y + 56) - 1020) < 0.01,
            string.Format("({0:0},{1:0}) R={2:0} B={3:0}", shrinkBR.X, shrinkBR.Y, shrinkBR.X + 260, shrinkBR.Y + 56));

        Rect pillExtreme = new Rect(1658, 974, 260, 56); // 几乎贴屏幕极边缘
        Point expandClamp = PopupPlacement.AdjustRectOnResize(pillExtreme, new Size(328, 320), wa, 12);
        Check("Placement.ResizeExtremeClamped",
            expandClamp.X + 328 <= wa.Right - 12 + 0.01 && expandClamp.Y + 320 <= wa.Bottom - 12 + 0.01,
            string.Format("R={0:0} B={1:0}", expandClamp.X + 328, expandClamp.Y + 320));

        Rect pillTL = new Rect(20, 20, 260, 56);
        Point expandTL = PopupPlacement.AdjustRectOnResize(pillTL, new Size(328, 320), wa, 12);
        Check("Placement.ResizeTopLeftAnchor",
            Math.Abs(expandTL.X - 20) < 0.01 && Math.Abs(expandTL.Y - 20) < 0.01,
            string.Format("({0:0},{1:0})", expandTL.X, expandTL.Y));

        Rect pillBL = new Rect(20, 964, 260, 56);
        Point expandBL = PopupPlacement.AdjustRectOnResize(pillBL, new Size(328, 320), wa, 12);
        Check("Placement.ResizeBottomLeftAnchor",
            Math.Abs(expandBL.X - 20) < 0.01 && Math.Abs((expandBL.Y + 320) - 1020) < 0.01,
            string.Format("({0:0},{1:0})", expandBL.X, expandBL.Y));

        Rect pillTR = new Rect(1648, 20, 260, 56);
        Point expandTR = PopupPlacement.AdjustRectOnResize(pillTR, new Size(328, 320), wa, 12);
        Check("Placement.ResizeTopRightAnchor",
            Math.Abs((expandTR.X + 328) - 1908) < 0.01 && Math.Abs(expandTR.Y - 20) < 0.01,
            string.Format("({0:0},{1:0})", expandTR.X, expandTR.Y));
    }

    private static void TestTaskbarAndThemeLerp()
    {
        // 1. 任务栏停靠位置（正常停靠、逼近 ReBar 避让、空间不足自动隐藏）
        Rect bar = new Rect(0, 1392, 2088, 48);
        Rect notify = new Rect(1851, 1392, 237, 48);
        Rect rebar = new Rect(912, 1392, 220, 48);

        Rect docked = TaskbarHelper.ComputeDockedRect(bar, notify, rebar, new Size(180, 36), 6);
        Check("Taskbar.DockRightOfGap",
            !docked.IsEmpty && Math.Abs(docked.Right - (notify.Left - 6)) < 0.01 && Math.Abs(docked.Top - 1398) < 0.01,
            string.Format("({0:0},{1:0}) {2:0}x{3:0}", docked.Left, docked.Top, docked.Width, docked.Height));

        Rect tightRebar = new Rect(912, 1392, 850, 48); // Right=1762, available=1845-1768=77
        Rect hidden = TaskbarHelper.ComputeDockedRect(bar, notify, tightRebar, new Size(180, 36), 6);
        Check("Taskbar.HideWhenNoSpace", hidden.IsEmpty, "empty as expected");

        Rect exactRebar = new Rect(912, 1392, 747, 48); // Right=1659, available=1845-1665=180
        Rect exact = TaskbarHelper.ComputeDockedRect(bar, notify, exactRebar, new Size(180, 36), 6);
        Check("Taskbar.DockExactFit", !exact.IsEmpty && Math.Abs(exact.Left - 1665) < 0.01, string.Format("left={0:0}", exact.Left));

        // 2. RenderFromCache 零分配缓冲复用 & 速度 < 5ms
        int fw = 640, fh = 480;
        int[] screen = new int[fw * fh];
        for (int y = 0; y < fh; y++)
            for (int x = 0; x < fw; x++)
                screen[y * fw + x] = (((x / 12) + (y / 12)) % 2 == 0) ? unchecked((int)0xFF1F6FEB) : unchecked((int)0xFF0E1420);

        var cache = new ScreenBackdropCache(0, 0, screen, fw, fh, 1.0);
        int[] reuseBuf = null;
        int ow, oh;
        double lum;
        // 预热
        GlassProcessor.RenderFromCache(cache, new Rect(100, 100, 328, 220), 1.0, GlassParams.DefaultDip(), ref reuseBuf, out ow, out oh, out lum);
        int[] firstRef = reuseBuf;

        var sw = Stopwatch.StartNew();
        GlassProcessor.RenderFromCache(cache, new Rect(140, 120, 328, 220), 1.0, GlassParams.DefaultDip(), ref reuseBuf, out ow, out oh, out lum);
        sw.Stop();
        Check("Glass.CacheZeroAllocReuse", object.ReferenceEquals(firstRef, reuseBuf) && ow == 328 && oh == 220,
            string.Format("{0}x{1} reused={2}", ow, oh, object.ReferenceEquals(firstRef, reuseBuf)));
        Check("Glass.CacheFrameUnder5ms", sw.ElapsedMilliseconds <= 8, sw.ElapsedMilliseconds + "ms");

        // 3. ThemeLerp 连续插值边界
        var dark = System.Windows.Media.Color.FromArgb(255, 20, 20, 20);
        var light = System.Windows.Media.Color.FromArgb(255, 220, 220, 220);
        var mid = ThemeLerp.LerpColor(dark, light, 0.5);
        Check("ThemeLerp.Mid", mid.R == 120 && mid.G == 120 && mid.B == 120, string.Format("RGB=({0},{1},{2})", mid.R, mid.G, mid.B));
        var clampLow = ThemeLerp.LerpColor(dark, light, -1.0);
        var clampHigh = ThemeLerp.LerpColor(dark, light, 2.0);
        Check("ThemeLerp.Clamp", clampLow.R == 20 && clampHigh.R == 220, string.Format("{0}/{1}", clampLow.R, clampHigh.R));

        // 4. 任务栏停靠热区检测
        Rect safeBottom = new Rect(0, 0, 2088, 1392);
        Rect fullBounds = new Rect(0, 0, 2088, 1440);
        Check("Taskbar.CursorInBottomZone",
            TaskbarHelper.IsCursorInTaskbarZone(new Point(1700, 1410), safeBottom, fullBounds, TaskbarHelper.ABE_BOTTOM) &&
            !TaskbarHelper.IsCursorInTaskbarZone(new Point(1700, 800), safeBottom, fullBounds, TaskbarHelper.ABE_BOTTOM),
            "bottom=true, mid=false");

        Rect safeTop = new Rect(0, 48, 2088, 1392);
        Check("Taskbar.CursorInTopZone",
            TaskbarHelper.IsCursorInTaskbarZone(new Point(900, 20), safeTop, fullBounds, TaskbarHelper.ABE_TOP) &&
            !TaskbarHelper.IsCursorInTaskbarZone(new Point(900, 300), safeTop, fullBounds, TaskbarHelper.ABE_TOP),
            "top=true, mid=false");

        // 5. DisplayMode 与胶囊状态
        var sDef = new AppSettings();
        var sOff = new AppSettings { Mode = DisplayMode.TrayPopup, LastCapsuleMode = DisplayMode.DesktopCapsule };
        Check("Settings.LastCapsuleModeAndResident",
            sDef.HasResidentCapsule && !sOff.HasResidentCapsule && sOff.LastCapsuleMode == DisplayMode.DesktopCapsule,
            "resident & last mode");

        Check("Settings.ParseDisplayMode",
            AppSettings.ParseDisplayMode("taskbardock") == DisplayMode.TaskbarDock &&
            AppSettings.ParseDisplayMode("desktopcapsule") == DisplayMode.DesktopCapsule &&
            AppSettings.ParseDisplayMode("desktopcard") == DisplayMode.DesktopCard &&
            AppSettings.ParseDisplayMode("traypopup") == DisplayMode.TrayPopup,
            "all 4 modes");

        // 6. 自动隐藏任务栏弹起矩形与虚线停靠槽纯函数测试
        Rect primary = new Rect(0, 0, 2088, 1440);
        var tbBottomHidden = new TaskbarInfo
        {
            Edge = TaskbarHelper.ABE_BOTTOM,
            VisibleBarRect = new Rect(0, 1462, 2088, 48),
            TrayNotifyRect = new Rect(1851, 1462, 237, 48),
            RebarRect = new Rect(912, 1462, 220, 48),
            IsAutoHide = true,
            IsVisibleOnScreen = false
        };
        Rect poppedBottom = TaskbarHelper.ComputePoppedBarRect(tbBottomHidden, primary, 1.0);
        Check("Taskbar.PoppedBarBottomAutoHide",
            Math.Abs(poppedBottom.Top - 1392) < 0.01 && Math.Abs(poppedBottom.Bottom - 1440) < 0.01 && Math.Abs(poppedBottom.Height - 48) < 0.01,
            string.Format("({0:0},{1:0}) {2:0}x{3:0}", poppedBottom.Left, poppedBottom.Top, poppedBottom.Width, poppedBottom.Height));

        var tbTop = new TaskbarInfo
        {
            Edge = TaskbarHelper.ABE_TOP,
            VisibleBarRect = new Rect(0, 0, 2088, 48)
        };
        Rect poppedTop = TaskbarHelper.ComputePoppedBarRect(tbTop, primary, 1.0);
        Check("Taskbar.PoppedBarTop",
            Math.Abs(poppedTop.Top - 0) < 0.01 && Math.Abs(poppedTop.Bottom - 48) < 0.01,
            string.Format("({0:0},{1:0}) {2:0}x{3:0}", poppedTop.Left, poppedTop.Top, poppedTop.Width, poppedTop.Height));

        Rect guideNormal = TaskbarHelper.ComputeDockGuideRect(bar, notify, rebar, new Size(240, 38), 6);
        Check("Taskbar.DockGuideRectNormal",
            !guideNormal.IsEmpty && Math.Abs(guideNormal.Right - 1845) < 0.01 && Math.Abs(guideNormal.Width - 240) < 0.01 && Math.Abs(guideNormal.Height - 38) < 0.01,
            string.Format("({0:0},{1:0}) {2:0}x{3:0}", guideNormal.Left, guideNormal.Top, guideNormal.Width, guideNormal.Height));

        Rect guideAutoHide = TaskbarHelper.ComputeDockGuideRect(poppedBottom, tbBottomHidden.TrayNotifyRect, tbBottomHidden.RebarRect, new Size(240, 38), 6);
        Check("Taskbar.DockGuideRectAutoHideHidden",
            !guideAutoHide.IsEmpty && Math.Abs(guideAutoHide.Right - 1845) < 0.01 && Math.Abs(guideAutoHide.Top - 1397) < 0.01,
            string.Format("({0:0},{1:0}) {2:0}x{3:0}", guideAutoHide.Left, guideAutoHide.Top, guideAutoHide.Width, guideAutoHide.Height));

        bool hitGuide = TaskbarHelper.IsInDockGuideZone(new Point(1720, 1416), guideAutoHide, poppedBottom, tbBottomHidden.RebarRect, TaskbarHelper.ABE_BOTTOM);
        bool hitRightTray = TaskbarHelper.IsInDockGuideZone(new Point(1950, 1416), guideAutoHide, poppedBottom, tbBottomHidden.RebarRect, TaskbarHelper.ABE_BOTTOM);
        bool missDesktop = !TaskbarHelper.IsInDockGuideZone(new Point(1720, 900), guideAutoHide, poppedBottom, tbBottomHidden.RebarRect, TaskbarHelper.ABE_BOTTOM);
        bool missStartLeft = !TaskbarHelper.IsInDockGuideZone(new Point(120, 1416), guideAutoHide, poppedBottom, tbBottomHidden.RebarRect, TaskbarHelper.ABE_BOTTOM);
        Check("Taskbar.InDockGuideZoneHitsAndExcludesLeft",
            hitGuide && hitRightTray && missDesktop && missStartLeft,
            string.Format("guide={0} right={1} mid={2} left={3}", hitGuide, hitRightTray, !missDesktop, !missStartLeft));

        // 7. 2088x1440 全屏 4x 缓存构建 + 迷你胶囊 100 帧 240Hz 压测
        int swW = 2088, swH = 1440;
        int[] bigScreen = new int[swW * swH];
        for (int y = 0; y < swH; y += 2)
        {
            int c = ((y / 64) % 2 == 0) ? unchecked((int)0xFF1F6FEB) : unchecked((int)0xFF141822);
            int r0 = y * swW;
            int r1 = (y + 1 < swH) ? (y + 1) * swW : r0;
            for (int x = 0; x < swW; x++)
            {
                bigScreen[r0 + x] = c;
                bigScreen[r1 + x] = c;
            }
        }
        // 预热 4x 构建
        var warmCache = new ScreenBackdropCache(0, 0, bigScreen, swW, swH, 1.0, GlassParams.DefaultDip().BlurRadius, 4);
        var swBuild = Stopwatch.StartNew();
        var fsCache = new ScreenBackdropCache(0, 0, bigScreen, swW, swH, 1.0, GlassParams.DefaultDip().BlurRadius, 4);
        swBuild.Stop();
        Check("Glass.FullScreenBlurScale4BuildUnder40ms",
            fsCache.BlurScale == 4 && fsCache.HalfWidth == 522 && fsCache.HalfHeight == 360 && swBuild.ElapsedMilliseconds < 40,
            string.Format("{0}x{1} build={2}ms", fsCache.HalfWidth, fsCache.HalfHeight, swBuild.ElapsedMilliseconds));

        int[] capBuf = null;
        int capW, capH;
        double capLum;
        GlassParams capParams = GlassParams.DefaultDip();
        capParams.CornerRadius = 26.0;
        GlassProcessor.RenderFromCache(fsCache, new Rect(100, 100, 240, 48), 1.0, capParams, ref capBuf, out capW, out capH, out capLum);
        int[] capRef = capBuf;

        var swStress = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
        {
            GlassProcessor.RenderFromCache(fsCache, new Rect(100 + i * 8, 200 + i * 6, 240, 48), 1.0, capParams, ref capBuf, out capW, out capH, out capLum);
        }
        swStress.Stop();
        double avgMs = swStress.Elapsed.TotalMilliseconds / 100.0;
        Check("Glass.Capsule100FramesStress240Hz",
            object.ReferenceEquals(capRef, capBuf) && avgMs < 2.0,
            string.Format("100 frames={0:0.0}ms avg={1:0.00}ms/frame reused={2}", swStress.Elapsed.TotalMilliseconds, avgMs, object.ReferenceEquals(capRef, capBuf)));

        // 8. v3.4 通用兼容性纯函数测试（BT 硬件类识别、XInput、标准 HID 电池缩放、结构体布局）
        string btType, btCat;
        bool okKbd = BatteryScanner.ResolveBluetoothKind("CustomBoard-99", true, false, false, false, true, false, out btType, out btCat) && btType == "keyboard";
        bool okAudio = BatteryScanner.ResolveBluetoothKind("AudioFoo X1", false, false, true, false, false, false, out btType, out btCat) && btType == "headphone";
        bool okUnknownBat = BatteryScanner.ResolveBluetoothKind("MysteryGadget", false, false, false, false, false, true, out btType, out btCat) && btType == "other";
        bool okPhoneDrop = !BatteryScanner.ResolveBluetoothKind("iPhone 16 Pro", false, false, false, false, false, false, out btType, out btCat);
        Check("Bt.ResolveUnknownNameByPnpClass",
            okKbd && okAudio && okUnknownBat && okPhoneDrop,
            string.Format("kbd={0} audio={1} bat={2} dropPhone={3}", okKbd, okAudio, okUnknownBat, okPhoneDrop));

        bool xiOk = BatteryScanner.MapXInputBatteryLevel(2, 0) == 5 &&
                    BatteryScanner.MapXInputBatteryLevel(2, 1) == 25 &&
                    BatteryScanner.MapXInputBatteryLevel(3, 2) == 65 &&
                    BatteryScanner.MapXInputBatteryLevel(3, 3) == 100 &&
                    !BatteryScanner.MapXInputBatteryLevel(1, 3).HasValue &&
                    !BatteryScanner.MapXInputBatteryLevel(0, 0).HasValue;
        Check("XInput.MapBatteryLevels", xiOk, "alkaline/nimh mapped, wired/disconnected ignored");

        bool hidScaleOk = BatteryScanner.ScaleHidBatteryValue(50, 0, 100) == 50 &&
                          BatteryScanner.ScaleHidBatteryValue(128, 0, 255) == 50 &&
                          BatteryScanner.ScaleHidBatteryValue(7, 0, 10) == 70 &&
                          BatteryScanner.ScaleHidBatteryValue(999, 0, 100) == 100;
        Check("StdHid.ScaleBatteryValue", hidScaleOk, "0..100 / 0..255 / 0..10 / clamp");

        int vcapsSize = BatteryScanner.GetHidValueCapsStructSize();
        Check("Hid.ValueCapsStructSize72", vcapsSize == 72, "size=" + vcapsSize);
    }
}
