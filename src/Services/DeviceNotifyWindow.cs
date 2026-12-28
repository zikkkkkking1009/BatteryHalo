using System;
using System.Windows.Forms;

namespace MyFinderBattery
{
    // 监听 WM_DEVICECHANGE（USB / 蓝牙设备插拔）与单实例唤醒（已移除易冲突的全局热键）
    public class DeviceNotifyWindow : NativeWindow
    {
        public event EventHandler DeviceChanged;
        public event EventHandler ShowRequested;

        private const int WM_DEVICECHANGE = 0x0219;
        private const uint WM_APP = 0x8000;
        private const uint WM_SHOW_CARD = WM_APP + 101;

        public DeviceNotifyWindow()
        {
            var cp = new CreateParams();
            cp.Caption = "MyFinderDeviceNotify";
            CreateHandle(cp);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DEVICECHANGE)
            {
                int evt = m.WParam.ToInt32();
                if (evt == 0x8000 || evt == 0x8004 || evt == 0x0007)
                {
                    if (DeviceChanged != null) DeviceChanged(this, EventArgs.Empty);
                }
            }
            else if ((uint)m.Msg == WM_SHOW_CARD)
            {
                if (ShowRequested != null) ShowRequested(this, EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
