using System;
using System.IO;
using System.Text;

namespace MyFinderBattery
{
    public static class Log
    {
        private const long MaxBytes = 256 * 1024;
        private static readonly object Sync = new object();

        public static string LogPath
        {
            get
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(local, "BatteryHalo", "halo.log");
            }
        }

        public static void Info(string where, string message)
        {
            Write("INFO", where, message);
        }

        public static void Warn(string where, string message)
        {
            Write("WARN", where, message);
        }

        public static void Warn(string where, Exception ex)
        {
            if (ex == null) return;
            Write("WARN", where, ex.GetType().Name + ": " + ex.Message);
        }

        private static void Write(string level, string where, string message)
        {
            lock (Sync)
            {
                try
                {
                    string path = LogPath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    if (File.Exists(path))
                    {
                        var fi = new FileInfo(path);
                        if (fi.Length > MaxBytes)
                        {
                            string oldPath = path + ".old";
                            if (File.Exists(oldPath)) File.Delete(oldPath);
                            File.Move(path, oldPath);
                        }
                    }

                    string line = string.Format("{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}: {3}{4}",
                        DateTime.Now, level, where ?? "?", message ?? "", Environment.NewLine);
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
                catch { }
            }
        }
    }
}
