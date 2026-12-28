using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace MyFinderBattery
{
    public enum DisplayMode
    {
        TrayPopup,
        TaskbarDock,
        DesktopCapsule,
        DesktopCard
    }

    public class AppSettings
    {
        public DisplayMode Mode { get; set; }
        public DisplayMode LastCapsuleMode { get; set; }
        public double? PinnedLeft { get; set; }
        public double? PinnedTop { get; set; }
        public int LowBatteryThreshold { get; set; }

        public bool HasResidentCapsule
        {
            get { return Mode != DisplayMode.TrayPopup; }
        }

        public AppSettings()
        {
            Mode = DisplayMode.TaskbarDock;
            LastCapsuleMode = DisplayMode.TaskbarDock;
            PinnedLeft = null;
            PinnedTop = null;
            LowBatteryThreshold = 20;
        }

        public static DisplayMode ParseDisplayMode(string val)
        {
            string v = (val ?? "").Trim().ToLowerInvariant();
            if (v == "desktopcapsule" || v == "capsule") return DisplayMode.DesktopCapsule;
            if (v == "desktopcard" || v == "card") return DisplayMode.DesktopCard;
            if (v == "traypopup" || v == "tray" || v == "popup") return DisplayMode.TrayPopup;
            return DisplayMode.TaskbarDock;
        }

        public static string SettingsPath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "BatteryHalo", "settings.ini");
            }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                string path = SettingsPath;
                if (!File.Exists(path)) return s;

                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    if (string.IsNullOrEmpty(raw)) continue;
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (string.Equals(key, "DisplayMode", StringComparison.OrdinalIgnoreCase))
                    {
                        s.Mode = ParseDisplayMode(val);
                    }
                    else if (string.Equals(key, "LastCapsuleMode", StringComparison.OrdinalIgnoreCase))
                    {
                        DisplayMode m = ParseDisplayMode(val);
                        if (m != DisplayMode.TrayPopup) s.LastCapsuleMode = m;
                    }
                    else if (string.Equals(key, "PinnedLeft", StringComparison.OrdinalIgnoreCase))
                    {
                        double d;
                        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                            s.PinnedLeft = d;
                    }
                    else if (string.Equals(key, "PinnedTop", StringComparison.OrdinalIgnoreCase))
                    {
                        double d;
                        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                            s.PinnedTop = d;
                    }
                    else if (string.Equals(key, "LowBatteryThreshold", StringComparison.OrdinalIgnoreCase))
                    {
                        int n;
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= 90)
                            s.LowBatteryThreshold = n;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("AppSettings.Load", ex);
            }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = SettingsPath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var sb = new StringBuilder();
                sb.AppendLine("# BatteryHalo settings");
                sb.AppendLine("DisplayMode=" + Mode.ToString().ToLowerInvariant());
                sb.AppendLine("LastCapsuleMode=" + LastCapsuleMode.ToString().ToLowerInvariant());
                if (PinnedLeft.HasValue)
                    sb.AppendLine("PinnedLeft=" + PinnedLeft.Value.ToString("0.##", CultureInfo.InvariantCulture));
                if (PinnedTop.HasValue)
                    sb.AppendLine("PinnedTop=" + PinnedTop.Value.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("LowBatteryThreshold=" + LowBatteryThreshold.ToString(CultureInfo.InvariantCulture));

                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Warn("AppSettings.Save", ex);
            }
        }
    }
}
