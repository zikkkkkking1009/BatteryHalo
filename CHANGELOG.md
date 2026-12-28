# Changelog

## v1.1.0 (2026-12-28)
Major peripheral compatibility expansion — verified byte-level HID protocols from **OpenRazer**, **Sapd/HeadsetControl**, and Linux **`hid-playstation.c`**, strictly VID/PID-gated with zero impact on unrelated devices or UI minimalism.

### Added Brands & Protocols
- **Razer (`VID 0x1532`)**: 85+ wireless mice & keyboards via synchronous 91-byte Feature Report (`0x07/0x80` battery, `0x07/0x84` charging, XOR CRC) — Viper V2/V3/V4 Pro, DeathAdder V2/V3/V4 Pro, Basilisk V3 Pro / 35K, Orochi V2, Cobra Pro, Naga, Pro Click, BlackWidow / DeathStalker V2 Pro, plus fallback probing for unlisted wireless Razer models.
- **Sony PlayStation (`VID 0x054C`)**: Passive input report reader for DualShock 4 (`0x05C4`, `0x09CC`, `0x0BA0`) and DualSense / DualSense Edge (`0x0CE6`, `0x0DF2`) over both USB and Bluetooth using unmanaged overlapped I/O.
- **SteelSeries (`VID 0x1038`)**: Arctis 1, 7, 7+, 7P, 7X, 9, Pro Wireless, Nova 3P/3X, Nova 5/5X, Nova 7 (discrete Gen 1 & percentage Gen 2), and Nova Pro Wireless.
- **Corsair (`VID 0x1B1C`)**: Void / Void Pro / Void Elite / HS70 wireless headsets (`0xC9/0x64` protocol with mic-up bit filtering).
- **HyperX (`VID 0x03F0` / `0x0951`)**: Cloud Alpha Wireless, Cloud II Wireless (HP), Cloud III S Wireless, and Cloud Flight Wireless.
- **ATK / MCHOSE**: ATK Neptune N9 V2 Ultra (`0x373B:0x12D6`), MCHOSE X9 (`0x3837:0x6045`), and MCHOSE V9 Pro (`0x291D:0x385D`) via `0x55/0x65` protocol.
- **Logitech Headsets Upgrade**: Added `UsagePage 0x000C` support for known wireless gaming headsets (e.g. G535) and HID++ 2.0 `0x1F20` ADC voltage fallback for G533 / G535 / G733 / G933 / G935 / G Pro X series.
- **Expanded Brand Classification**: Broad global + domestic peripheral naming keywords (no name-whitelist drops).

> Note: Newly added brand protocols are verified against upstream open-source specs and covered by `SelfTest` unit tests; hardware feedback from owners of each brand is welcome via GitHub Issues.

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
