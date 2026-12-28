using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // Windows 原生 XInput 无线手柄电量（Xbox One / Series X|S 及兼容手柄）
        // ==================================================================
        private const byte BATTERY_DEVTYPE_GAMEPAD = 0x00;
        private const byte BATTERY_TYPE_ALKALINE = 0x02;
        private const byte BATTERY_TYPE_NIMH = 0x03;

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_BATTERY_INFORMATION
        {
            public byte BatteryType;
            public byte BatteryLevel;
        }

        [DllImport("xinput1_4.dll")]
        private static extern uint XInputGetBatteryInformation(uint dwUserIndex, byte devType, out XINPUT_BATTERY_INFORMATION pBatteryInformation);

        internal static int? MapXInputBatteryLevel(byte batteryType, byte batteryLevel)
        {
            if (batteryType != BATTERY_TYPE_ALKALINE && batteryType != BATTERY_TYPE_NIMH)
            {
                return null;
            }
            switch (batteryLevel)
            {
                case 0: return 5;   // EMPTY
                case 1: return 25;  // LOW
                case 2: return 65;  // MEDIUM
                case 3: return 100; // FULL
                default: return null;
            }
        }

        private static void ScanXInput(List<DeviceInfo> output)
        {
            try
            {
                for (uint idx = 0; idx < 4; idx++)
                {
                    XINPUT_BATTERY_INFORMATION info;
                    if (XInputGetBatteryInformation(idx, BATTERY_DEVTYPE_GAMEPAD, out info) != 0) continue;

                    int? pct = MapXInputBatteryLevel(info.BatteryType, info.BatteryLevel);
                    if (!pct.HasValue) continue;

                    var d = new DeviceInfo();
                    d.Id = "xinput:" + idx;
                    d.Name = idx == 0 ? "Xbox 无线手柄" : ("Xbox 无线手柄 #" + (idx + 1));
                    d.BatteryLevel = pct.Value;
                    d.IsCharging = false;
                    d.Transport = "XInput";
                    d.DeviceType = "gamepad";
                    d.CategoryName = "游戏手柄";
                    d.UpdateTime = DateTime.Now;
                    output.Add(d);
                }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (Exception ex) { Log.Warn("ScanXInput", ex); }
        }
    }
}
