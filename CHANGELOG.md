# Changelog

## v3.4.0 (2026-12-26)
- **Universal Bluetooth/BLE**: Classified devices via Windows PnP hardware classes (`Keyboard` / `Mouse` / `AudioEndpoint` / `MEDIA` / `XboxComposite` / `HIDClass`) and battery property fallback instead of dropping unknown brand names; read all GATT `0x180F` services/characteristics (lowest valid value for multi-battery TWS/split keyboards).
- **Standard USB-IF HID Battery**: Added brand-agnostic Feature report support for `0x06/0x20` (Battery Strength) and `0x85/0x65..0x66` (Battery System).
- **Native XInput Gamepads**: Added `xinput1_4.dll` wireless battery support for Xbox One / Series X|S and compatible gamepads.
- **ASUS ROG Omni Auto-Probe**: Automatically probes unknown newer ROG PIDs on mouse/keyboard channels instead of skipping them.
- **Compatibility Hardening**: Scaled auto-hide taskbar reserve caps for 4K 150%/200% DPI; fell back cleanly when `WDA_EXCLUDEFROMCAPTURE` is unsupported (Windows 10 < 2004).
- **Diagnostics**: Added privacy-safe `--diag <path>` report (redacted MACs, no usernames or device serial paths) to simplify community device requests.

## v3.3.1 (2026-12-25)
- **Fix**: Sync taskbar capsule devices immediately when switching back from tray-only mode (`○ —` issue) and compute exact capsule width from content measure.
- **Release Prep**: Added MIT `LICENSE`, GitHub Actions CI workflow, portable `make_icon.py`, hardened `build.bat` preflight checks, and cleaned unused Win32 imports.

## v3.3 (2026-12-25)
- **Minimalist Refactor**: Simplified tray menu from 9 items to 4 (`电量胶囊` / `刷新` / `开机自启动` / `退出`), card header from 4 buttons to 2 (`刷新` / `收起或关闭`), and consolidated Liquid Glass to a single tuned material (~792 net lines removed).

## v3.2.2 (2026-12-25)
- **Fix (Critical)**: Fixed `0x80131506` / `0xc0000005` CLR heap/stack corruption in asynchronous HID `OVERLAPPED` I/O by moving `OVERLAPPED` and I/O buffers to unmanaged heap and draining cancelled IRPs with `GetOverlappedResult(..., true)`.
- **Test**: Added `--stress-scan <count>` CLI mode (concurrent forced Gen2 GC during real HID scans).

## v3.2.1 (2026-12-25)
- **Fix**: Enforced live 3-layer Z-order (`Card > DockGuide > Shell_TrayWnd`) on every drag frame and woke Windows 11 auto-hide taskbar when dragging near the taskbar edge.

## v3.2 (2026-12-25)
- **Perf**: Zero-IPC `CompositionTarget.Rendering` drag loop and 4× downsampled blur cache (`3 ms` build, `0.55 ms/frame` capsule rendering).
- **UX**: Removed drag air wall above taskbar and added click-through dashed `DockGuideWindow`.

## v3.1 (2026-12-25)
- Unified floating and docked capsules into a single mutually exclusive `DisplayMode` state machine.

## v3.0 (2026-12-25)
- Added `PerMonitorV2` DPI awareness, `TaskbarHelper`, `TaskbarWidgetWindow`, `ScreenBackdropCache`, and Snell-refraction Liquid Glass 3.0.

## v2.0 (2026-12-25)
- Modularized codebase into `Core/`, `Scanning/`, `Services/`, `Tray/`, `Glass/`, and `UI/`, with unit tests (`tests/SelfTest.cs`).

## v1.0
- Initial Windows peripheral battery tray tool.
