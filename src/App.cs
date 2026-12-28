using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;

namespace MyFinderBattery
{
    public class App : Application
    {
        private static Mutex singleInstanceMutex;
        private static volatile bool stopGcChurn;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("shcore.dll")]
        private static extern int SetProcessDpiAwareness(int value);

        private const uint WM_APP = 0x8000;
        private const uint WM_SHOW_CARD = WM_APP + 101;

        private static void EnablePerMonitorDpiAwareness()
        {
            try
            {
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch { }

            try
            {
                SetProcessDpiAwareness(2);
            }
            catch { }
        }

        private static IntPtr FindNotifyWindow()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                var text = new StringBuilder(256);
                GetWindowText(hWnd, text, text.Capacity);
                if (string.Equals(text.ToString(), "MyFinderDeviceNotify", StringComparison.Ordinal))
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        [STAThread]
        public static void Main(string[] args)
        {
            EnablePerMonitorDpiAwareness();

            string dumpPath = null;
            string diagPath = null;
            int stressScanCount = 0;
            bool showOnStart = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--show", StringComparison.OrdinalIgnoreCase))
                {
                    showOnStart = true;
                }
                else if (string.Equals(a, "--dump", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    dumpPath = args[++i];
                }
                else if (string.Equals(a, "--diag", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    diagPath = args[++i];
                }
                else if (string.Equals(a, "--stress-scan", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    int n;
                    if (int.TryParse(args[++i], out n) && n > 0) stressScanCount = n;
                }
            }

            if (!string.IsNullOrEmpty(dumpPath))
            {
                RunDump(dumpPath);
                return;
            }

            if (!string.IsNullOrEmpty(diagPath))
            {
                string report = BatteryScanner.BuildDiagnosticReport();
                string dir = Path.GetDirectoryName(diagPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(diagPath, report, new UTF8Encoding(false));
                return;
            }

            if (stressScanCount > 0)
            {
                RunStressScan(stressScanCount);
                return;
            }

            bool isNewInstance = false;
            singleInstanceMutex = new Mutex(true, "MyFinderDeviceBattery_SingleInstance_Mutex", out isNewInstance);

            if (!isNewInstance)
            {
                IntPtr hwnd = FindNotifyWindow();
                if (hwnd != IntPtr.Zero)
                {
                    PostMessage(hwnd, WM_SHOW_CARD, IntPtr.Zero, IntPtr.Zero);
                }
                return;
            }

            var app = new App();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                var ex = e.ExceptionObject as Exception;
                if (ex != null) Log.Warn("AppDomain.UnhandledException", ex);
                else Log.Warn("AppDomain.UnhandledException", new Exception(Convert.ToString(e.ExceptionObject)));
            };
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                Log.Warn("App.DispatcherUnhandledException", e.Exception);
                e.Handled = true;
            };

            using (var tray = new TrayApp(showOnStart))
            {
                app.Run();
            }

            GC.KeepAlive(singleInstanceMutex);
        }

        private static void RunStressScan(int count)
        {
            stopGcChurn = false;
            int gcRuns = 0;
            var gcThread = new Thread(delegate()
            {
                while (!stopGcChurn)
                {
                    byte[] churn = new byte[65536];
                    churn[0] = (byte)(gcRuns & 0xFF);
                    GC.Collect(2, GCCollectionMode.Forced, true);
                    Interlocked.Increment(ref gcRuns);
                    Thread.Sleep(15);
                }
            });
            gcThread.IsBackground = true;
            gcThread.Start();

            int lastDevices = 0;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    var list = BatteryScanner.ScanAll();
                    lastDevices = list != null ? list.Count : 0;
                }
            }
            finally
            {
                stopGcChurn = true;
                gcThread.Join(2000);
            }

            string msg = string.Format("STRESS_OK iterations={0} devices={1} gcRuns={2}", count, lastDevices, gcRuns);
            Console.WriteLine(msg);
            Log.Info("RunStressScan", msg);
        }

        private static void RunDump(string path)
        {
            var devices = BatteryScanner.ScanAll();
            var sb = new StringBuilder();
            foreach (var d in devices)
            {
                sb.AppendLine(string.Format("{0}|{1}|{2}|{3}|{4}",
                    d.Name ?? "",
                    d.DeviceType ?? "",
                    d.Transport ?? "",
                    d.BatteryLevel.HasValue ? d.BatteryLevel.Value.ToString() : "",
                    d.IsCharging));
            }
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
