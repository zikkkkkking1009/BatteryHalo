using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // 设备树 & 属性
        // ==================================================================
        private static List<PnpDevice> EnumeratePnp()
        {
            var list = new List<PnpDevice>();
            IntPtr set = SetupDiGetClassDevsAll(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (set == INVALID_HANDLE_VALUE) return list;

            var did = new SP_DEVINFO_DATA();
            did.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));

            uint index = 0;
            while (SetupDiEnumDeviceInfo(set, index, ref did))
            {
                index++;

                var sb = new StringBuilder(512);
                int required;
                if (!SetupDiGetDeviceInstanceIdW(set, ref did, sb, sb.Capacity, out required)) continue;

                var dev = new PnpDevice();
                dev.InstanceId = sb.ToString();
                dev.DevInst = unchecked((uint)did.DevInst);
                dev.Name = GetStringProp(dev.DevInst, PKEY_FriendlyName);
                dev.DeviceDesc = GetStringProp(dev.DevInst, PKEY_DeviceDesc);
                dev.Class = GetStringProp(dev.DevInst, PKEY_Class);
                if (string.IsNullOrEmpty(dev.Name)) dev.Name = dev.DeviceDesc;

                byte? bat = GetByteProp(dev.DevInst, PKEY_BatteryLevel);
                if (bat.HasValue) dev.Battery = (int)bat.Value;

                uint status;
                uint problem;
                if (CM_Get_DevNode_Status(out status, out problem, dev.DevInst, 0) == 0)
                    dev.Started = (status & 0x8) != 0;

                uint parent;
                if (CM_Get_Parent(out parent, dev.DevInst, 0) == 0)
                    dev.ParentId = GetDeviceId(parent);

                list.Add(dev);
            }

            SetupDiDestroyDeviceInfoList(set);
            return list;
        }

        private static string GetDeviceId(uint devInst)
        {
            var sb = new StringBuilder(512);
            if (CM_Get_Device_IDW(devInst, sb, (uint)sb.Capacity, 0) == 0) return sb.ToString();
            return null;
        }

        private static string GetStringProp(uint node, DEVPROPKEY key)
        {
            uint type;
            uint size = 0;
            CM_Get_DevNode_PropertyW(node, ref key, out type, null, ref size, 0);
            if (size == 0) return null;

            byte[] buf = new byte[size];
            if (CM_Get_DevNode_PropertyW(node, ref key, out type, buf, ref size, 0) != 0) return null;
            if (size <= 2) return null;
            return Encoding.Unicode.GetString(buf, 0, (int)size - 2).TrimEnd('\0');
        }

        private static byte? GetByteProp(uint node, DEVPROPKEY key)
        {
            uint type;
            uint size = 0;
            CM_Get_DevNode_PropertyW(node, ref key, out type, null, ref size, 0);
            if (size == 0) return null;

            byte[] buf = new byte[size];
            if (CM_Get_DevNode_PropertyW(node, ref key, out type, buf, ref size, 0) != 0) return null;
            if (size < 1) return null;
            return buf[0];
        }

        // 已配对蓝牙设备名（注册表兜底）
        private static string ReadRegDeviceName(RegistryKey devKey)
        {
            if (devKey == null) return "";
            object val = devKey.GetValue("Name") ?? devKey.GetValue("LEName") ?? devKey.GetValue("FriendlyName");
            if (val is byte[])
            {
                byte[] b = (byte[])val;
                return Encoding.UTF8.GetString(b).TrimEnd('\0').Trim();
            }
            if (val is string)
            {
                return ((string)val).Trim();
            }
            return "";
        }

        private static Dictionary<string, string> GetPairedDevices()
        {
            var paired = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices"))
                {
                    if (key == null) return paired;
                    foreach (string sub in key.GetSubKeyNames())
                    {
                        using (var devKey = key.OpenSubKey(sub))
                        {
                            string name = ReadRegDeviceName(devKey);
                            if (!string.IsNullOrEmpty(name)) paired[sub.ToLowerInvariant()] = name;
                        }
                    }
                }
            }
            catch { }
            return paired;
        }

        private static string GetPairedDeviceNameByVid(ushort vid)
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices"))
                {
                    if (key == null) return null;
                    foreach (string sub in key.GetSubKeyNames())
                    {
                        using (var devKey = key.OpenSubKey(sub))
                        {
                            if (devKey == null) continue;
                            object vidObj = devKey.GetValue("VID");
                            if (vidObj == null) continue;
                            int regVid;
                            if (vidObj is int) regVid = (int)vidObj;
                            else if (!int.TryParse(vidObj.ToString(), out regVid)) continue;

                            if (regVid == vid)
                            {
                                string name = ReadRegDeviceName(devKey);
                                if (!string.IsNullOrEmpty(name)) return name;
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }
    }
}
