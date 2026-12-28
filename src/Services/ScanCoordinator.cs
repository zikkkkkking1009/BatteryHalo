using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;

namespace MyFinderBattery
{
    public class ScanCoordinator : IDisposable
    {
        public const int BackgroundIntervalMs = 300000;   // 后台 5 分钟
        public const int CardOpenIntervalMs = 60000;      // 卡片打开时 1 分钟

        private readonly Dispatcher dispatcher;
        private readonly StableMerger merger = new StableMerger();
        private readonly DispatcherTimer scanTimer;
        private readonly DispatcherTimer debounceTimer;
        private DispatcherTimer fullscreenWatchTimer;

        private readonly object stateLock = new object();
        private bool scanning;
        private bool pending;
        private bool pendingForce;
        private bool pausedForFullscreen;
        private bool disposed;

        public event Action ScanStarted;
        public event Action<ScanSnapshot> Completed;

        public ScanSnapshot LastSnapshot { get; private set; }

        public ScanCoordinator(Dispatcher dispatcher)
        {
            this.dispatcher = dispatcher;

            debounceTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
            debounceTimer.Interval = TimeSpan.FromMilliseconds(1500);
            debounceTimer.Tick += delegate
            {
                debounceTimer.Stop();
                RequestScan(false);
            };

            scanTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
            scanTimer.Interval = TimeSpan.FromMilliseconds(BackgroundIntervalMs);
            scanTimer.Tick += delegate
            {
                if (FullscreenDetector.IsFullscreenAppActive())
                {
                    EnterFullscreenPause();
                    return;
                }
                RequestScan(false);
            };
        }

        public void Start()
        {
            scanTimer.Start();
            RequestScan(true);
        }

        public void SetCardOpen(bool isOpen)
        {
            scanTimer.Interval = TimeSpan.FromMilliseconds(isOpen ? CardOpenIntervalMs : BackgroundIntervalMs);
        }

        public void ScheduleDebounced(int delayMs)
        {
            if (disposed || dispatcher == null) return;
            try
            {
                dispatcher.BeginInvoke(new Action(delegate
                {
                    if (disposed || debounceTimer == null) return;
                    debounceTimer.Stop();
                    debounceTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(100, delayMs));
                    debounceTimer.Start();
                }));
            }
            catch (Exception ex)
            {
                Log.Warn("ScanCoordinator.ScheduleDebounced", ex);
            }
        }

        public void RequestScan(bool force)
        {
            if (disposed) return;

            if (!force && FullscreenDetector.IsFullscreenAppActive())
            {
                EnterFullscreenPause();
                return;
            }

            lock (stateLock)
            {
                if (scanning)
                {
                    // 修复：扫描中来的新请求不再丢弃，完成后补跑一次
                    pending = true;
                    pendingForce = pendingForce || force;
                    return;
                }
                scanning = true;
            }

            NotifyScanStarted();

            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                ScanSnapshot snapshot = null;
                try
                {
                    List<DeviceInfo> fresh = BatteryScanner.ScanAll();
                    List<DeviceInfo> stable = merger.Merge(fresh);
                    snapshot = new ScanSnapshot(stable, DateTime.Now);
                }
                catch (Exception ex)
                {
                    Log.Warn("ScanCoordinator.Worker", ex);
                }
                finally
                {
                    bool runAgain = false;
                    bool againForce = false;
                    lock (stateLock)
                    {
                        scanning = false;
                        if (pending && !disposed)
                        {
                            runAgain = true;
                            againForce = pendingForce;
                            pending = false;
                            pendingForce = false;
                        }
                    }

                    if (snapshot != null && !disposed)
                    {
                        try
                        {
                            dispatcher.BeginInvoke(new Action(delegate
                            {
                                if (disposed) return;
                                LastSnapshot = snapshot;
                                var handler = Completed;
                                if (handler != null) handler(snapshot);
                            }));
                        }
                        catch (Exception ex)
                        {
                            Log.Warn("ScanCoordinator.Dispatch", ex);
                        }
                    }

                    if (runAgain && !disposed)
                    {
                        try
                        {
                            dispatcher.BeginInvoke(new Action(delegate
                            {
                                RequestScan(againForce);
                            }));
                        }
                        catch (Exception ex)
                        {
                            Log.Warn("ScanCoordinator.Replay", ex);
                        }
                    }
                }
            });
        }

        private void NotifyScanStarted()
        {
            var handler = ScanStarted;
            if (handler == null) return;
            if (dispatcher.CheckAccess())
            {
                handler();
            }
            else
            {
                try { dispatcher.BeginInvoke(new Action(handler)); }
                catch (Exception ex) { Log.Warn("ScanCoordinator.NotifyScanStarted", ex); }
            }
        }

        private void EnterFullscreenPause()
        {
            if (pausedForFullscreen || disposed) return;
            pausedForFullscreen = true;

            if (fullscreenWatchTimer == null)
            {
                fullscreenWatchTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
                fullscreenWatchTimer.Interval = TimeSpan.FromSeconds(5);
                fullscreenWatchTimer.Tick += delegate
                {
                    if (FullscreenDetector.IsFullscreenAppActive()) return;
                    fullscreenWatchTimer.Stop();
                    pausedForFullscreen = false;
                    RequestScan(false);
                };
            }

            fullscreenWatchTimer.Start();
        }

        public void Dispose()
        {
            disposed = true;
            try { if (debounceTimer != null) debounceTimer.Stop(); } catch { }
            try { if (scanTimer != null) scanTimer.Stop(); } catch { }
            try { if (fullscreenWatchTimer != null) fullscreenWatchTimer.Stop(); } catch { }
        }
    }
}
