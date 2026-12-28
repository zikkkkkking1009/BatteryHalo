using System;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MyFinderBattery
{
    public static class AutoRunService
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "BatteryHalo";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(RunValueName) != null;
                }
            }
            catch (Exception ex)
            {
                Log.Warn("AutoRunService.IsEnabled", ex);
                return false;
            }
        }

        public static bool Toggle()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return false;
                    if (IsEnabled())
                    {
                        key.DeleteValue(RunValueName, false);
                        return false;
                    }
                    else
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(RunValueName, "\"" + exePath + "\"");
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("AutoRunService.Toggle", ex);
                MessageBox.Show("设置开机自启动失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return IsEnabled();
            }
        }
    }
}
