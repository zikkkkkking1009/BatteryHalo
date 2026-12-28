<div align="center">

<img src="assets/hero_banner.png" width="100%" alt="BatteryHalo — Liquid Glass Battery Monitor for Windows" />

<br />

[简体中文](README.md) | **English**

<br />

[![Build & Test](https://github.com/zikkkkkking1009/BatteryHalo/actions/workflows/ci.yml/badge.svg)](https://github.com/zikkkkkking1009/BatteryHalo/actions/workflows/ci.yml)
[![Latest Release](https://img.shields.io/github/v/release/zikkkkkking1009/BatteryHalo?style=flat-square&color=30D158)](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%202004%2B%20%2F%2011-0078D4?style=flat-square)](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.x%20Built--in-512BD4?style=flat-square)](#build-from-source)
[![License](https://img.shields.io/badge/License-MIT-30D158?style=flat-square)](LICENSE)

Minimalist, zero-dependency wireless peripheral battery monitor for Windows.<br />
One unified Liquid Glass capsule — float it freely on your desktop or dock it right beside the system tray.

</div>

---

## Preview

<p align="center">
  <img src="assets/showcase_scene.png" width="92%" alt="BatteryHalo Desktop and Taskbar Concept" />
</p>

<p align="center">
  <img src="assets/preview_compact.png" width="500" alt="Rendered Liquid Glass Capsule" />
</p>

<p align="center">
  <img src="assets/preview_taskbar.png" width="760" alt="Rendered Taskbar Docked Capsule" />
</p>

## Highlights

- **Single Unified Capsule**: Only one capsule exists at a time — drag it seamlessly between your desktop and the right side of the taskbar with zero duplicate windows.
- **240Hz Silky Dragging**: VSync-locked `CompositionTarget.Rendering` loop + 4× downsampled backdrop cache (`~0.55 ms/frame`). Auto-wakes the Windows 11 auto-hide taskbar with a dashed drop zone guide.
- **Liquid Glass Optics**: Pure C# Snell-refraction glass pipeline that works even when Windows transparency effects are disabled, with smooth light/dark adaptive transitions (clean fallback on older Win10).
- **Tiny & Rock-Solid**: Zero third-party dependencies, `~3 MB` idle RAM in tray-only mode, unmanaged `OVERLAPPED` HID buffers with proper IRP draining verified under concurrent forced Gen2 GC stress testing.

## Supported Devices

| Connection | Protocol / Brand | Notes |
| --- | --- | --- |
| Bluetooth / BLE | PnP Class + GATT `0x180F` / `0x2A19` | Brand-agnostic detection via Windows PnP hardware classes & battery properties (lowest valid reading for multi-battery TWS/split keyboards) |
| Standard HID | USB-IF `0x06/0x20` & `0x85/0x65..0x66` | Generic HID Battery Strength & Battery System Feature reports |
| XInput | Native `xinput1_4.dll` | Xbox One / Series X\|S & compatible wireless gamepads |
| 2.4GHz Receiver | ASUS ROG (hardware-verified) | Headsets, mice, keyboards (auto-probes unknown newer Omni PIDs) |
| 2.4GHz Receiver | Compx / AULA etc. (hardware-verified) | `0x3554` 2.4GHz wireless keyboard receivers |
| 2.4GHz Receiver | Logitech HID++ 2.0 / `0x1F20` | Unifying / Bolt / Lightspeed, direct USB/wireless, plus G533/G535/G733/G933/G935/G Pro X headsets* |
| 2.4GHz / USB | Razer (`0x1532`) | 85+ wireless mice & keyboards (Viper V2/V3/V4 Pro, DeathAdder V2/V3/V4 Pro, Basilisk V3 Pro, Orochi V2, Cobra Pro, Naga, BlackWidow/DeathStalker V2 Pro, etc. via OpenRazer 90B Feature Report)* |
| 2.4GHz Receiver | SteelSeries (`0x1038`) | Arctis 1/7/7+/7P/7X/9/Pro, Nova 3P/5/7(Gen 1&2)/Pro Wireless (HeadsetControl protocol)* |
| 2.4GHz Receiver | Corsair (`0x1B1C`) | Void / Void Pro / Void Elite / HS70 wireless headsets (HeadsetControl protocol)* |
| 2.4GHz Receiver | HyperX (`0x03F0`/`0x0951`) | Cloud Alpha Wireless, Cloud II Wireless (HP), Cloud III S Wireless, Cloud Flight (HeadsetControl protocol)* |
| USB / Bluetooth | Sony PlayStation (`0x054C`) | DualShock 4, DualSense, DualSense Edge (Linux `hid-playstation` protocol)* |
| 2.4GHz Receiver | ATK / MCHOSE | ATK Neptune N9 V2 Ultra, MCHOSE X9 / V9 Pro (`0x55/0x65` protocol)* |

> `*` Implemented strictly from upstream open-source protocol specs (OpenRazer / HeadsetControl / Linux `hid-playstation`) and verified with `SelfTest` unit tests; physical hardware reports from community owners are welcome! If a device is still missing, attach a **privacy-safe diagnostic report** (no username, full MAC, or serial paths) to an [Issue](https://github.com/zikkkkkking1009/BatteryHalo/issues):
> ```bat
> BatteryHalo.exe --diag diag.txt
> ```

## Quick Start

### Download Release (Recommended)

Grab `BatteryHalo-v1.1.0-win-x64.zip` from [Releases](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest), unzip, and run `BatteryHalo.exe` — no extra runtime required.

### Controls

- **Left-click tray / docked capsule**: Toggle the detail card.
- **Drag capsule**: Move freely anywhere; pull toward the taskbar to reveal the dashed drop zone, turn green, and release to dock.
- **Double-click desktop capsule**: Expand into the detail card (header has just `Refresh` and `Collapse / Close`).
- **Tray menu** (4 minimal items): `电量胶囊` (toggle resident capsule, remembers docked vs desktop) · `刷新` (refresh) · `开机自启动` (start with Windows) · `退出` (exit).

## Build from Source

Uses only the built-in Windows `csc.exe` (C# 5) — no Visual Studio or .NET SDK required:

```bat
build.bat ci
output\SelfTest.exe
```

CLI options:

- `--show` — open the card immediately on launch
- `--dump <path>` — write detected device batteries as UTF-8
- `--diag <path>` — write redacted hardware diagnostics for new-device support
- `--stress-scan <count>` — run repeated HID scans under concurrent forced Gen2 GC

## FAQ

- **SmartScreen warning on first run**: The binary is unsigned. Choose **More info → Run anyway**, or build it locally with `build.bat ci`.
- **Config & log paths**:
  - Config: `%APPDATA%\BatteryHalo\settings.ini`
  - Log: `%LOCALAPPDATA%\BatteryHalo\halo.log`
- **Requirements**: Windows 10 2004 (Build 19041)+ / Windows 11 (64-bit), .NET Framework 4.7.2+.

## License

Released under the [MIT License](LICENSE).
