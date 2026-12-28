<div align="center">

<img src="assets/hero_banner.png" width="100%" alt="BatteryHalo — Liquid Glass Battery Monitor for Windows" />

<br />

<p align="center">
  <img src="assets/badges/lang_zh_on.svg" height="30" alt="简体中文" />
  &nbsp;
  <a href="README_EN.md"><img src="assets/badges/lang_en_off.svg" height="30" alt="Switch to English" /></a>
</p>

<h1>BatteryHalo 电量光环 — Windows 11/10 任务栏无线外设电量监控</h1>

<p>告别 2GB 驱动全家桶（G HUB / 奥创 Armoury Crate / 雷云 Synapse / iCUE / GG）—— 一个 228 KB 液态玻璃胶囊，实时显示蓝牙与 2.4GHz 鼠标、键盘、耳机、手柄电量。</p>

<p align="center">
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/releases/download/v1.1.0/BatteryHalo-v1.1.0-win-x64.zip"><img src="assets/badges/cta_download_zh.svg" height="42" alt="立即下载 Windows 版 v1.1.0 (136 KB)" /></a>
  &nbsp;&nbsp;
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/releases/latest"><img src="assets/badges/cta_releases_zh.svg" height="42" alt="全部版本" /></a>
</p>

<p align="center">
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/zikkkkkking1009/BatteryHalo/ci.yml?branch=main&style=flat-square&label=CI&labelColor=161B22&color=30D158&logo=githubactions&logoColor=white" alt="CI Status" /></a>
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/releases/latest"><img src="https://img.shields.io/github/v/release/zikkkkkking1009/BatteryHalo?style=flat-square&label=Release&labelColor=161B22&color=1F6FEB&logo=github&logoColor=white" alt="Latest Release" /></a>
  <img src="https://img.shields.io/badge/Windows-10%202004%2B%20%2F%2011-0078D4?style=flat-square&labelColor=161B22" alt="Platform" />
  <img src="https://img.shields.io/badge/RAM-~3%20MB%20Idle-238636?style=flat-square&labelColor=161B22" alt="RAM" />
  <img src="https://img.shields.io/badge/License-MIT-6E7681?style=flat-square&labelColor=161B22" alt="MIT License" />
  <a href="https://github.com/zikkkkkking1009/BatteryHalo/stargazers"><img src="https://img.shields.io/github/stars/zikkkkkking1009/BatteryHalo?style=flat-square&label=Stars&labelColor=161B22&color=E3B341&logo=github&logoColor=white" alt="GitHub Stars" /></a>
</p>

| <b><code>228&nbsp;KB</code></b> | <b><code>~3&nbsp;MB</code></b> | <b><code>0.55&nbsp;ms</code></b> | <b><code>10+&nbsp;品牌</code></b> |
| :---: | :---: | :---: | :---: |
| 单文件免安装 | 托盘静默内存 | 240Hz 单帧耗时 | + 蓝牙 / HID / 手柄 |

</div>

---

## 一眼看懂：丝滑交互演示

<p align="center">
  <img src="assets/demo_interaction.gif" width="92%" alt="BatteryHalo 交互演示：深浅壁纸自适应折射、无空气墙直拖停靠任务栏、点击展开极简卡片" />
</p>

<p align="center">
  <sub>① 深色液态玻璃 → ② 浅色壁纸实时自适应 → ③ 自动唤醒隐藏任务栏并一拖停靠 → ④ 轻点展开多品牌极简详情卡</sub>
</p>

---

## 为什么选 BatteryHalo？

<p align="center">
  <img src="assets/vs_bloatware.png" width="96%" alt="传统外设全家桶 vs BatteryHalo 电量光环" />
</p>

| 维度 | 传统外设驱动全家桶 | BatteryHalo 电量光环 |
| --- | --- | --- |
| **体积与依赖** | 多套合计 `1.5–3 GB`，装完一堆服务 | **`228 KB` 单文件**（压缩包 `136 KB`），零第三方依赖 |
| **常驻内存** | `500 MB–1.5 GB` 后台常驻 | 仅托盘弹窗待机 **`~3 MB`**，常驻胶囊亦极轻 |
| **多品牌混搭** | 耳机一套、鼠标一套、键盘再一套 | **一个胶囊统一显示**，告别来回切软件 |
| **查看效率** | 得打开臃肿主界面才能瞄一眼电量 | **停靠任务栏右侧**，余光一眼看清（低电自动红环提醒） |
| **视觉与流畅度** | 依赖系统透明效果 / 窗口生硬 | **纯 C# Snell 液态玻璃折射**，关掉透明效果依然通透；240Hz 跟手 |
| **隐私与广告** | 强推账号登录、广告弹窗、遥测上报 | **100% 离线开源（MIT）**，零广告零账号零遥测 |

---

## 液态玻璃视觉与实机渲染

<p align="center">
  <img src="assets/preview_adaptive.png" width="96%" alt="深浅壁纸自适应液态玻璃对比" />
</p>

<p align="center">
  <sub>纯 C# 光学管线实时采样壁纸亮度与边缘折射，跨图层平滑过渡（<code>ThemeMix</code> 连续插值），右上方极简保留「刷新」与「收起 / 关闭」两个按钮。</sub>
</p>

<p align="center">
  <img src="assets/preview_compact.png" width="460" alt="实机 C# 渲染桌面胶囊" />
  <br />
  <sub>实机 C# 光学引擎渲染：悬浮液态玻璃胶囊</sub>
</p>

<p align="center">
  <img src="assets/preview_taskbar.png" width="760" alt="实机 C# 渲染任务栏停靠胶囊" />
  <br />
  <sub>实机 C# 光学引擎渲染：任务栏右侧单胶囊停靠态（全局唯一，无重复悬浮窗）</sub>
</p>

---

## 支持品牌与协议

<p align="center">
  <img src="https://img.shields.io/badge/ASUS%20ROG-161B22?style=flat-square&logo=republicofgamers&logoColor=FF1E27" height="26" alt="ASUS ROG" />
  <img src="https://img.shields.io/badge/Razer-161B22?style=flat-square&logo=razer&logoColor=44D62C" height="26" alt="Razer" />
  <img src="https://img.shields.io/badge/%20-Logitech%20G-161B22?style=flat-square&labelColor=00B8FC" height="26" alt="Logitech G" />
  <img src="https://img.shields.io/badge/SteelSeries-161B22?style=flat-square&logo=steelseries&logoColor=FF5200" height="26" alt="SteelSeries" />
  <img src="https://img.shields.io/badge/Corsair-161B22?style=flat-square&logo=corsair&logoColor=FFD200" height="26" alt="Corsair" />
  <img src="https://img.shields.io/badge/HyperX-161B22?style=flat-square&logo=hyperx&logoColor=E11B22" height="26" alt="HyperX" />
  <br />
  <img src="https://img.shields.io/badge/PlayStation-161B22?style=flat-square&logo=playstation&logoColor=3B82F6" height="26" alt="PlayStation" />
  <img src="https://img.shields.io/badge/%20-Xbox%20%2F%20XInput-161B22?style=flat-square&labelColor=107C10" height="26" alt="Xbox / XInput" />
  <img src="https://img.shields.io/badge/%20-ATK%20%2F%20MCHOSE-161B22?style=flat-square&labelColor=9CA3AF" height="26" alt="ATK / MCHOSE" />
  <img src="https://img.shields.io/badge/%20-AULA%20%2F%20Compx-161B22?style=flat-square&labelColor=9CA3AF" height="26" alt="AULA / Compx" />
  <img src="https://img.shields.io/badge/Bluetooth%20%2F%20BLE-161B22?style=flat-square&logo=bluetooth&logoColor=38BDF8" height="26" alt="Bluetooth / BLE" />
  <img src="https://img.shields.io/badge/%20-USB--IF%20HID-161B22?style=flat-square&labelColor=6366F1" height="26" alt="USB-IF HID" />
</p>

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

> `*` 标注的品牌已严格按官方开源上游驱动（OpenRazer / HeadsetControl / Linux `hid-playstation`）字节规范实现并通过 `SelfTest`（98/98 项）单元测试，因开发者手头无对应实体硬件，**欢迎对应品牌玩家反馈实测结果**。若你的设备仍未显示，可运行以下命令生成**脱敏诊断报告**（不含用户名、完整 MAC 或序列号）并提交 [Issue](https://github.com/zikkkkkking1009/BatteryHalo/issues)：
> ```bat
> BatteryHalo.exe --diag diag.txt
> ```

---

## 30 秒快速上手

1. **下载**：点击顶部按钮或前往 [Releases](https://github.com/zikkkkkking1009/BatteryHalo/releases/latest) 下载 `BatteryHalo-v1.1.0-win-x64.zip`（仅 `136 KB`）。
2. **解压并运行**：双击 `BatteryHalo.exe` 即可（Windows 自带 .NET Framework 4.x，免安装零依赖）。
3. **日常操作**：
   - **左键点击托盘 / 状态栏胶囊**：展开或收起详情卡片
   - **拖动胶囊**：全屏自由拖动；拉到任务栏虚线框变绿 `松手停靠` 后松手即停靠
   - **双击桌面胶囊**：展开详情卡片（右上角仅 `刷新` / `收起` 两个按钮）
   - **托盘右键菜单**（4 项极简）：`电量胶囊` · `刷新` · `开机自启动` · `退出`

<details>
<summary><b>🛠 开发者指南（从源码编译 / CLI 参数 / 目录结构）</b></summary>

<br />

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

```text
src/
├── App.cs              入口、单实例、PerMonitorV2 DPI、异常日志
├── AssemblyInfo.cs     程序集版本信息
├── Core/               配置、色板、稳定合并、防抖、日志
├── Glass/              液态玻璃光学引擎与背景缓存
├── Scanning/           蓝牙/BLE、标准 HID、XInput、ROG/Compx/罗技/雷蛇/赛睿/海盗船/HyperX/Sony/ATK 并行扫描
├── Services/           任务栏几何/Z序、调度、低电提醒、自启、全屏检测
├── Tray/               托盘菜单、图标绘制、单一胶囊调度
└── UI/                 悬浮卡片/胶囊、任务栏停靠组件、虚线停靠槽
tests/
└── SelfTest.cs         98 项单元测试与 240Hz 渲染压测
```

</details>

<details>
<summary><b>❓ 常见问题（SmartScreen / 配置路径 / 系统要求）</b></summary>

<br />

- **不用装罗技 G HUB / 华硕奥创 / 雷蛇雷云也能看电量吗？**：可以。BatteryHalo 直接通过 Windows 原生蓝牙/BLE、标准 USB-IF HID、XInput 以及开源驱动协议读取电量，完全无需安装或后台常驻任何厂商全家桶。
- **支持 Windows 11 自动隐藏任务栏和 4K 高分屏吗？**：原生支持。拖动胶囊靠近任务栏底部时会自动唤醒隐藏任务栏并弹出虚线停靠槽；内置 PerMonitorV2 高 DPI 缩放与全屏游戏自动退避。
- **首次运行提示 Windows SmartScreen**：程序未购买商业代码签名证书，点击 **更多信息 → 仍要运行**，或自行通过 `build.bat ci` 编译。
- **配置与日志位置**：
  - 配置：`%APPDATA%\BatteryHalo\settings.ini`
  - 日志：`%LOCALAPPDATA%\BatteryHalo\halo.log`
- **系统需求**：Windows 10 2004 (Build 19041)+ / Windows 11（64 位），.NET Framework 4.7.2+（更早 Win10 版本自动回退半透明卡片不重影）。

</details>

---

<div align="center">

如果你也被多家外设驱动全家桶折磨过，点个 ⭐ **Star** 支持一下！<br />
欢迎带着 `--diag diag.txt` 报告来 [Issues](https://github.com/zikkkkkking1009/BatteryHalo/issues) 许愿你的无线外设。

<sub>基于 [MIT License](LICENSE) 开源 · 无广告 · 无遥测 · 纯本地运行</sub>

</div>
