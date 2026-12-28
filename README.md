<div align="center">

<img src="assets/hero_banner.png" width="100%" alt="BatteryHalo — Liquid Glass Battery Monitor for Windows" />

<br />

**简体中文** | [English](README_EN.md)

<br />

[![Build & Test](https://github.com/zikkkkkking1009/BatteryHalo/actions/workflows/ci.yml/badge.svg)](https://github.com/zikkkkkking1009/BatteryHalo/actions/workflows/ci.yml)
[![Latest Release](https://img.shields.io/github/v/release/zikkkkkking1009/BatteryHalo?style=flat-square&color=30D158)](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%202004%2B%20%2F%2011-0078D4?style=flat-square)](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.x%20Built--in-512BD4?style=flat-square)](#从源码编译)
[![License](https://img.shields.io/badge/License-MIT-30D158?style=flat-square)](LICENSE)

极简、零外部依赖的 Windows 无线外设电量托盘工具。<br />
只有一个液态玻璃电量胶囊，可自由拖放至桌面，或直接停靠在任务栏右侧。

</div>

---

## 视觉预览

<p align="center">
  <img src="assets/showcase_scene.png" width="92%" alt="BatteryHalo Desktop and Taskbar Concept" />
</p>

<p align="center">
  <img src="assets/preview_compact.png" width="500" alt="Rendered Liquid Glass Capsule" />
</p>

<p align="center">
  <img src="assets/preview_taskbar.png" width="760" alt="Rendered Taskbar Docked Capsule" />
</p>

## 核心特性

- **单一胶囊仓**：任何时刻只存在一个电量胶囊，桌面 ↔ 任务栏右侧无缝拖入拖出，告别重复悬浮窗。
- **240Hz 零延迟拖拽**：VSync 帧循环 + 4× 降采样缓存（均值 `0.55 ms/帧`），高刷屏丝滑跟手；拖向自动隐藏任务栏时会主动唤醒并显示虚线停靠槽。
- **液态玻璃光学引擎**：纯 C# Snell 折射光学管线，不依赖系统“透明效果”开关，支持深浅壁纸平滑自适应（旧版 Win10 自动回退半透明卡片不重影）。
- **轻量且稳定**：零第三方依赖，仅托盘弹窗待机约 `3 MB` 内存；异步 HID 读取全程非托管内存并排空 IRP，通过并发强制 Gen2 GC 硬件压测。

## 支持设备

| 连接方式 | 协议 / 品牌 | 支持情况与说明 |
| --- | --- | --- |
| 蓝牙 / BLE | PnP 硬件类 + GATT `0x180F` / `0x2A19` | **不挑品牌**：按系统硬件类与电量属性自动识别（多电池 TWS / 分体键盘取最低有效电量） |
| 标准 HID | USB-IF `0x06/0x20` & `0x85/0x65..0x66` | 品牌无关的标准 HID 电量键盘、触控板、数位板、耳机等 |
| XInput | Windows 原生 `xinput1_4.dll` | Xbox One / Series X\|S 及兼容无线手柄 |
| 2.4GHz 接收器 | 华硕 ROG（已实机验证） | 耳机、鼠标、键盘（Omni 接收器未知新款 PID 自动探测） |
| 2.4GHz 接收器 | Compx / 狼蛛等（已实机验证） | `0x3554` 2.4GHz 无线键盘接收器 |
| 2.4GHz 接收器 | 罗技 Logitech HID++ 2.0 / `0x1F20` | Unifying / Bolt / Lightspeed、直连设备及 G533/G535/G733/G933/G935/G Pro X 耳机* |
| 2.4GHz / USB | 雷蛇 Razer（`0x1532`） | 85+ 款无线鼠标/键盘（Viper V2/V3/V4 Pro、DeathAdder V2/V3/V4 Pro、Basilisk V3 Pro、Orochi V2、Cobra Pro、Naga、BlackWidow/DeathStalker V2 Pro 等，OpenRazer 90B Feature 协议）* |
| 2.4GHz 接收器 | 赛睿 SteelSeries（`0x1038`） | Arctis 1/7/7+/7P/7X/9/Pro、Nova 3P/5/7(Gen 1&2)/Pro Wireless（HeadsetControl 协议）* |
| 2.4GHz 接收器 | 海盗船 Corsair（`0x1B1C`） | Void / Void Pro / Void Elite / HS70 无线耳机（HeadsetControl 协议）* |
| 2.4GHz 接收器 | 极度未知 HyperX（`0x03F0`/`0x0951`） | Cloud Alpha Wireless、Cloud II Wireless (HP)、Cloud III S Wireless、Cloud Flight（HeadsetControl 协议）* |
| USB / 蓝牙 | Sony PlayStation（`0x054C`） | DualShock 4、DualSense、DualSense Edge（Linux `hid-playstation` 协议）* |
| 2.4GHz 接收器 | ATK / 迈从 MCHOSE | ATK Neptune N9 V2 Ultra、MCHOSE X9 / V9 Pro（`0x55/0x65` 协议）* |

> `*` 标注的品牌已严格按官方开源上游驱动（OpenRazer / HeadsetControl / Linux `hid-playstation`）字节规范实现并通过 `SelfTest` 单元测试，因开发者手头无对应实体硬件，**欢迎对应品牌玩家反馈实测结果**。若你的设备仍未显示，可运行以下命令生成**脱敏诊断报告**（不含用户名、完整 MAC 或序列号）并提交 [Issue](https://github.com/zikkkkkking1009/BatteryHalo/issues)：
> ```bat
> BatteryHalo.exe --diag diag.txt
> ```

## 快速开始

### 方式一：直接下载（推荐）

前往 [Releases](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest) 下载 `BatteryHalo-v1.1.0-win-x64.zip`，解压后双击 `BatteryHalo.exe` 即可运行（Windows 自带 .NET Framework 4.x，无需安装任何运行时）。

### 方式二：交互说明

- **左键点击托盘 / 状态栏胶囊**：展开或收起电量卡片。
- **拖动胶囊**：全屏自由拖动；拖向任务栏出现虚线框 `拖至此处停靠`，进入热区变绿 `松手停靠` 后松手即停靠。
- **双击桌面胶囊**：展开详情卡片（右上角仅保留 `刷新` 与 `收起 / 关闭` 两个按钮）。
- **托盘右键菜单**（4 项极简）：
  1. `电量胶囊`（开/关常驻胶囊，记忆上次停靠在状态栏或桌面）
  2. `刷新`
  3. `开机自启动`
  4. `退出`

### 从源码编译

仅使用 Windows 自带 `csc.exe`（C# 5 语法），无需 Visual Studio 或 .NET SDK：

```bat
build.bat ci
output\SelfTest.exe
```

命令行参数：

- `--show`：启动时立即弹出卡片
- `--dump <path>`：导出当前在线外设电量快照（UTF-8）
- `--diag <path>`：导出脱敏硬件诊断报告（用于反馈新设备适配）
- `--stress-scan <count>`：在并发强制 Gen2 GC 下连续执行 HID 扫描压测

## 目录结构

```text
src/
├── App.cs              入口、单实例、PerMonitorV2 DPI、异常日志
├── AssemblyInfo.cs     程序集版本信息
├── Core/               配置、色板、稳定合并、防抖、日志
├── Glass/              液态玻璃光学引擎与背景缓存
├── Scanning/           蓝牙/BLE、标准 HID、XInput、罗技/华硕/Compx 并行扫描与脱敏诊断
├── Services/           任务栏几何/Z序、调度、低电提醒、自启、全屏检测
├── Tray/               托盘菜单、图标绘制、单一胶囊调度
└── UI/                 悬浮卡片/胶囊、任务栏停靠组件、虚线停靠槽
tests/
└── SelfTest.cs         单元测试与 240Hz 渲染压测
```

## 常见问题

- **首次运行提示 Windows SmartScreen**：程序未购买商业代码签名证书，点击 **更多信息 → 仍要运行**，或自行通过 `build.bat ci` 编译。
- **配置与日志位置**：
  - 配置：`%APPDATA%\BatteryHalo\settings.ini`
  - 日志：`%LOCALAPPDATA%\BatteryHalo\halo.log`
- **系统需求**：Windows 10 2004 (Build 19041)+ / Windows 11（64 位），.NET Framework 4.7.2+（更早 Win10 版本自动关闭防自捕截屏并回退半透明卡片）。

## 开源协议

基于 [MIT License](LICENSE) 开源。
