using System;

namespace MyFinderBattery
{
    // ------------------------------------------------------------------
    // 设备模型
    // ------------------------------------------------------------------
    public class DeviceInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int? BatteryLevel { get; set; }
        public bool IsCharging { get; set; }
        public string Transport { get; set; }   // 蓝牙 / 2.4GHz
        public string DeviceType { get; set; }  // headphone / keyboard / mouse / gamepad
        public string CategoryName { get; set; }
        public DateTime UpdateTime { get; set; }
        public bool IsStale { get; set; }

        public bool IsConnected { get { return true; } }

        public string BatteryText
        {
            get { return BatteryLevel.HasValue ? BatteryLevel.Value + "%" : "—"; }
        }

        public int Priority
        {
            get
            {
                switch (DeviceType)
                {
                    case "headphone": return 0;
                    case "keyboard": return 1;
                    case "mouse": return 2;
                    case "gamepad": return 3;
                    default: return 4;
                }
            }
        }

        public DeviceInfo Clone()
        {
            var copy = new DeviceInfo();
            copy.Id = this.Id;
            copy.Name = this.Name;
            copy.BatteryLevel = this.BatteryLevel;
            copy.IsCharging = this.IsCharging;
            copy.Transport = this.Transport;
            copy.DeviceType = this.DeviceType;
            copy.CategoryName = this.CategoryName;
            copy.UpdateTime = this.UpdateTime;
            copy.IsStale = this.IsStale;
            return copy;
        }
    }
}
