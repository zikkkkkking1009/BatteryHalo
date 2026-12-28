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
        // ---- HID 枚举 ----
        private static List<HidIface> EnumerateHidInterfaces()
        {
            var list = new List<HidIface>();
            Guid g = GUID_DEVINTERFACE_HID;
            IntPtr set = SetupDiGetClassDevsByGuid(ref g, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (set == INVALID_HANDLE_VALUE || set == IntPtr.Zero) return list;

            var did = new SP_DEVICE_INTERFACE_DATA();
            did.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));

            uint index = 0;
            while (SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, index, ref did))
            {
                index++;

                IntPtr buffer = Marshal.AllocHGlobal(1024);
                string path = null;
                try
                {
                    Marshal.WriteInt32(buffer, 0, IntPtr.Size == 8 ? 8 : 6);
                    int required;
                    bool ok = SetupDiGetDeviceInterfaceDetailW(set, ref did, buffer, 1024, out required, IntPtr.Zero);
                    path = ok ? Marshal.PtrToStringUni(new IntPtr(buffer.ToInt64() + 4)) : null;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
                if (string.IsNullOrEmpty(path)) continue;

                IntPtr h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h == IntPtr.Zero || h.ToInt64() == -1) continue;

                var attr = new HIDD_ATTRIBUTES();
                attr.Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
                HidD_GetAttributes(h, ref attr);

                var product = new StringBuilder(256);
                HidD_GetProductString(h, product, 256);

                var caps = new HIDP_CAPS();
                IntPtr pp;
                bool hasCaps = false;
                if (HidD_GetPreparsedData(h, out pp))
                {
                    // HIDP_STATUS_SUCCESS = 0x00110000
                    hasCaps = HidP_GetCaps(pp, ref caps) == 0x00110000;
                    HidD_FreePreparsedData(pp);
                }
                CloseHandle(h);

                if (!hasCaps) continue;

                var item = new HidIface();
                item.Path = path;
                item.Vid = attr.VendorID;
                item.Pid = attr.ProductID;
                item.Product = product.ToString().Trim();
                item.UsagePage = caps.UsagePage;
                item.Usage = caps.Usage;
                item.InLen = caps.InputReportByteLength;
                item.OutLen = caps.OutputReportByteLength;
                item.FeatLen = caps.FeatureReportByteLength;
                item.FeatureValueCapCount = caps.NumberFeatureValueCaps;
                item.GroupKey = GetHidGroupKey(path);
                list.Add(item);
            }

            SetupDiDestroyDeviceInfoList(set);
            return list;
        }

        private static string GetHidGroupKey(string path)
        {
            string[] parts = path.Split('#');
            if (parts.Length < 3) return path;
            string inst = parts[2];
            int cut = inst.LastIndexOf('&');
            return cut > 0 ? inst.Substring(0, cut) : inst;
        }

        // ---- HID 请求 ----
        private static byte[] Query(HidIface iface, byte[] request, int timeoutMs)
        {
            return Query(iface, request, timeoutMs, false);
        }

        private static byte[] QueryRetry(HidIface iface, byte[] request, int timeoutMs)
        {
            byte[] first = Query(iface, request, timeoutMs);
            if (first != null) return first;

            // 设备偶发忙/超时，重试一次
            Thread.Sleep(60);
            return Query(iface, request, timeoutMs);
        }

        private static byte[] QueryMatchedRetry(HidIface iface, byte[] request, int timeoutMs, Func<byte[], int, bool> matcher)
        {
            byte[] first = QueryMatched(iface, request, timeoutMs, matcher);
            if (first != null) return first;

            Thread.Sleep(60);
            return QueryMatched(iface, request, timeoutMs, matcher);
        }

        private static byte[] Query(HidIface iface, byte[] request, int timeoutMs, bool exactHeader)
        {
            return QueryMatched(iface, request, timeoutMs, delegate(byte[] buf, int read)
            {
                if (read < 4 || request.Length < 3) return false;
                bool match = buf[1] == request[1] && buf[2] == request[2];
                if (exactHeader) match = match && request.Length >= 4 && buf[3] == request[3];
                return match;
            });
        }

        private static void ZeroOverlappedWithEvent(IntPtr ovPtr, int ovSize, int evOffset, IntPtr hEvent)
        {
            for (int i = 0; i < ovSize; i++)
            {
                Marshal.WriteByte(ovPtr, i, 0);
            }
            Marshal.WriteIntPtr(ovPtr, evOffset, hEvent);
            ResetEvent(hEvent);
        }

        private static byte[] QueryMatched(HidIface iface, byte[] request, int timeoutMs, Func<byte[], int, bool> matcher)
        {
            IntPtr h = CreateFileW(iface.Path, 0x80000000u | 0x40000000u, 3, IntPtr.Zero, 3, 0x40000000u, IntPtr.Zero);
            if (h == IntPtr.Zero || h.ToInt64() == -1) return null;

            IntPtr ovPtr = IntPtr.Zero;
            IntPtr outBuf = IntPtr.Zero;
            IntPtr inBuf = IntPtr.Zero;
            IntPtr hEvent = IntPtr.Zero;

            try
            {
                int outLen = iface.OutLen > 0 ? iface.OutLen : Math.Max(64, request.Length);
                int inLen = iface.InLen > 0 ? iface.InLen : 64;
                int ovSize = Marshal.SizeOf(typeof(OVERLAPPED));
                int evOffset = (int)Marshal.OffsetOf(typeof(OVERLAPPED), "hEvent");

                byte[] packet = new byte[outLen];
                Array.Copy(request, packet, Math.Min(request.Length, outLen));

                ovPtr = Marshal.AllocHGlobal(ovSize);
                outBuf = Marshal.AllocHGlobal(outLen);
                inBuf = Marshal.AllocHGlobal(inLen);
                hEvent = CreateEventW(IntPtr.Zero, true, false, null);
                if (hEvent == IntPtr.Zero) return null;

                // Write phase: 100% unmanaged heap buffers; wait for cancelled IRP completion before freeing
                Marshal.Copy(packet, 0, outBuf, outLen);
                ZeroOverlappedWithEvent(ovPtr, ovSize, evOffset, hEvent);
                int written = 0;
                bool ok = WriteFileOverlappedPtr(h, outBuf, outLen, IntPtr.Zero, ovPtr);
                int err = ok ? 0 : Marshal.GetLastWin32Error();
                if (!ok && err == 997)
                {
                    uint wr = WaitForSingleObject(hEvent, (uint)Math.Min(400, timeoutMs));
                    if (wr != 0)
                    {
                        CancelIoEx(h, ovPtr);
                        GetOverlappedResultPtr(h, ovPtr, out written, true);
                        return null;
                    }
                    ok = GetOverlappedResultPtr(h, ovPtr, out written, true);
                }
                else if (ok)
                {
                    ok = GetOverlappedResultPtr(h, ovPtr, out written, true);
                }
                if (!ok) return null;

                // Read phase: reuse unmanaged buffer + single managed parse buffer
                byte[] managedBuf = new byte[inLen];
                var sw = Stopwatch.StartNew();

                for (int reads = 0; reads < 12; reads++)
                {
                    int remain = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (remain <= 0) break;

                    ZeroOverlappedWithEvent(ovPtr, ovSize, evOffset, hEvent);
                    int read = 0;
                    ok = ReadFileOverlappedPtr(h, inBuf, inLen, IntPtr.Zero, ovPtr);
                    err = ok ? 0 : Marshal.GetLastWin32Error();
                    if (!ok && err == 997)
                    {
                        uint wr = WaitForSingleObject(hEvent, (uint)remain);
                        if (wr != 0)
                        {
                            CancelIoEx(h, ovPtr);
                            GetOverlappedResultPtr(h, ovPtr, out read, true);
                            return null;
                        }
                        ok = GetOverlappedResultPtr(h, ovPtr, out read, true);
                    }
                    else if (ok)
                    {
                        ok = GetOverlappedResultPtr(h, ovPtr, out read, true);
                    }

                    if (ok && read > 0)
                    {
                        int copyLen = Math.Min(read, inLen);
                        Marshal.Copy(inBuf, managedBuf, 0, copyLen);
                        if (matcher != null && matcher(managedBuf, copyLen))
                        {
                            byte[] result = new byte[copyLen];
                            Array.Copy(managedBuf, result, copyLen);
                            return result;
                        }
                    }
                    else if (!ok)
                    {
                        return null;
                    }
                }
            }
            catch { return null; }
            finally
            {
                if (hEvent != IntPtr.Zero) CloseHandle(hEvent);
                if (inBuf != IntPtr.Zero) Marshal.FreeHGlobal(inBuf);
                if (outBuf != IntPtr.Zero) Marshal.FreeHGlobal(outBuf);
                if (ovPtr != IntPtr.Zero) Marshal.FreeHGlobal(ovPtr);
                CloseHandle(h);
            }

            return null;
        }

        internal static byte[] NormalizeHidInputPayload(byte[] raw, int readLen, bool expectUnnumberedReport)
        {
            if (raw == null || readLen <= 0) return null;
            int count = Math.Min(readLen, raw.Length);
            if (expectUnnumberedReport && raw[0] == 0x00 && count > 1)
            {
                byte[] trimmed = new byte[count - 1];
                Array.Copy(raw, 1, trimmed, 0, count - 1);
                return trimmed;
            }
            byte[] copy = new byte[count];
            Array.Copy(raw, 0, copy, 0, count);
            return copy;
        }

        private static byte[] ReadInputReport(HidIface iface, int timeoutMs, Func<byte[], int, bool> matcher)
        {
            IntPtr h = CreateFileW(iface.Path, 0x80000000u, 3, IntPtr.Zero, 3, 0x40000000u, IntPtr.Zero);
            if (h == IntPtr.Zero || h.ToInt64() == -1) return null;

            IntPtr ovPtr = IntPtr.Zero;
            IntPtr inBuf = IntPtr.Zero;
            IntPtr hEvent = IntPtr.Zero;

            try
            {
                int inLen = iface.InLen > 0 ? iface.InLen : 64;
                int ovSize = Marshal.SizeOf(typeof(OVERLAPPED));
                int evOffset = (int)Marshal.OffsetOf(typeof(OVERLAPPED), "hEvent");

                ovPtr = Marshal.AllocHGlobal(ovSize);
                inBuf = Marshal.AllocHGlobal(inLen);
                hEvent = CreateEventW(IntPtr.Zero, true, false, null);
                if (hEvent == IntPtr.Zero) return null;

                byte[] managedBuf = new byte[inLen];
                var sw = Stopwatch.StartNew();

                for (int reads = 0; reads < 6; reads++)
                {
                    int remain = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (remain <= 0) break;

                    ZeroOverlappedWithEvent(ovPtr, ovSize, evOffset, hEvent);
                    int read = 0;
                    bool ok = ReadFileOverlappedPtr(h, inBuf, inLen, IntPtr.Zero, ovPtr);
                    int err = ok ? 0 : Marshal.GetLastWin32Error();
                    if (!ok && err == 997)
                    {
                        uint wr = WaitForSingleObject(hEvent, (uint)remain);
                        if (wr != 0)
                        {
                            CancelIoEx(h, ovPtr);
                            GetOverlappedResultPtr(h, ovPtr, out read, true);
                            return null;
                        }
                        ok = GetOverlappedResultPtr(h, ovPtr, out read, true);
                    }
                    else if (ok)
                    {
                        ok = GetOverlappedResultPtr(h, ovPtr, out read, true);
                    }

                    if (ok && read > 0)
                    {
                        int copyLen = Math.Min(read, inLen);
                        Marshal.Copy(inBuf, managedBuf, 0, copyLen);
                        if (matcher == null || matcher(managedBuf, copyLen))
                        {
                            byte[] result = new byte[copyLen];
                            Array.Copy(managedBuf, result, copyLen);
                            return result;
                        }
                    }
                    else if (!ok)
                    {
                        return null;
                    }
                }
            }
            catch { return null; }
            finally
            {
                if (hEvent != IntPtr.Zero) CloseHandle(hEvent);
                if (inBuf != IntPtr.Zero) Marshal.FreeHGlobal(inBuf);
                if (ovPtr != IntPtr.Zero) Marshal.FreeHGlobal(ovPtr);
                CloseHandle(h);
            }

            return null;
        }
    }
}