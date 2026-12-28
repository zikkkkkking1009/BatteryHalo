<div align="center">

<img src="assets/hero_banner.png" width="100%" alt="BatteryHalo — Liquid Glass Battery Monitor for Windows" />

<br />

<h3>Ditch 2 GB of bloated vendor suites. One 228 KB Liquid Glass capsule for every wireless peripheral on Windows.</h3>

<p>
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/releases/download/v1.1.0/BatteryHalo-v1.1.0-win-x64.zip">
    <img src="https://img.shields.io/badge/%E2%AC%87%20Download%20for%20Windows%20v1.1.0-136%20KB%20Portable-30D158?style=for-the-badge" alt="Download for Windows v1.1.0" />
  </a>
  &nbsp;
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/releases/latest">
    <img src="https://img.shields.io/github/v/release/zikkkkkking1009/BatteryHalo?style=for-the-badge&color=1F6FEB&label=Release" alt="Latest Release" />
  </a>
  &nbsp;
  <a href="README.md">
    <img src="https://img.shields.io/badge/Language-%E7%AE%80%E4%BD%93%E4%B8%AD%E6%96%87-555555?style=for-the-badge" alt="简体中文 README" />
  </a>
</p>

<p>
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/actions/workflows/ci.yml"><img src="https://github.com/zikkkkkking1009/BatteryHalo/actions/workflows/ci.yml/badge.svg" alt="Build & Test" /></a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%202004%2B%20%2F%2011-0078D4?style=flat-square" alt="Platform" />
  <img src="https://img.shields.io/badge/RAM-~3%20MB%20Idle-30D158?style=flat-square" alt="RAM" />
  <img src="https://img.shields.io/badge/License-MIT-30D158?style=flat-square" alt="MIT License" />
</p>

| **`228 KB`** | **`~3 MB`** | **`0.55 ms/frame`** | **`10+ Brands`** |
| :---: | :---: | :---: | :---: |
| Single portable `.exe` | Tray-only idle RAM | 240Hz silky drag | + Bluetooth / HID / Gamepads |

</div>

---

## Live Interaction Demo

<p align="center">
  <img src="assets/demo_interaction.gif" width="92%" alt="BatteryHalo Demo: Adaptive Liquid Glass drag, taskbar dock drop zone, and minimalist card expand" />
</p>

<p align="center">
  <sub>① Drag across dark/light wallpapers (real-time adaptive refraction) → ② Pull down to wake auto-hide taskbar & snap into the drop zone → ③ Click to expand the minimalist card</sub>
</p>

---

## Why BatteryHalo?

<p align="center">
  <img src="assets/vs_bloatware.png" width="96%" alt="Vendor Bloatware Suites vs BatteryHalo" />
</p>

| Comparison | Bloated Vendor Suites | BatteryHalo |
| --- | --- | --- |
| **Disk Footprint** | `1.5–3 GB` across multiple suites | **`228 KB` single `.exe`** (`136 KB` ZIP), zero dependencies |
| **Idle Memory** | `500 MB–1.5 GB` always running | **`~3 MB`** in tray-only mode |
| **Mixed Brands** | One heavy app per manufacturer | **One unified capsule** for everything |
| **Glanceability** | Must open clunky dashboards | **Docked right beside the system tray** (auto red ring ≤ 20%) |
| **Optics & Feel** | Breaks when Windows transparency is off | **Pure C# Snell-refraction glass**; silky 240Hz drag |
| **Privacy** | Forced logins, popups, telemetry | **100% offline & open-source (MIT)** — zero ads, zero tracking |

---

## Liquid Glass Craft & Real Renders

<p align="center">
  <img src="assets/preview_adaptive.png" width="96%" alt="Dark vs Light Adaptive Liquid Glass Cards" />
</p>

<p align="center">
  <sub>Pure C# optics sample underlying wallpaper luminance and bend edge highlights continuously (<code>ThemeMix</code> lerp). Minimalist card header with just Refresh &amp; Close.</sub>
</p>

<p align="center">
  <img src="assets/preview_compact.png" width="460" alt="Real C# Rendered Liquid Glass Capsule" />
  <br />
  <sub>Actual C# glass engine render: floating Liquid Glass capsule</sub>
</p>

<p align="center">
  <img src="assets/preview_taskbar.png" width="760" alt="Real C# Rendered Taskbar Docked Capsule" />
  <br />
  <sub>Actual C# glass engine render: single unified capsule docked on the Windows taskbar</sub>
</p>

---

## Supported Brands & Protocols

<p align="center">
  <img src="https://img.shields.io/badge/ASUS%20ROG-000000?style=flat-square" alt="ASUS ROG" />
  <img src="https://img.shields.io/badge/Razer-44D62C?style=flat-square&logoColor=black" alt="Razer" />
  <img src="https://img.shields.io/badge/Logitech%20G-00B8FC?style=flat-square&logoColor=white" alt="Logitech" />
  <img src="https://img.shields.io/badge/SteelSeries-FF5200?style=flat-square" alt="SteelSeries" />
  <img src="https://img.shields.io/badge/Corsair-FFD200?style=flat-square&logoColor=black" alt="Corsair" />
  <img src="https://img.shields.io/badge/HyperX-E11B22?style=flat-square" alt="HyperX" />
  <img src="https://img.shields.io/badge/PlayStation-003087?style=flat-square" alt="PlayStation" />
  <img src="https://img.shields.io/badge/Xbox%20%2F%20XInput-107C10?style=flat-square" alt="Xbox" />
  <img src="https://img.shields.io/badge/ATK%20%2F%20MCHOSE-374151?style=flat-square" alt="ATK / MCHOSE" />
  <img src="https://img.shields.io/badge/AULA%20%2F%20Compx-4B5563?style=flat-square" alt="AULA / Compx" />
  <img src="https://img.shields.io/badge/Bluetooth%20%2F%20BLE-0082FC?style=flat-square" alt="Bluetooth" />
  <img src="https://img.shields.io/badge/USB--IF%20HID-2563EB?style=flat-square" alt="USB-IF HID" />
</p>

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

> `*` Implemented strictly from upstream open-source protocol specs (OpenRazer / HeadsetControl / Linux `hid-playstation`) and verified with `SelfTest` (`98/98` unit tests); physical hardware reports from community owners are welcome! If a device is still missing, attach a **privacy-safe diagnostic report** (no username, full MAC, or serial paths) to an [Issue](https://github.com/zikkkkkking1009/BatteryHalo/issues):
> ```bat
> BatteryHalo.exe --diag diag.txt
> ```

---

## 30-Second Quick Start

1. **Download**: Grab `BatteryHalo-v1.1.0-win-x64.zip` (`136 KB`) from the button above or [Releases](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest).
2. **Unzip & run**: Double-click `BatteryHalo.exe` — built-in .NET Framework 4.x means zero extra runtime installs.
3. **Controls**:
   - **Left-click tray / docked capsule**: Toggle the detail card
   - **Drag capsule**: Move freely anywhere; pull toward the taskbar until the dashed drop zone turns green and release to dock
   - **Double-click desktop capsule**: Expand into the detail card (just `Refresh` and `Close` in the header)
   - **Tray menu** (4 minimal items): Toggle capsule · Refresh · Start with Windows · Exit

<details>
<summary><b>🛠 Developer Guide (Build from Source / CLI Options)</b></summary>

<br />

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

</details>

<details>
<summary><b>❓ FAQ (SmartScreen / Config Paths / Requirements)</b></summary>

<br />

- **SmartScreen warning on first run**: The binary is unsigned. Choose **More info → Run anyway**, or build it locally with `build.bat ci`.
- **Config & log paths**:
  - Config: `%APPDATA%\BatteryHalo\settings.ini`
  - Log: `%LOCALAPPDATA%\BatteryHalo\halo.log`
- **Requirements**: Windows 10 2004 (Build 19041)+ / Windows 11 (64-bit), .NET Framework 4.7.2+.

</details>

---

<div align="center">

Tired of running 4 bloated vendor suites just to check your battery? Give it a ⭐ **Star**!<br />
Open an [Issue](https://github.com/zikkkkkking1009/BatteryHalo/issues) with `--diag diag.txt` to request new wireless devices.

<sub>MIT Licensed · Zero Ads · Zero Telemetry · 100% Local</sub>

</div>
