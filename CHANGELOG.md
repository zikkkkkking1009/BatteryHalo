# Changelog

## v1.0.0 (2026-12-28)
Initial public release of **BatteryHalo（电量光环）** — a minimalist, zero-dependency Liquid Glass wireless peripheral battery monitor for Windows 10 (2004+) / Windows 11.

### Highlights
- **Single Unified Capsule**: One capsule at a time, dragged freely across the desktop or docked beside the system tray with zero duplicates.
- **240Hz Silky Dragging**: VSync-locked `CompositionTarget.Rendering` loop + 4× downsampled backdrop cache (`~0.55 ms/frame`), auto-waking the Windows 11 auto-hide taskbar with a dashed drop zone and live 3-layer Z-order (`Card > DockGuide > Shell_TrayWnd`).
- **Liquid Glass Optics**: Pure C# Snell-refraction glass pipeline that works even with Windows transparency effects disabled, with smooth light/dark adaptive transitions and clean fallback on older Windows 10 builds.
- **Minimalist UI**: 4-item tray menu (`电量胶囊` / `刷新` / `开机自启动` / `退出`), 2-button card header (`刷新` / `收起或关闭`), `~3 MB` idle RAM in tray-only mode.
- **Universal Device Support**:
  - Bluetooth / BLE via Windows PnP hardware classes (`Keyboard` / `Mouse` / `AudioEndpoint` / `MEDIA` / `XboxComposite` / `HIDClass`) + multi-battery GATT `0x180F` / `0x2A19`
  - Standard USB-IF HID Battery Strength (`0x06/0x20`) & Battery System (`0x85/0x65..0x66`)
  - Native Windows XInput wireless gamepads (`xinput1_4.dll`)
  - Logitech HID++ 2.0 (Unifying / Bolt / Lightspeed & direct)
  - ASUS ROG (headsets, mice, keyboards + Omni unknown-PID auto-probe)
  - Compx / AULA 2.4GHz wireless keyboards (`0x3554`)
- **Stability & Diagnostics**: Unmanaged `OVERLAPPED` HID I/O with proper IRP draining, 4K high-DPI safe work area scaling, global exception logging, `SelfTest.exe` (62 checks), and privacy-safe `--diag <path>` export.
