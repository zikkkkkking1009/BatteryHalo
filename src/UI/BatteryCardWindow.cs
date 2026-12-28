using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MyFinderBattery
{
    public class BatteryCardWindow : Window
    {
        public const double CardWidthDip = 320.0;
        public const double ShadowMarginDip = 20.0;
        public const double CompactCornerRadius = 26.0;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private readonly AppSettings settings;
        private readonly Dictionary<string, DeviceRowView> deviceRows =
            new Dictionary<string, DeviceRowView>(StringComparer.OrdinalIgnoreCase);

        private Grid outerHost;
        private LiquidGlassSurface glassSurface;

        private StackPanel fullRoot;
        private StackPanel deviceListPanel;
        private TextBlock titleText;
        private TextBlock statusSubText;
        private TextBlock footerText;
        private TextBlock emptyText;
        private GlassButton refreshButton;
        private GlassButton actionButton;

        private StackPanel compactRoot;
        private StackPanel compactChipPanel;
        private GlassButton expandButton;
        private readonly List<CompactChipRefs> compactChips = new List<CompactChipRefs>();

        private class CompactChipRefs
        {
            public DeviceGlyph Glyph;
            public BatteryRing Ring;
            public TextBlock PctText;
            public TextBlock Bolt;
            public DeviceInfo Device;
        }

        private ScaleTransform cardScale;
        private TranslateTransform cardTranslate;
        private DispatcherTimer glassRefreshTimer;
        private int glassCapturingFlag;
        private long lastDeactivatedTimestamp;
        private bool isClosingAnim;
        private bool isAdjustingBounds;
        private bool hasCustomAnchor;
        private bool isCompactVisual;
        private bool isTransientPopup;
        private bool pendingDockToTaskbar;
        private System.Drawing.Point lastAnchorCursor;
        private string lastTaskbarEdge = "bottom";

        // 240Hz VSync 零 IPC 拖拽状态（彻底移除 SetWinEventHook 与空气墙）
        private DockGuideWindow dockGuide;
        private bool isPointerDown;
        private bool isDragging;
        private bool dragRenderingHooked;
        private System.Drawing.Point dragStartCursor;
        private double dragStartLeft;
        private double dragStartTop;
        private volatile ScreenBackdropCache dragCache;
        private int dragSessionId;
        private int[] dragPixelBuffer;
        private double dragDpiX = 1.0;
        private double dragDpiY = 1.0;
        private double lastDragRenderedLeft = double.NaN;
        private double lastDragRenderedTop = double.NaN;
        private long lastGlassRenderTimestamp;
        private Rect dragVirtualDip;
        private Rect dragPrimaryBoundsPhys;
        private Rect dragPoppedBarPhys;
        private Rect dragRebarPhys;
        private Rect dragGuidePhys;
        private uint dragTaskbarEdge;
        private bool dragDockSupported;
        private IntPtr dragTrayHwnd;
        private bool dragTaskbarAutoHide;
        private bool dragWokeTaskbar;
        private long lastWakeAttemptTimestamp;

        // 前台窗口变化轻量轮询（零原生钩子回调）
        private IntPtr lastObservedFgHwnd;
        private IntPtr extraExcludeHwnd;

        // 光学防抖与静止帧跳过状态
        private bool? lastIsLight;
        private ulong lastCaptureSig;
        private int lastCaptureW;
        private int lastCaptureH;
        private double currentThemeMix;
        private double lastAppliedThemeMix = -1.0;

        private List<DeviceInfo> lastDevices = new List<DeviceInfo>();
        private DateTime? lastUpdatedAt;

        public bool IsTransientPopup
        {
            get { return isTransientPopup; }
            set { isTransientPopup = value; UpdateActionButtonVisual(); }
        }

        public bool IsCompactVisual { get { return isCompactVisual; } }

        public bool IsPinned
        {
            get { return !isTransientPopup; }
        }

        public bool GlassEnabled
        {
            get { return !SystemParameters.HighContrast; }
        }

        public LiquidGlassSurface GlassSurface { get { return glassSurface; } }

        public event Action RefreshRequested;
        public event Action DockToTaskbarRequested;
        public event Action<DisplayMode> ModeChangeRequested;

        public void SetExtraExcludeHwnd(IntPtr hwnd)
        {
            extraExcludeHwnd = hwnd;
        }

        public bool WasJustDeactivated(int windowMs)
        {
            if (lastDeactivatedTimestamp == 0) return false;
            double elapsedMs = (Stopwatch.GetTimestamp() - lastDeactivatedTimestamp) * 1000.0 / Stopwatch.Frequency;
            return elapsedMs >= 0 && elapsedMs <= windowMs;
        }

        public BatteryCardWindow(AppSettings settings)
        {
            this.settings = settings ?? new AppSettings();
            InitializeWindow();
            BuildUI();
            ApplyLayoutMode(this.settings.Mode == DisplayMode.DesktopCapsule, false);
            ApplyThemeMix(0.0);
        }

        private void InitializeWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            PreviewMouseLeftButtonDown += OnWindowMouseDown;
            PreviewMouseMove += OnWindowMouseMove;
            PreviewMouseLeftButtonUp += OnWindowMouseUp;
            LostMouseCapture += delegate
            {
                if (isDragging && (System.Windows.Forms.Control.MouseButtons & MouseButtons.Left) != MouseButtons.Left)
                {
                    EndCustomDrag();
                }
            };

            SizeChanged += delegate(object s, SizeChangedEventArgs e)
            {
                if (!IsVisible || isAdjustingBounds || isDragging) return;
                if (e.PreviousSize.Width <= 0 || e.PreviousSize.Height <= 0) return;

                if (isTransientPopup && hasCustomAnchor)
                {
                    isAdjustingBounds = true;
                    try { PositionAtCursor(lastAnchorCursor); }
                    finally { isAdjustingBounds = false; }
                }
                else
                {
                    double dpiX, dpiY;
                    GetDpiScale(out dpiX, out dpiY);
                    var center = new System.Drawing.Point(
                        (int)Math.Round((Left + e.PreviousSize.Width * 0.5) * dpiX),
                        (int)Math.Round((Top + e.PreviousSize.Height * 0.5) * dpiY));
                    Screen screen = Screen.FromPoint(center);
                    Rect waDip = GetSafeWorkAreaDip(screen, dpiX, dpiY);

                    var oldCard = new Rect(
                        Left + ShadowMarginDip,
                        Top + ShadowMarginDip,
                        Math.Max(40, e.PreviousSize.Width - ShadowMarginDip * 2.0),
                        Math.Max(32, e.PreviousSize.Height - ShadowMarginDip * 2.0));
                    var newCardSize = new Size(
                        Math.Max(40, e.NewSize.Width - ShadowMarginDip * 2.0),
                        Math.Max(32, e.NewSize.Height - ShadowMarginDip * 2.0));

                    Point targetCardPos = PopupPlacement.AdjustRectOnResize(oldCard, newCardSize, waDip, 12.0);
                    isAdjustingBounds = true;
                    try
                    {
                        Left = targetCardPos.X - ShadowMarginDip;
                        Top = targetCardPos.Y - ShadowMarginDip;
                    }
                    finally { isAdjustingBounds = false; }

                    if (IsPinned) SavePinnedPosition();
                }

                InvalidateCaptureCache();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (IsVisible && GlassEnabled && !isDragging) RequestGlassCapture(true);
                }), DispatcherPriority.Render);
            };

            PreviewKeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == Key.Escape && !IsPinned)
                {
                    HideCard();
                    e.Handled = true;
                }
                else if (e.Key == Key.F5 || (e.Key == Key.R && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control))
                {
                    SetRefreshing();
                    if (RefreshRequested != null) RefreshRequested();
                    e.Handled = true;
                }
            };

            Deactivated += delegate
            {
                if (isDragging)
                {
                    if ((System.Windows.Forms.Control.MouseButtons & MouseButtons.Left) != MouseButtons.Left)
                    {
                        EndCustomDrag();
                    }
                    return;
                }
                if (!IsPinned && IsVisible && !isClosingAnim)
                {
                    lastDeactivatedTimestamp = Stopwatch.GetTimestamp();
                    HideCard();
                }
            };

            IsVisibleChanged += delegate
            {
                if (glassRefreshTimer != null)
                {
                    if (IsVisible) glassRefreshTimer.Start();
                    else glassRefreshTimer.Stop();
                }

                foreach (var kv in deviceRows)
                {
                    kv.Value.SetWindowActive(IsVisible);
                }
            };

            Closed += delegate
            {
                UnhookDragRendering();
                dragSessionId++;
                dragCache = null;
                if (dockGuide != null)
                {
                    try { dockGuide.Close(); } catch { }
                    dockGuide = null;
                }
            };

            glassRefreshTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
            glassRefreshTimer.Interval = TimeSpan.FromMilliseconds(600);
            glassRefreshTimer.Tick += delegate
            {
                if (!IsVisible || !GlassEnabled || isDragging) return;
                if (FullscreenDetector.IsFullscreenAppActive()) return;

                IntPtr fg = GetForegroundWindow();
                IntPtr myHwnd = new WindowInteropHelper(this).Handle;
                bool fgChanged = (fg != IntPtr.Zero && fg != myHwnd && fg != lastObservedFgHwnd);
                lastObservedFgHwnd = fg;
                RequestGlassCapture(fgChanged);
            };
        }

        private void HookDragRendering()
        {
            if (dragRenderingHooked) return;
            CompositionTarget.Rendering += OnDragRenderingFrame;
            dragRenderingHooked = true;
        }

        private void UnhookDragRendering()
        {
            if (!dragRenderingHooked) return;
            CompositionTarget.Rendering -= OnDragRenderingFrame;
            dragRenderingHooked = false;
        }

        private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject)
            {
                if (IsInteractiveControl((DependencyObject)e.OriginalSource))
                {
                    return;
                }
            }

            if (e.ClickCount == 2 && isCompactVisual)
            {
                if (ModeChangeRequested != null) ModeChangeRequested(DisplayMode.DesktopCard);
                e.Handled = true;
                return;
            }

            isPointerDown = true;
            isDragging = false;
            dragStartCursor = System.Windows.Forms.Cursor.Position;
            dragStartLeft = Left;
            dragStartTop = Top;
        }

        private void OnWindowMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!isPointerDown || e.LeftButton != MouseButtonState.Pressed)
            {
                if (isDragging) EndCustomDrag();
                return;
            }

            if (!isDragging)
            {
                System.Drawing.Point cur = System.Windows.Forms.Cursor.Position;
                if (Math.Abs(cur.X - dragStartCursor.X) < 4 && Math.Abs(cur.Y - dragStartCursor.Y) < 4) return;
                BeginCustomDrag(dragStartCursor);
            }

            // 拖拽移动与渲染统一交给 CompositionTarget.Rendering VSync 帧循环（绝不在 1000Hz MouseMove 内做重活）
            e.Handled = true;
        }

        private void OnWindowMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (isDragging)
            {
                EndCustomDrag();
                e.Handled = true;
            }
            isPointerDown = false;
        }

        // 从状态栏胶囊拖出时直接接管拖拽，用户无需松手重按（不夹取 SafeWorkArea，胶囊严格跟手）
        public void BeginDragFromExternal(System.Drawing.Point cursorPhysical, List<DeviceInfo> devices, DateTime? updatedAt)
        {
            isClosingAnim = false;
            isTransientPopup = false;
            hasCustomAnchor = false;
            pendingDockToTaskbar = false;

            ApplyLayoutMode(true, false);
            UpdateDevices(devices, updatedAt, false);

            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            Screen screen = Screen.FromPoint(cursorPhysical);
            Rect boundsDip = new Rect(
                screen.Bounds.Left / dpiX,
                screen.Bounds.Top / dpiY,
                screen.Bounds.Width / dpiX,
                screen.Bounds.Height / dpiY);

            double estW = ActualWidth > 0 ? ActualWidth : 240.0;
            double estH = ActualHeight > 0 ? ActualHeight : 88.0;
            double cardW = Math.Max(140, estW - ShadowMarginDip * 2.0);
            double cardH = Math.Max(40, estH - ShadowMarginDip * 2.0);

            double targetCardX = cursorPhysical.X / dpiX - cardW * 0.5;
            double targetCardY = cursorPhysical.Y / dpiY - cardH * 0.5;
            Point clamped = PopupPlacement.ClampToWorkArea(new Rect(targetCardX, targetCardY, cardW, cardH), boundsDip, 0.0);

            Left = clamped.X - ShadowMarginDip;
            Top = clamped.Y - ShadowMarginDip;

            if (!IsVisible) Show();
            UpdateLayout();
            Activate();

            dragStartLeft = Left;
            dragStartTop = Top;
            isPointerDown = true;
            BeginCustomDrag(cursorPhysical);
        }

        private void BeginCustomDrag(System.Drawing.Point startCursor)
        {
            int sid = ++dragSessionId;
            isDragging = true;
            hasCustomAnchor = false;
            pendingDockToTaskbar = false;
            dragCache = null;
            lastDragRenderedLeft = double.NaN;
            lastDragRenderedTop = double.NaN;
            lastGlassRenderTimestamp = 0;
            dragStartCursor = startCursor;
            dragStartLeft = Left;
            dragStartTop = Top;
            dragWokeTaskbar = false;
            lastWakeAttemptTimestamp = 0;

            GetDpiScale(out dragDpiX, out dragDpiY);

            // 仅在拖拽开始瞬间读取一次虚拟屏与任务栏几何（拖拽期间零 IPC）
            System.Drawing.Rectangle vs = SystemInformation.VirtualScreen;
            dragVirtualDip = new Rect(vs.Left / dragDpiX, vs.Top / dragDpiY, vs.Width / dragDpiX, vs.Height / dragDpiY);

            double cardW = Math.Max(40, (ActualWidth > 0 ? ActualWidth : 240.0) - ShadowMarginDip * 2.0);
            Screen primary = Screen.PrimaryScreen;
            dragPrimaryBoundsPhys = new Rect(primary.Bounds.Left, primary.Bounds.Top, primary.Bounds.Width, primary.Bounds.Height);
            TaskbarInfo tb = TaskbarHelper.GetTaskbarInfo();
            dragTrayHwnd = tb != null ? tb.TrayHwnd : IntPtr.Zero;
            dragTaskbarAutoHide = tb != null && tb.IsAutoHide;
            dragTaskbarEdge = tb != null ? tb.Edge : TaskbarHelper.ABE_BOTTOM;
            dragPoppedBarPhys = TaskbarHelper.ComputePoppedBarRect(tb, dragPrimaryBoundsPhys, dragDpiX);
            dragRebarPhys = tb != null ? tb.RebarRect : Rect.Empty;

            if (isCompactVisual && !dragPoppedBarPhys.IsEmpty &&
                (dragTaskbarEdge == TaskbarHelper.ABE_BOTTOM || dragTaskbarEdge == TaskbarHelper.ABE_TOP))
            {
                double guideW = Math.Max(220.0, cardW) * dragDpiX;
                double guideH = 40.0 * dragDpiY;
                int gapPx = (int)Math.Round(6.0 * dragDpiX);
                dragGuidePhys = TaskbarHelper.ComputeDockGuideRect(
                    dragPoppedBarPhys,
                    tb != null ? tb.TrayNotifyRect : Rect.Empty,
                    dragRebarPhys,
                    new Size(guideW, guideH),
                    gapPx);
                dragDockSupported = !dragGuidePhys.IsEmpty;
            }
            else
            {
                dragGuidePhys = Rect.Empty;
                dragDockSupported = false;
            }

            IntPtr myHwnd = new WindowInteropHelper(this).Handle;

            // 先在 UI 线程截取原始背景（赶在虚线停靠槽显示之前，避免虚线框被折射进玻璃）
            if (GlassEnabled)
            {
                var center = new System.Drawing.Point(
                    (int)Math.Round((Left + ActualWidth * 0.5) * dragDpiX),
                    (int)Math.Round((Top + ActualHeight * 0.5) * dragDpiY));
                Screen screen = Screen.FromPoint(center);
                IntPtr[] exclude = extraExcludeHwnd != IntPtr.Zero
                    ? new IntPtr[] { myHwnd, extraExcludeHwnd }
                    : new IntPtr[] { myHwnd };

                RawBackdropCapture raw = ScreenBackdropCache.CaptureRawRegion(screen.Bounds, exclude);
                if (raw != null)
                {
                    double dpiCap = dragDpiX;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            ScreenBackdropCache built = ScreenBackdropCache.FromRaw(raw, dpiCap, 4);
                            if (built != null && dragSessionId == sid)
                            {
                                dragCache = built;
                            }
                        }
                        catch (Exception ex)
                        {
                            Log.Warn("BatteryCardWindow.BuildDragCache", ex);
                        }
                    });
                }
            }

            // 显示汽水音乐同款虚线停靠提示槽（完全穿透、不抢焦点）
            if (dragDockSupported)
            {
                if (dockGuide == null) dockGuide = new DockGuideWindow();
                dockGuide.ShowAt(dragGuidePhys, dragDpiX, dragDpiY, TaskbarHelper.IsSystemTaskbarLight());
            }

            // 严格维持三层叠放顺序：胶囊 > 虚线停靠槽 > 任务栏
            IntPtr guideHwnd = (dockGuide != null && dockGuide.IsVisible) ? dockGuide.WindowHandle : IntPtr.Zero;
            TaskbarHelper.EnsureDragLayering(myHwnd, guideHwnd, dragTrayHwnd);

            HookDragRendering();
            OnDragRenderingFrame(null, EventArgs.Empty);
        }

        private void OnDragRenderingFrame(object sender, EventArgs e)
        {
            if (!isDragging)
            {
                UnhookDragRendering();
                return;
            }
            if ((System.Windows.Forms.Control.MouseButtons & MouseButtons.Left) != MouseButtons.Left)
            {
                EndCustomDrag();
                return;
            }

            System.Drawing.Point cur = System.Windows.Forms.Cursor.Position;
            double newLeft = dragStartLeft + (cur.X - dragStartCursor.X) / dragDpiX;
            double newTop = dragStartTop + (cur.Y - dragStartCursor.Y) / dragDpiY;

            double cardW = Math.Max(40, ActualWidth - ShadowMarginDip * 2.0);
            double cardH = Math.Max(32, ActualHeight - ShadowMarginDip * 2.0);

            // 无空气墙：仅限制在虚拟屏幕总边界内，允许直接拖到任务栏上方
            Point clamped = PopupPlacement.ClampToWorkArea(
                new Rect(newLeft + ShadowMarginDip, newTop + ShadowMarginDip, cardW, cardH),
                dragVirtualDip,
                0.0);
            double targetLeft = clamped.X - ShadowMarginDip;
            double targetTop = clamped.Y - ShadowMarginDip;

            if (Math.Abs(targetLeft - Left) >= 0.2 || Math.Abs(targetTop - Top) >= 0.2)
            {
                isAdjustingBounds = true;
                try
                {
                    Left = targetLeft;
                    Top = targetTop;
                }
                finally { isAdjustingBounds = false; }
            }

            // 接近自动隐藏任务栏时主动唤醒，远离后归还焦点让系统自然收回
            if (dragDockSupported && dragTaskbarAutoHide && dragTrayHwnd != IntPtr.Zero)
            {
                bool nearBar = dragTaskbarEdge == TaskbarHelper.ABE_BOTTOM
                    ? (cur.Y >= dragPoppedBarPhys.Top - 56.0)
                    : (cur.Y <= dragPoppedBarPhys.Bottom + 56.0);
                bool farFromBar = dragTaskbarEdge == TaskbarHelper.ABE_BOTTOM
                    ? (cur.Y < dragPoppedBarPhys.Top - 110.0)
                    : (cur.Y > dragPoppedBarPhys.Bottom + 110.0);

                if (nearBar)
                {
                    if (!TaskbarHelper.IsTaskbarVisibleFast(dragTrayHwnd, dragPrimaryBoundsPhys, dragTaskbarEdge))
                    {
                        long nowWake = Stopwatch.GetTimestamp();
                        if (lastWakeAttemptTimestamp == 0 ||
                            (nowWake - lastWakeAttemptTimestamp) * 1000.0 / Stopwatch.Frequency >= 350.0)
                        {
                            lastWakeAttemptTimestamp = nowWake;
                            TaskbarHelper.WakeAutoHideTaskbar(dragTrayHwnd);
                            dragWokeTaskbar = true;
                        }
                    }
                }
                else if (farFromBar && dragWokeTaskbar)
                {
                    dragWokeTaskbar = false;
                    try { Activate(); } catch { }
                }
            }

            // 纯数学判定停靠热区（零 IPC）
            bool inDockZone = dragDockSupported &&
                TaskbarHelper.IsInDockGuideZone(new Point(cur.X, cur.Y), dragGuidePhys, dragPoppedBarPhys, dragRebarPhys, dragTaskbarEdge);

            if (inDockZone != pendingDockToTaskbar)
            {
                pendingDockToTaskbar = inDockZone;
                if (dockGuide != null) dockGuide.SetActive(inDockZone);
                glassSurface.SetDockHighlight(inDockZone);

                outerHost.RenderTransformOrigin = new Point(0.5, 0.5);
                if (SystemParameters.ClientAreaAnimation)
                {
                    var anim = new DoubleAnimation(inDockZone ? 0.94 : 1.0, TimeSpan.FromMilliseconds(110));
                    cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                    cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
                }
                else
                {
                    cardScale.ScaleX = inDockZone ? 0.94 : 1.0;
                    cardScale.ScaleY = inDockZone ? 0.94 : 1.0;
                }
            }

            // 每帧核验三层叠放顺序（胶囊 > 虚线停靠槽 > 任务栏），顺序正常时零 SetWindowPos 开销
            IntPtr curHwnd = new WindowInteropHelper(this).Handle;
            IntPtr curGuideHwnd = (dockGuide != null && dockGuide.IsVisible) ? dockGuide.WindowHandle : IntPtr.Zero;
            TaskbarHelper.EnsureDragLayering(curHwnd, curGuideHwnd, dragTrayHwnd);

            // 内存实时折射渲染（仅位置变化或缓存刚就绪时执行；大卡片限频 60Hz，迷你胶囊每帧 < 0.8ms）
            ScreenBackdropCache cache = dragCache;
            if (GlassEnabled && cache != null)
            {
                bool posMoved = double.IsNaN(lastDragRenderedLeft) ||
                    Math.Abs(Left - lastDragRenderedLeft) >= 0.5 ||
                    Math.Abs(Top - lastDragRenderedTop) >= 0.5;

                if (posMoved)
                {
                    long nowTs = Stopwatch.GetTimestamp();
                    bool allowRender = isCompactVisual || lastGlassRenderTimestamp == 0 ||
                        ((nowTs - lastGlassRenderTimestamp) * 1000.0 / Stopwatch.Frequency >= 16.0);

                    if (allowRender)
                    {
                        lastGlassRenderTimestamp = nowTs;
                        lastDragRenderedLeft = Left;
                        lastDragRenderedTop = Top;

                        Rect cardPhys = new Rect(
                            (Left + ShadowMarginDip) * dragDpiX,
                            (Top + ShadowMarginDip) * dragDpiY,
                            (glassSurface.ActualWidth > 0 ? glassSurface.ActualWidth : cardW) * dragDpiX,
                            (glassSurface.ActualHeight > 0 ? glassSurface.ActualHeight : cardH) * dragDpiY);

                        GlassParams gp = GlassParams.DefaultDip();
                        if (isCompactVisual) gp.CornerRadius = CompactCornerRadius;

                        int outW, outH;
                        double lum;
                        GlassProcessor.RenderFromCache(cache, cardPhys, dragDpiX, gp, ref dragPixelBuffer, out outW, out outH, out lum);
                        bool nextLight = GlassProcessor.ResolveIsLight(lum, lastIsLight);
                        lastIsLight = nextLight;
                        glassSurface.UpdateLivePixels(dragPixelBuffer, outW, outH, nextLight, false);
                        glassSurface.AdvanceMixImmediate();
                    }
                }
            }
        }

        private void EndCustomDrag()
        {
            if (!isDragging) return;
            dragSessionId++;
            UnhookDragRendering();
            isDragging = false;
            isPointerDown = false;
            try { if (IsMouseCaptured) ReleaseMouseCapture(); } catch { }

            if (dockGuide != null) dockGuide.HideGuide();

            bool doDock = pendingDockToTaskbar;
            pendingDockToTaskbar = false;
            bool wokeBar = dragWokeTaskbar;
            dragWokeTaskbar = false;
            glassSurface.SetDockHighlight(false);
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            cardScale.ScaleX = 1.0;
            cardScale.ScaleY = 1.0;

            dragCache = null;

            if (doDock)
            {
                Hide();
                if (DockToTaskbarRequested != null) DockToTaskbarRequested();
                return;
            }

            if (wokeBar)
            {
                try { Activate(); } catch { }
            }

            // 松手未停靠时才回弹到 SafeWorkArea 内，确保不会遗留在任务栏后面
            SnapToEdgesAfterDrag();
            if (IsPinned) SavePinnedPosition();

            InvalidateCaptureCache();
            if (IsVisible && GlassEnabled) RequestGlassCapture(true);
        }

        private static bool IsInteractiveControl(DependencyObject node)
        {
            while (node != null)
            {
                if (node is System.Windows.Controls.Button || node is System.Windows.Controls.TextBox)
                    return true;
                node = VisualTreeHelper.GetParent(node);
            }
            return false;
        }

        private void BuildUI()
        {
            outerHost = new Grid
            {
                Margin = new Thickness(ShadowMarginDip),
                Width = CardWidthDip
            };

            cardScale = new ScaleTransform(1.0, 1.0);
            cardTranslate = new TranslateTransform(0.0, 0.0);
            var group = new TransformGroup();
            group.Children.Add(cardScale);
            group.Children.Add(cardTranslate);
            outerHost.RenderTransform = group;
            outerHost.RenderTransformOrigin = new Point(0.5, 1.0);

            glassSurface = new LiquidGlassSurface();
            glassSurface.ThemeMixChanged += ApplyThemeMix;
            glassSurface.MouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e)
            {
                glassSurface.SetCursorGlow(e.GetPosition(glassSurface), true);
            };
            glassSurface.MouseLeave += delegate
            {
                glassSurface.SetCursorGlow(new Point(0, 0), false);
            };

            var contentContainer = new Grid();
            BuildFullView();
            BuildCompactView();
            contentContainer.Children.Add(fullRoot);
            contentContainer.Children.Add(compactRoot);

            glassSurface.InnerContent = contentContainer;
            outerHost.Children.Add(glassSurface);
            Content = outerHost;

            UpdateActionButtonVisual();
        }

        private void BuildFullView()
        {
            fullRoot = new StackPanel { Margin = new Thickness(10, 14, 10, 12) };

            var header = new Grid { Margin = new Thickness(8, 0, 6, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleText = new TextBlock
            {
                Text = "电量光环",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Microsoft YaHei UI")
            };
            statusSubText = new TextBlock
            {
                Text = "正在读取…",
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0),
                FontFamily = new FontFamily("Microsoft YaHei UI")
            };
            titleStack.Children.Add(titleText);
            titleStack.Children.Add(statusSubText);
            header.Children.Add(titleStack);

            var buttonRow = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            refreshButton = new GlassButton("\uE72C", "刷新");
            refreshButton.Click += delegate
            {
                SetRefreshing();
                if (RefreshRequested != null) RefreshRequested();
            };

            actionButton = new GlassButton("\uE8BB", "关闭");
            actionButton.Click += delegate
            {
                if (isTransientPopup) HideCard();
                else if (ModeChangeRequested != null) ModeChangeRequested(DisplayMode.DesktopCapsule);
            };

            buttonRow.Children.Add(refreshButton);
            buttonRow.Children.Add(actionButton);
            Grid.SetColumn(buttonRow, 1);
            header.Children.Add(buttonRow);

            fullRoot.Children.Add(header);

            deviceListPanel = new StackPanel();
            fullRoot.Children.Add(deviceListPanel);

            footerText = new TextBlock
            {
                Text = "—",
                FontSize = 10,
                Margin = new Thickness(0, 8, 0, 0),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                FontFamily = new FontFamily("Microsoft YaHei UI")
            };
            fullRoot.Children.Add(footerText);
        }

        private void BuildCompactView()
        {
            compactRoot = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                Margin = new Thickness(12, 8, 10, 8),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };

            compactChipPanel = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            compactRoot.Children.Add(compactChipPanel);

            expandButton = new GlassButton("\uE740", "展开");
            expandButton.Margin = new Thickness(8, 0, 0, 0);
            expandButton.Click += delegate
            {
                if (ModeChangeRequested != null) ModeChangeRequested(DisplayMode.DesktopCard);
            };
            compactRoot.Children.Add(expandButton);
        }

        public void ApplyLayoutMode(bool compact, bool recapture)
        {
            isCompactVisual = compact;
            fullRoot.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            compactRoot.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;

            if (compact)
            {
                outerHost.Width = double.NaN;
                outerHost.MinWidth = 190;
                outerHost.MaxWidth = 380;
                glassSurface.SetCornerRadius(CompactCornerRadius);
                RebuildCompactChips(lastDevices);
            }
            else
            {
                outerHost.MinWidth = 0;
                outerHost.MaxWidth = double.PositiveInfinity;
                outerHost.Width = CardWidthDip;
                glassSurface.SetCornerRadius(LiquidGlassSurface.DefaultCornerRadius);
            }

            InvalidateCaptureCache();
            if (IsVisible)
            {
                UpdateLayout();
                if (SystemParameters.ClientAreaAnimation && outerHost != null && !isDragging)
                {
                    double dpiX, dpiY;
                    GetDpiScale(out dpiX, out dpiY);
                    var center = new System.Drawing.Point(
                        (int)Math.Round((Left + ActualWidth * 0.5) * dpiX),
                        (int)Math.Round((Top + ActualHeight * 0.5) * dpiY));
                    Screen screen = Screen.FromPoint(center);
                    Rect waDip = GetSafeWorkAreaDip(screen, dpiX, dpiY);

                    double rightSpace = waDip.Right - (Left + ActualWidth - ShadowMarginDip);
                    double leftSpace = (Left + ShadowMarginDip) - waDip.Left;
                    double bottomSpace = waDip.Bottom - (Top + ActualHeight - ShadowMarginDip);
                    double topSpace = (Top + ShadowMarginDip) - waDip.Top;

                    outerHost.RenderTransformOrigin = new Point(
                        rightSpace < leftSpace ? 1.0 : 0.0,
                        bottomSpace < topSpace ? 1.0 : 0.0);

                    var ease = new CubicEase();
                    ease.EasingMode = EasingMode.EaseOut;
                    var anim = new DoubleAnimation(0.95, 1.0, TimeSpan.FromMilliseconds(180));
                    anim.EasingFunction = ease;
                    cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                    cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
                }

                if (recapture && !isDragging)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (IsVisible && GlassEnabled && !isDragging) RequestGlassCapture(true);
                    }), DispatcherPriority.Render);
                }
            }
        }

        public void ApplyTheme(bool isLight)
        {
            ApplyThemeMix(isLight ? 1.0 : 0.0);
        }

        public void ApplyThemeMix(double mix)
        {
            double clamped = ThemeLerp.Clamp01(mix);
            if (lastAppliedThemeMix >= 0.0 && Math.Abs(clamped - lastAppliedThemeMix) < 0.035 &&
                clamped > 0.001 && clamped < 0.999)
            {
                return;
            }
            currentThemeMix = clamped;
            lastAppliedThemeMix = clamped;

            titleText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(255, 245, 245, 247), Color.FromArgb(255, 28, 28, 30), currentThemeMix);
            statusSubText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(148, 235, 235, 245), Color.FromArgb(148, 28, 28, 30), currentThemeMix);
            footerText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(124, 235, 235, 245), Color.FromArgb(132, 28, 28, 30), currentThemeMix);
            if (emptyText != null)
                emptyText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(128, 235, 235, 245), Color.FromArgb(140, 28, 28, 30), currentThemeMix);

            if (refreshButton != null) refreshButton.ApplyThemeMix(currentThemeMix);
            if (actionButton != null) actionButton.ApplyThemeMix(currentThemeMix);
            if (expandButton != null) expandButton.ApplyThemeMix(currentThemeMix);

            foreach (var kv in deviceRows)
            {
                kv.Value.ApplyThemeMix(currentThemeMix);
            }

            foreach (var chip in compactChips)
            {
                chip.Glyph.ThemeMix = currentThemeMix;
                chip.PctText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(255, 245, 245, 247), Color.FromArgb(255, 28, 28, 30), currentThemeMix);
            }
        }

        private void UpdateActionButtonVisual()
        {
            if (actionButton == null) return;
            if (isTransientPopup)
            {
                actionButton.Glyph = "\uE8BB";
                actionButton.ToolTip = "关闭";
            }
            else
            {
                actionButton.Glyph = "\uE73F";
                actionButton.ToolTip = "收起";
            }
        }

        public void SetRefreshing()
        {
            if (statusSubText != null) statusSubText.Text = "正在同步…";
            if (refreshButton != null)
            {
                refreshButton.IsEnabled = false;
                refreshButton.SetSpinning(true);
            }
        }

        public void UpdateDevices(List<DeviceInfo> devices, DateTime? updatedAt)
        {
            UpdateDevices(devices, updatedAt, true);
        }

        public void UpdateDevices(List<DeviceInfo> devices, DateTime? updatedAt, bool animateRings)
        {
            lastDevices = new List<DeviceInfo>();
            if (devices != null)
            {
                foreach (var d in devices)
                {
                    if (d != null && d.IsConnected) lastDevices.Add(d);
                }
            }
            lastUpdatedAt = updatedAt;

            if (refreshButton != null)
            {
                refreshButton.IsEnabled = true;
                refreshButton.SetSpinning(false);
            }

            UpdateFullList(lastDevices, updatedAt, animateRings);
            RebuildCompactChips(lastDevices);

            if (IsVisible) UpdateLayout();
        }

        private void UpdateFullList(List<DeviceInfo> visibleDevices, DateTime? updatedAt, bool animateRings)
        {
            var alive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (emptyText == null)
            {
                emptyText = new TextBlock
                {
                    Text = "无在线外设",
                    FontSize = 12,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Margin = new Thickness(0, 14, 0, 14),
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    Foreground = ThemeLerp.CreateBrush(Color.FromArgb(128, 235, 235, 245), Color.FromArgb(140, 28, 28, 30), currentThemeMix)
                };
                deviceListPanel.Children.Add(emptyText);
            }

            DateTime now = updatedAt.HasValue ? updatedAt.Value : DateTime.Now;
            int count = 0;

            foreach (var d in visibleDevices)
            {
                DeviceRowView row;
                if (!deviceRows.TryGetValue(d.Id, out row))
                {
                    row = new DeviceRowView(currentThemeMix > 0.5);
                    deviceRows[d.Id] = row;
                    deviceListPanel.Children.Add(row.Root);
                }

                row.Update(d, animateRings, IsVisible);
                alive.Add(d.Id);

                int current = deviceListPanel.Children.IndexOf(row.Root);
                if (current != count)
                {
                    if (current >= 0) deviceListPanel.Children.Remove(row.Root);
                    deviceListPanel.Children.Insert(count, row.Root);
                }
                count++;
            }

            var dead = new List<string>();
            foreach (var kv in deviceRows)
            {
                if (alive.Contains(kv.Key)) continue;
                deviceListPanel.Children.Remove(kv.Value.Root);
                dead.Add(kv.Key);
            }
            foreach (var key in dead) deviceRows.Remove(key);

            emptyText.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            statusSubText.Text = count == 0 ? "无设备" : string.Format("{0} 台在线", count);
            footerText.Text = now.ToString("HH:mm") + " 更新";
        }

        private void RebuildCompactChips(List<DeviceInfo> visibleDevices)
        {
            compactChipPanel.Children.Clear();
            compactChips.Clear();

            if (visibleDevices == null || visibleDevices.Count == 0)
            {
                compactChipPanel.Children.Add(new TextBlock
                {
                    Text = "无在线外设",
                    FontSize = 11.5,
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = ThemeLerp.CreateBrush(Color.FromArgb(175, 245, 245, 247), Color.FromArgb(165, 28, 28, 30), currentThemeMix),
                    Margin = new Thickness(4, 0, 4, 0)
                });
                return;
            }

            int limit = Math.Min(visibleDevices.Count, 4);
            for (int i = 0; i < limit; i++)
            {
                var d = visibleDevices[i];
                var chip = new StackPanel
                {
                    Orientation = System.Windows.Controls.Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(i == 0 ? 0 : 10, 0, 0, 0),
                    ToolTip = (d.Name ?? "") + " " + d.BatteryText + (d.IsCharging ? " 充电中" : "")
                };

                var ringBox = new Grid { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center };
                var ring = new BatteryRing(3.2) { Width = 32, Height = 32 };
                Color rc = BatteryPalette.GetMediaColor(d.BatteryLevel);
                ring.RingColor = rc;
                ring.SetPercent(d.BatteryLevel.HasValue ? d.BatteryLevel.Value : 0, false);

                var glyph = new DeviceGlyph
                {
                    Width = 13,
                    Height = 13,
                    Kind = d.DeviceType,
                    ThemeMix = currentThemeMix,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                ringBox.Children.Add(ring);
                ringBox.Children.Add(glyph);

                var pctText = new TextBlock
                {
                    Text = d.BatteryText,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = new FontFamily("Segoe UI"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 0, 0),
                    Foreground = ThemeLerp.CreateBrush(Color.FromArgb(255, 245, 245, 247), Color.FromArgb(255, 28, 28, 30), currentThemeMix)
                };

                var bolt = new TextBlock
                {
                    Text = "\uE945",
                    FontFamily = ResolveIconFont(),
                    FontSize = 9,
                    Margin = new Thickness(2, 1, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = new SolidColorBrush(rc),
                    Visibility = d.IsCharging ? Visibility.Visible : Visibility.Collapsed
                };

                chip.Children.Add(ringBox);
                chip.Children.Add(pctText);
                chip.Children.Add(bolt);
                compactChipPanel.Children.Add(chip);

                compactChips.Add(new CompactChipRefs { Glyph = glyph, Ring = ring, PctText = pctText, Bolt = bolt, Device = d });
            }
        }

        public void ShowAtCursor(System.Drawing.Point cursorPhysical, List<DeviceInfo> cachedDevices, DateTime? cachedAt, bool compact, bool transientPopup, bool silentNoActivate)
        {
            isClosingAnim = false;
            lastDeactivatedTimestamp = 0;
            isTransientPopup = transientPopup;
            lastAnchorCursor = cursorPhysical;
            hasCustomAnchor = transientPopup;

            ApplyLayoutMode(compact, false);
            UpdateActionButtonVisual();
            if (cachedDevices != null)
            {
                UpdateDevices(cachedDevices, cachedAt, false);
            }

            if (!transientPopup && settings != null && settings.PinnedLeft.HasValue && settings.PinnedTop.HasValue)
            {
                PositionAtSavedPinned();
            }
            else
            {
                PositionAtCursor(cursorPhysical);
            }

            CaptureGlassSyncIfHidden();

            if (!IsVisible) Show();
            UpdateLayout();

            if (transientPopup) PositionAtCursor(cursorPhysical);

            if (!silentNoActivate)
            {
                PlayOpenAnimation();
                SetRefreshing();
                if (RefreshRequested != null) RefreshRequested();
                Activate();
            }

            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (isTransientPopup && hasCustomAnchor) PositionAtCursor(lastAnchorCursor);
                InvalidateCaptureCache();
                RequestGlassCapture(true);
            }), DispatcherPriority.Loaded);
        }

        private Rect GetSafeWorkAreaDip(Screen screen, double dpiX, double dpiY)
        {
            Rect safePhys = TaskbarHelper.GetSafeWorkArea(screen);
            return new Rect(safePhys.Left / dpiX, safePhys.Top / dpiY, safePhys.Width / dpiX, safePhys.Height / dpiY);
        }

        private void PositionAtCursor(System.Drawing.Point cursorPhysical)
        {
            Screen screen = Screen.FromPoint(cursorPhysical);
            Rect safeWa = TaskbarHelper.GetSafeWorkArea(screen);
            Rect bounds = new Rect(screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Width, screen.Bounds.Height);
            lastTaskbarEdge = PopupPlacement.DetectTaskbarEdge(safeWa, bounds);

            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);

            double wDip = ActualWidth > 0 ? ActualWidth : (isCompactVisual ? 240.0 : CardWidthDip + ShadowMarginDip * 2.0);
            double hDip = ActualHeight > 0 ? ActualHeight : (isCompactVisual ? 84.0 : 280.0);

            Size winPhys = new Size(wDip * dpiX, hDip * dpiY);
            double gapPhys = Math.Max(0, 12.0 - ShadowMarginDip) * dpiY;
            Rect targetPhys = PopupPlacement.Compute(safeWa, bounds, new Point(cursorPhysical.X, cursorPhysical.Y), winPhys, gapPhys);

            Left = targetPhys.Left / dpiX;
            Top = targetPhys.Top / dpiY;
        }

        private void SnapToEdgesAfterDrag()
        {
            try
            {
                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);
                var center = new System.Drawing.Point(
                    (int)Math.Round((Left + ActualWidth * 0.5) * dpiX),
                    (int)Math.Round((Top + ActualHeight * 0.5) * dpiY));
                Screen screen = Screen.FromPoint(center);
                Rect waDip = GetSafeWorkAreaDip(screen, dpiX, dpiY);

                var cardRect = new Rect(
                    Left + ShadowMarginDip,
                    Top + ShadowMarginDip,
                    Math.Max(60, ActualWidth - ShadowMarginDip * 2.0),
                    Math.Max(40, ActualHeight - ShadowMarginDip * 2.0));

                Point snapped = PopupPlacement.SnapToWorkAreaEdges(cardRect, waDip, 18.0, 12.0);
                isAdjustingBounds = true;
                try
                {
                    Left = snapped.X - ShadowMarginDip;
                    Top = snapped.Y - ShadowMarginDip;
                }
                finally { isAdjustingBounds = false; }
            }
            catch { }
        }

        private void PositionAtSavedPinned()
        {
            double left = settings.PinnedLeft.Value;
            double top = settings.PinnedTop.Value;

            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);

            double w = ActualWidth > 0 ? ActualWidth : (isCompactVisual ? 240.0 : CardWidthDip + ShadowMarginDip * 2.0);
            double h = ActualHeight > 0 ? ActualHeight : (isCompactVisual ? 84.0 : 260.0);

            var center = new System.Drawing.Point(
                (int)Math.Round((left + w * 0.5) * dpiX),
                (int)Math.Round((top + h * 0.5) * dpiY));
            Screen screen = Screen.FromPoint(center);
            Rect waDip = GetSafeWorkAreaDip(screen, dpiX, dpiY);

            var cardRect = new Rect(
                left + ShadowMarginDip,
                top + ShadowMarginDip,
                Math.Max(40, w - ShadowMarginDip * 2.0),
                Math.Max(32, h - ShadowMarginDip * 2.0));

            Point clamped = PopupPlacement.ClampToWorkArea(cardRect, waDip, 12.0);
            Left = clamped.X - ShadowMarginDip;
            Top = clamped.Y - ShadowMarginDip;
        }

        private void SavePinnedPosition()
        {
            if (settings == null) return;
            settings.PinnedLeft = Left;
            settings.PinnedTop = Top;
            settings.Save();
        }

        private void GetDpiScale(out double dpiX, out double dpiY)
        {
            dpiX = 1.0;
            dpiY = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                Matrix m = source.CompositionTarget.TransformToDevice;
                dpiX = m.M11 > 0 ? m.M11 : 1.0;
                dpiY = m.M22 > 0 ? m.M22 : 1.0;
            }
            else
            {
                using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                {
                    dpiX = g.DpiX / 96.0;
                    dpiY = g.DpiY / 96.0;
                }
            }
        }

        private void InvalidateCaptureCache()
        {
            lastCaptureSig = 0;
            lastCaptureW = 0;
            lastCaptureH = 0;
        }

        private void CaptureGlassSyncIfHidden()
        {
            if (!GlassEnabled)
            {
                glassSurface.ApplyFallback(SystemParameters.HighContrast, false);
                return;
            }
            if (IsVisible) return;

            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            double wDip = isCompactVisual ? 240.0 : CardWidthDip;
            double hDip = isCompactVisual ? 48.0 : (ActualHeight > 0 ? Math.Max(60.0, ActualHeight - ShadowMarginDip * 2.0) : 240.0);

            int pad = GlassParams.ComputePadPhysical(dpiX);
            int capX = (int)Math.Round((Left + ShadowMarginDip) * dpiX) - pad;
            int capY = (int)Math.Round((Top + ShadowMarginDip) * dpiY) - pad;
            int capW = (int)Math.Round(wDip * dpiX) + pad * 2;
            int capH = (int)Math.Round(hDip * dpiY) + pad * 2;

            IntPtr[] exclude = extraExcludeHwnd != IntPtr.Zero ? new IntPtr[] { extraExcludeHwnd } : null;
            ScreenBackdropCache cache = ScreenBackdropCache.CaptureRegion(
                new System.Drawing.Rectangle(capX, capY, capW, capH),
                exclude, dpiX);
            if (cache == null)
            {
                glassSurface.ApplyFallback(false, false);
                return;
            }

            GlassParams gp = GlassParams.DefaultDip();
            if (isCompactVisual) gp.CornerRadius = CompactCornerRadius;
            Rect cardPhys = new Rect(capX + pad, capY + pad, Math.Max(4, capW - pad * 2), Math.Max(4, capH - pad * 2));
            int outW, outH;
            double lum;
            GlassProcessor.RenderFromCache(cache, cardPhys, dpiX, gp, ref dragPixelBuffer, out outW, out outH, out lum);
            bool light = GlassProcessor.ResolveIsLight(lum, null);
            lastIsLight = light;
            lastCaptureSig = GlassProcessor.ComputeQuickSignature(cache.FullPixels, cache.FullWidth, cache.FullHeight);
            lastCaptureW = cache.FullWidth;
            lastCaptureH = cache.FullHeight;
            glassSurface.UpdateLivePixels(dragPixelBuffer, outW, outH, light, true);
        }

        public void RequestGlassCapture(bool immediate)
        {
            if (!GlassEnabled)
            {
                glassSurface.ApplyFallback(SystemParameters.HighContrast, false);
                return;
            }
            if (!IsVisible || isDragging) return;
            if (Interlocked.Exchange(ref glassCapturingFlag, 1) == 1) return;

            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);

            double cardW = glassSurface.ActualWidth > 0 ? glassSurface.ActualWidth : CardWidthDip;
            double cardH = glassSurface.ActualHeight > 0 ? glassSurface.ActualHeight : Math.Max(48.0, ActualHeight - ShadowMarginDip * 2.0);
            int pad = GlassParams.ComputePadPhysical(dpiX);

            int capX = (int)Math.Round((Left + ShadowMarginDip) * dpiX) - pad;
            int capY = (int)Math.Round((Top + ShadowMarginDip) * dpiY) - pad;
            int capW = (int)Math.Round(cardW * dpiX) + pad * 2;
            int capH = (int)Math.Round(cardH * dpiY) + pad * 2;

            IntPtr myHwnd = new WindowInteropHelper(this).Handle;
            IntPtr[] exclude = extraExcludeHwnd != IntPtr.Zero
                ? new IntPtr[] { myHwnd, extraExcludeHwnd }
                : new IntPtr[] { myHwnd };

            // UI 线程执行截屏与签名校验
            RawBackdropCapture raw = ScreenBackdropCache.CaptureRawRegion(
                new System.Drawing.Rectangle(capX, capY, capW, capH),
                exclude);

            if (raw == null)
            {
                Interlocked.Exchange(ref glassCapturingFlag, 0);
                return;
            }

            ulong newSig = GlassProcessor.ComputeQuickSignature(raw.Pixels, raw.Width, raw.Height);
            if (!immediate && lastCaptureSig != 0 && newSig == lastCaptureSig &&
                raw.Width == lastCaptureW && raw.Height == lastCaptureH)
            {
                Interlocked.Exchange(ref glassCapturingFlag, 0);
                return;
            }

            bool compact = isCompactVisual;
            bool? prevLight = lastIsLight;
            int fw = raw.Width;
            int fh = raw.Height;

            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                int[] pixels = null;
                int outW = 0, outH = 0;
                double lum = 0;

                try
                {
                    ScreenBackdropCache cache = ScreenBackdropCache.FromRaw(raw, dpiX, 2);
                    if (cache != null)
                    {
                        GlassParams gp = GlassParams.DefaultDip();
                        if (compact) gp.CornerRadius = CompactCornerRadius;
                        Rect cardPhys = new Rect(capX + pad, capY + pad, Math.Max(4, capW - pad * 2), Math.Max(4, capH - pad * 2));
                        GlassProcessor.RenderFromCache(cache, cardPhys, dpiX, gp, ref pixels, out outW, out outH, out lum);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warn("BatteryCardWindow.GlassCapture", ex);
                }
                finally
                {
                    Interlocked.Exchange(ref glassCapturingFlag, 0);
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (!IsVisible || !GlassEnabled || isDragging) return;
                        if (pixels != null)
                        {
                            bool nextLight = GlassProcessor.ResolveIsLight(lum, prevLight);
                            lastIsLight = nextLight;
                            lastCaptureSig = newSig;
                            lastCaptureW = fw;
                            lastCaptureH = fh;
                            glassSurface.UpdateLivePixels(pixels, outW, outH, nextLight, false);
                        }
                        else
                        {
                            glassSurface.ApplyFallback(false, glassSurface.IsLightTheme);
                        }
                    }), DispatcherPriority.Render);
                }
                catch { }
            });
        }

        private void PlayOpenAnimation()
        {
            if (outerHost == null) return;

            outerHost.BeginAnimation(OpacityProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            cardTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            cardTranslate.BeginAnimation(TranslateTransform.XProperty, null);

            if (!SystemParameters.ClientAreaAnimation)
            {
                cardScale.ScaleX = 1.0;
                cardScale.ScaleY = 1.0;
                cardTranslate.X = 0.0;
                cardTranslate.Y = 0.0;
                outerHost.Opacity = 0.0;
                outerHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140)));
                return;
            }

            double originX = 0.5, originY = 1.0, startX = 0.0, startY = 12.0;
            if (lastTaskbarEdge == "top") { originY = 0.0; startY = -12.0; }
            else if (lastTaskbarEdge == "left") { originX = 0.0; originY = 0.5; startX = -12.0; startY = 0.0; }
            else if (lastTaskbarEdge == "right") { originX = 1.0; originY = 0.5; startX = 12.0; startY = 0.0; }

            outerHost.RenderTransformOrigin = new Point(originX, originY);

            var backEase = new BackEase();
            backEase.EasingMode = EasingMode.EaseOut;
            backEase.Amplitude = 0.32;

            var scaleAnim = new DoubleAnimation(0.92, 1.0, TimeSpan.FromMilliseconds(360));
            scaleAnim.EasingFunction = backEase;
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);

            var slideEase = new CubicEase();
            slideEase.EasingMode = EasingMode.EaseOut;
            if (Math.Abs(startY) > 0.1)
            {
                var tyAnim = new DoubleAnimation(startY, 0.0, TimeSpan.FromMilliseconds(280));
                tyAnim.EasingFunction = slideEase;
                cardTranslate.BeginAnimation(TranslateTransform.YProperty, tyAnim);
            }
            if (Math.Abs(startX) > 0.1)
            {
                var txAnim = new DoubleAnimation(startX, 0.0, TimeSpan.FromMilliseconds(280));
                txAnim.EasingFunction = slideEase;
                cardTranslate.BeginAnimation(TranslateTransform.XProperty, txAnim);
            }

            outerHost.Opacity = 0.0;
            outerHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(160)));
        }

        public void HideCard()
        {
            if (!IsVisible || isClosingAnim) return;
            if (isDragging) EndCustomDrag();

            if (outerHost == null || !SystemParameters.ClientAreaAnimation)
            {
                Hide();
                return;
            }

            isClosingAnim = true;
            var fade = new DoubleAnimation(outerHost.Opacity, 0.0, TimeSpan.FromMilliseconds(140));
            fade.Completed += delegate
            {
                isClosingAnim = false;
                Hide();
                outerHost.BeginAnimation(OpacityProperty, null);
                outerHost.Opacity = 1.0;
                cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                cardScale.ScaleX = 1.0;
                cardScale.ScaleY = 1.0;
            };

            var shrink = new DoubleAnimation(1.0, 0.96, TimeSpan.FromMilliseconds(140));
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
            outerHost.BeginAnimation(OpacityProperty, fade);
        }

        private static FontFamily ResolveIconFont()
        {
            try
            {
                foreach (var ff in Fonts.SystemFontFamilies)
                {
                    if (string.Equals(ff.Source, "Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase))
                        return ff;
                }
            }
            catch { }
            return new FontFamily("Segoe MDL2 Assets");
        }
    }
}
