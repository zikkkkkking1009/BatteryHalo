using System;
using System.Collections.Generic;

namespace MyFinderBattery
{
    public class ScanSnapshot
    {
        public List<DeviceInfo> Devices { get; private set; }
        public DateTime At { get; private set; }

        public ScanSnapshot(List<DeviceInfo> devices, DateTime at)
        {
            var list = new List<DeviceInfo>();
            if (devices != null)
            {
                foreach (var d in devices)
                {
                    if (d != null) list.Add(d.Clone());
                }
            }
            Devices = list;
            At = at;
        }
    }
}
