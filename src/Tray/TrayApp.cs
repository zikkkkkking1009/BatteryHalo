using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MyFinderBattery
{
    // 单一胶囊仓统一调度：任何时刻最多只存在 1 个常驻胶囊实体（状态栏 或 桌面）
    public class TrayApp : IDisposable
    {
        private const string AppName = "电量光环";
        private const int ReleaseDelayMs = 180000;

        private readonly Dispatcher dispatcher;
        private readonly AppSettings settings;
        private readonly ScanCoordinator scanner;
        private readonly LowBatteryNotifier notifier;
        private readonly TrayIconRenderer iconRenderer = new TrayIconRenderer();

        private NotifyIcon notifyIcon;
        private ContextMenuStrip trayMenu;
        private BatteryCardWindow cardWindow;
        private TaskbarWidgetWindow taskbarWidget;
        private CancellationTokenSource releaseCts;
        private DeviceNotifyWindow deviceNotify;

        private ToolStripMenuItem capsuleItem;
        private ToolStripMenuItem autoRunItem;

        private List<DeviceInfo> lastDevices;
        private DateTime? lastUpdateTime;

        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        public TrayApp(bool showOnStart = false)
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            settings = AppSettings.Load();
            notifier = new LowBatteryNotifier(settings);

            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; }
            catch (Exception ex) { Log.Warn("TrayApp.SetPriority", ex); }

            InitializeTray();
            InitializeTaskbarWidget();

            try
            {
                deviceNotify = new DeviceNotifyWindow();
                deviceNotify.DeviceChanged += OnDeviceChanged;
                deviceNotify.ShowRequested += delegate { ToggleTransientCard(Cursor.Position); };
            }
            catch (Exception ex) { Log.Warn("TrayApp.DeviceNotify", ex); }

            try { SystemEvents.PowerModeChanged += OnPowerModeChanged; }
            catch (Exception ex) { Log.Warn("TrayApp.PowerModeChanged", ex); }

            scanner = new ScanCoordinator(dispatcher);
            scanner.ScanStarted += delegate
            {
                if (cardWindow != null && cardWindow.IsVisible) cardWindow.SetRefreshing();
            };
            scanner.Completed += OnScanCompleted;
            scanner.Start();

            if (showOnStart)
            {
                var showTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
                showTimer.Interval = TimeSpan.FromMilliseconds(900);
                showTimer.Tick += delegate
                {
                    showTimer.Stop();
                    ToggleTransientCard(Cursor.Position);
                };
                showTimer.Start();
            }
            else if (settings.Mode == DisplayMode.DesktopCapsule || settings.Mode == DisplayMode.DesktopCard)
            {
                var restoreTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
                restoreTimer.Interval = TimeSpan.FromMilliseconds(1000);
                restoreTimer.Tick += delegate
                {
                    restoreTimer.Stop();
                    ApplyDisplayMode(settings.Mode, null, true);
                };
                restoreTimer.Start();
            }
        }

        private void InitializeTaskbarWidget()
        {
            taskbarWidget = new TaskbarWidgetWindow(settings);
            taskbarWidget.WidgetClicked += delegate(Point pos)
            {
                dispatcher.Invoke(new Action(delegate { ToggleTransientCard(pos); }));
            };
            taskbarWidget.DragOutRequested += delegate(Point pos)
            {
                dispatcher.Invoke(new Action(delegate
                {
                    settings.Mode = DisplayMode.DesktopCapsule;
                    settings.LastCapsuleMode = DisplayMode.DesktopCapsule;
                    settings.Save();
                    SyncMenuChecks();
                    taskbarWidget.SetEnabled(false);
                    GetCard().BeginDragFromExternal(pos, lastDevices, lastUpdateTime);
                }));
            };
            taskbarWidget.WidgetRightClicked += delegate
            {
                dispatcher.Invoke(new Action(delegate
                {
                    if (trayMenu != null) trayMenu.Show(Cursor.Position);
                }));
            };
            taskbarWidget.SetEnabled(settings.Mode == DisplayMode.TaskbarDock);
        }

        private BatteryCardWindow GetCard()
        {
            if (cardWindow == null)
            {
                cardWindow = new BatteryCardWindow(settings);
                if (taskbarWidget != null)
                    cardWindow.SetExtraExcludeHwnd(taskbarWidget.WindowHandle);

                cardWindow.RefreshRequested += delegate { scanner.RequestScan(true); };
                cardWindow.DockToTaskbarRequested += delegate
                {
                    ApplyDisplayMode(DisplayMode.TaskbarDock, null, false);
                };
                cardWindow.ModeChangeRequested += delegate(DisplayMode mode)
                {
                    ApplyDisplayMode(mode, Cursor.Position, false);
                };
                cardWindow.IsVisibleChanged += delegate
                {
                    if (cardWindow == null) return;
                    scanner.SetCardOpen(cardWindow.IsVisible);
                    if (cardWindow.IsVisible)
                    {
                        if (taskbarWidget != null)
                            cardWindow.SetExtraExcludeHwnd(taskbarWidget.WindowHandle);
                        CancelReleaseCheck();
                    }
                    else
                    {
                        ScheduleReleaseCheck();
                    }
                };
            }
            return cardWindow;
        }

        private void ApplyDisplayMode(DisplayMode mode, Point? anchorCursor, bool silent)
        {
            settings.Mode = mode;
            if (mode == DisplayMode.TaskbarDock || mode == DisplayMode.DesktopCapsule)
            {
                settings.LastCapsuleMode = mode;
            }
            settings.Save();
            SyncMenuChecks();

            Point pos = anchorCursor.HasValue ? anchorCursor.Value : Cursor.Position;

            if (mode == DisplayMode.TaskbarDock)
            {
                if (cardWindow != null && cardWindow.IsVisible) cardWindow.HideCard();
                if (taskbarWidget != null)
                {
                    if (lastDevices != null) taskbarWidget.UpdateDevices(lastDevices);
                    taskbarWidget.SetEnabled(true);
                }
            }
            else if (mode == DisplayMode.DesktopCapsule)
            {
                if (taskbarWidget != null) taskbarWidget.SetEnabled(false);
                GetCard().ShowAtCursor(pos, lastDevices, lastUpdateTime, true, false, silent);
            }
            else if (mode == DisplayMode.DesktopCard)
            {
                if (taskbarWidget != null) taskbarWidget.SetEnabled(false);
                GetCard().ShowAtCursor(pos, lastDevices, lastUpdateTime, false, false, silent);
            }
            else
            {
                if (taskbarWidget != null) taskbarWidget.SetEnabled(false);
                if (cardWindow != null && cardWindow.IsVisible) cardWindow.HideCard();
                TrimWorkingSet();
            }
        }

        private void ToggleCapsule()
        {
            if (settings.Mode == DisplayMode.TrayPopup)
            {
                DisplayMode target = settings.LastCapsuleMode == DisplayMode.DesktopCapsule
                    ? DisplayMode.DesktopCapsule
                    : DisplayMode.TaskbarDock;
                ApplyDisplayMode(target, Cursor.Position, false);
            }
            else
            {
                settings.LastCapsuleMode = settings.Mode == DisplayMode.TaskbarDock
                    ? DisplayMode.TaskbarDock
                    : DisplayMode.DesktopCapsule;
                ApplyDisplayMode(DisplayMode.TrayPopup, null, false);
            }
        }

        private void ToggleTransientCard(Point cursorPos)
        {
            if (settings.Mode == DisplayMode.DesktopCapsule || settings.Mode == DisplayMode.DesktopCard)
            {
                var card = GetCard();
                if (!card.IsVisible)
                {
                    card.ShowAtCursor(cursorPos, lastDevices, lastUpdateTime, settings.Mode == DisplayMode.DesktopCapsule, false, false);
                }
                else
                {
                    card.Activate();
                }
                return;
            }

            if (cardWindow != null && cardWindow.IsVisible)
            {
                cardWindow.HideCard();
                return;
            }
            if (cardWindow != null && cardWindow.WasJustDeactivated(300))
            {
                return;
            }

            GetCard().ShowAtCursor(cursorPos, lastDevices, lastUpdateTime, false, true, false);
        }

        private void OnScanCompleted(ScanSnapshot snapshot)
        {
            if (snapshot == null) return;
            lastDevices = snapshot.Devices;
            lastUpdateTime = snapshot.At;

            if (taskbarWidget != null)
            {
                taskbarWidget.UpdateDevices(lastDevices);
            }

            bool cardVisible = cardWindow != null && cardWindow.IsVisible;
            if (cardVisible)
            {
                cardWindow.UpdateDevices(lastDevices, lastUpdateTime, true);
            }

            UpdateTrayStatus(lastDevices);
            notifier.CheckAndNotify(notifyIcon, lastDevices, cardVisible);

            if (!cardVisible && settings.Mode == DisplayMode.TrayPopup)
            {
                TrimWorkingSet();
            }
        }

        private void OnDeviceChanged(object sender, EventArgs e)
        {
            BatteryScanner.RequestFullDeviceProbe();
            scanner.ScheduleDebounced(1200);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                BatteryScanner.RequestFullDeviceProbe();
                scanner.ScheduleDebounced(2000);
            }
        }

        private void ScheduleReleaseCheck()
        {
            CancelReleaseCheck();
            releaseCts = new CancellationTokenSource();
            var token = releaseCts.Token;

            Task.Delay(ReleaseDelayMs, token).ContinueWith(delegate(Task t)
            {
                if (t.IsCanceled || t.IsFaulted) return;
                try { dispatcher.BeginInvoke(new Action(ReleaseCardIfIdle)); }
                catch { }
            });
        }

        private void CancelReleaseCheck()
        {
            if (releaseCts != null)
            {
                try { releaseCts.Cancel(); } catch { }
                try { releaseCts.Dispose(); } catch { }
                releaseCts = null;
            }
        }

        private void ReleaseCardIfIdle()
        {
            try
            {
                if (cardWindow == null || cardWindow.IsPinned || cardWindow.IsVisible) return;

                var oldCard = cardWindow;
                cardWindow = null;
                oldCard.Close();

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                if (settings.Mode == DisplayMode.TrayPopup) TrimWorkingSet();
            }
            catch (Exception ex) { Log.Warn("TrayApp.ReleaseCardIfIdle", ex); }
        }

        private static void TrimWorkingSet()
        {
            try { EmptyWorkingSet(Process.GetCurrentProcess().Handle); }
            catch { }
        }

        private void InitializeTray()
        {
            notifyIcon = new NotifyIcon();
            notifyIcon.Text = AppName;
            notifyIcon.Icon = iconRenderer.GetIcon(null);
            notifyIcon.Visible = true;

            notifyIcon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    Point pos = Cursor.Position;
                    dispatcher.Invoke(new Action(delegate { ToggleTransientCard(pos); }));
                }
            };

            trayMenu = new ContextMenuStrip();
            trayMenu.Renderer = new ModernMenuRenderer();
            trayMenu.ShowImageMargin = true;

            capsuleItem = new ToolStripMenuItem("电量胶囊", null, delegate
            {
                dispatcher.Invoke(new Action(ToggleCapsule));
            });

            var refreshItem = new ToolStripMenuItem("刷新", null, delegate
            {
                scanner.RequestScan(true);
            });

            autoRunItem = new ToolStripMenuItem("开机自启动", null, delegate
            {
                autoRunItem.Checked = AutoRunService.Toggle();
            });
            autoRunItem.Checked = AutoRunService.IsEnabled();

            var exitItem = new ToolStripMenuItem("退出", null, delegate
            {
                notifyIcon.Visible = false;
                System.Windows.Application.Current.Shutdown();
            });

            SyncMenuChecks();

            trayMenu.Items.Add(capsuleItem);
            trayMenu.Items.Add(refreshItem);
            trayMenu.Items.Add(autoRunItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(exitItem);

            notifyIcon.ContextMenuStrip = trayMenu;
        }

        private void SyncMenuChecks()
        {
            if (capsuleItem != null) capsuleItem.Checked = settings.HasResidentCapsule;
        }

        private void UpdateTrayStatus(List<DeviceInfo> devices)
        {
            var visible = new List<DeviceInfo>();
            int lowestBat = 100;
            int connectedCount = 0;

            if (devices != null)
            {
                foreach (var d in devices)
                {
                    if (d == null || !d.IsConnected) continue;
                    visible.Add(d);
                    if (d.BatteryLevel.HasValue)
                    {
                        connectedCount++;
                        if (d.BatteryLevel.Value < lowestBat) lowestBat = d.BatteryLevel.Value;
                    }
                }
            }

            SetNotifyText(TrayTooltipFormatter.Format(visible, null));
            notifyIcon.Icon = connectedCount > 0 ? iconRenderer.GetIcon(lowestBat) : iconRenderer.GetIcon(null);
        }

        private void SetNotifyText(string text)
        {
            if (notifyIcon == null) return;
            if (string.IsNullOrEmpty(text)) text = AppName;
            if (text.Length > 63) text = text.Substring(0, 63);
            notifyIcon.Text = text;
        }

        public void Dispose()
        {
            try
            {
                if (deviceNotify != null) deviceNotify.DeviceChanged -= OnDeviceChanged;
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            }
            catch { }

            if (deviceNotify != null)
            {
                deviceNotify.DestroyHandle();
                deviceNotify = null;
            }

            if (scanner != null) scanner.Dispose();
            CancelReleaseCheck();

            try
            {
                if (taskbarWidget != null)
                {
                    taskbarWidget.Close();
                    taskbarWidget = null;
                }
            }
            catch { }

            try
            {
                if (cardWindow != null)
                {
                    cardWindow.Close();
                    cardWindow = null;
                }
            }
            catch { }

            if (notifyIcon != null)
            {
                notifyIcon.Visible = false;
                notifyIcon.Dispose();
                notifyIcon = null;
            }

            iconRenderer.Dispose();
        }
    }
}
