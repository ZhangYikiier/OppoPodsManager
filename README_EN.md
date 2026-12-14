# OPPO Pods Manager (Windows / Linux)

[中文](https://github.com/ZhangYikiier/OppoPodsManager/blob/main/README.md) | [English](https://github.com/ZhangYikiier/OppoPodsManager/blob/main/README_EN.md)

[![CI](https://github.com/ZhangYikiier/OppoPodsManager/actions/workflows/ci.yml/badge.svg)](https://github.com/ZhangYikiier/OppoPodsManager/actions/workflows/ci.yml)

> **📦 Upstream archived**: the original repository ([Zhaoyi-ya/OppoPodsManager](https://github.com/Zhaoyi-ya/OppoPodsManager)) is no longer developed or maintained as of 2026-09-30.
> This repository is a community fork, currently at **v2.0.9**. See [Changes in this fork](#changes-in-this-fork) below.

---

Manage your Bluetooth earbuds right from your desktop — check battery, switch noise cancelling, tune EQ,
and manage multi-device connections without opening the phone app.

**6 brands supported**: OPPO / OnePlus / realme (135 official models), vivo / iQOO (43 official models),
Huawei FreeBuds, Xiaomi / Redmi, Edifier, and Apple AirPods. Capabilities are auto-detected per model — the UI
only shows what your earbuds actually support.

---

## Table of Contents

- [Features](#features)
- [Supported Brands & Devices](#supported-brands--devices)
- [Requirements](#requirements)
- [Getting Started](#getting-started)
- [Interface Guide](#interface-guide)
- [Settings Guide](#settings-guide)
- [Network Connection](#network-connection)
- [FAQ](#faq)
- [Building from Source](#building-from-source)
- [Changes in this fork](#changes-in-this-fork)
- [Maintainers](#maintainers)
- [Font Notice](#font-notice)
- [Acknowledgements](#acknowledgements)
- [License](#license)

---

## Features

### Battery & Wear
- **Multiple readings**: Left / Right / Case shown separately, with charging status ⚡; single-battery devices automatically switch to a single-column layout
- **Wear detection**: in-case / worn / removed, in real time
- **Live state sync**: every toggle and mode continuously reads back the real state from the earbuds and restores it after an app restart, so the UI always matches your earbuds

### Noise Cancelling
- **Dynamic ANC modes**: main modes shown per model (Off / NC / Transparency / Adaptive)
- **ANC sub-levels**: Smart / Deep / Medium / Light, listed automatically per model
- **Smart real-time level**: in Smart mode, shows the level the device computes on the fly (e.g. "Real-time: Deep"), matching the official app

### Sound
- **Master EQ**: available presets loaded per model, one-tap switching; models with custom EQ support expose band editing
- **Spatial sound**: on/off spatial soundstage
- **Spatial audio 3-mode**: Off / Fixed / Head Tracking (supported models); on connect the app reads back the mode currently selected on the earbuds and syncs the UI, restored correctly across restarts
- **Game sound**: dedicated gaming sound effect toggle (supported models), with live state read-back
- **Sound-effect mutex**: game sound and spatial sound are mutually exclusive — turning one on automatically turns the other off, matching the official app

### Other Controls
- **Game mode**: low-latency toggle, standard and compatible implementations
- **Dual-device connection**: toggle simultaneous two-device connection
- **Multi-device management**: view connected devices, switch the active one with one click
- **Device info**: firmware version and audio codec display
- **Find my earbuds**: play a locating tone on the earbuds (supported models)

### Notifications
- **Connection card**: a semi-transparent status card slides in at the bottom-right on connect / disconnect
- **Battery alerts**: tiered alerts for low (≤20%) and critical (≤10%) battery
- **Independent toggles**: low-battery alerts and connection pop-ups can be turned off separately; pop-up duration is adjustable (3–8 s)

### Desktop Experience
- **System tray**: left-click toggles the mini status window, double-click opens the main window, right-click opens the menu, hover shows live battery
- **Minimize to tray**: closing the window minimizes to tray instead of quitting (optional)
- **Auto-start**: launch silently into the tray with the system (optional; main window creation is deferred on silent startup to save memory)
- **Single-instance protection**: launching again won't spawn a second tray icon or contend for the Bluetooth link; on Windows, re-launching wakes the running main window
- **Auto-reconnect**: reconnects automatically after a disconnection
- **Theme**: follows system light/dark, or set it manually
- **Interface customization**: custom background image (with blur strength), card opacity, language (Simplified Chinese / English / Deutsch / Русский, or follow system)
- **Window acrylic blur** (Windows): optional frosted-glass window effect

---

## Supported Brands & Devices

| Brand | Model detection | Coverage |
|-------|----------------|----------|
| **OPPO** · **OnePlus** · **realme** | 135 official models | Mostly: battery / ANC / sound / spatial audio / dual-device / find-my-earbuds |
| **vivo** · **iQOO** | 43 official models | Mostly: battery / ANC / sound / spatial audio / dual-device |
| **Huawei FreeBuds** | Per-model capability table | Mostly: battery / ANC / dual-device, shown per model |
| **Xiaomi** · **Redmi** | — | Preliminary: battery read-out (controls pending) |
| **Edifier** | — | Preliminary: basic info read-out |
| **Apple AirPods** | — | Preliminary: basic info read-out (control channel not implemented on desktop) |

Features vary by model (ANC sub-levels, spatial audio, dual-device, Master EQ, etc.). The app
**shows only what your model supports** — unsupported features never appear.

> This is a community reverse-engineering project; perfect adaptation or full functionality for every device is not guaranteed.
> Model tables are synced from the official apps and updated with each release.

---

## Requirements

- **Windows**: Windows 10 version 2004 (build 19041) or later, 64-bit (x64 / arm64)
- **Linux**: x64, BlueZ via D-Bus (`ObjectManager`, with `bluetoothctl` fallback) and `libbluetooth`
- **Hardware**: Bluetooth adapter + paired earbuds
- **Dependencies**: Self-contained (NativeAOT) builds are ready to use with no .NET install. Framework-dependent builds require the .NET Runtime 10.0.

---

## Getting Started

1. Download the latest build from [Releases](https://github.com/ZhangYikiier/OppoPodsManager/releases)
2. Unzip anywhere
3. **Pair your earbuds first** in your system's Bluetooth settings (this matters — the app doesn't handle pairing)
4. Run it — the app discovers and connects to paired earbuds automatically

Once connected, the main window shows battery and all controls. Your settings (theme, language, pop-up
preferences, tray/auto-start preferences) are remembered.

---

## Interface Guide

Main window, top to bottom:

| Section | Description |
|---------|-------------|
| **Device list** (sidebar) | Connected devices; expand to view and switch the active one |
| **Battery card** | Title is the current earbud name (the dot on its left shows connection state: green = connected, red = disconnected); the row ends with the multi-device selector, refresh and reconnect buttons; below are the battery readings, charging status and wear state |
| **Noise Cancelling** | Main-mode segmented selector + sub-levels (generated per model); shows real-time level in Smart mode |
| **Spatial Audio** | 3-mode selection (only shown on supported models), auto-synced to the mode currently set on the earbuds |
| **Features** | Spatial sound, game mode, game sound, dual-device toggles + Master EQ dropdown (all shown per model, state read back live) |

**Settings page**: local device info (name / firmware / codec), connection strategy (auto-select, priority device),
minimize-to-tray, auto-start, get update, restore hidden devices, about.

---

## Settings Guide

**Personalization page**:

| Group | Options |
|-------|---------|
| Appearance | Language (Auto / 中文 / English / Deutsch / Русский), theme (follow system / dark / light), card opacity |
| Notifications | Low-battery alert toggle, connection pop-up toggle, pop-up duration (3–8 s) |
| Background | Custom background image (thumbnail picker, add new), background blur strength |
| Custom earbud artwork | Assign images for case / left / right / full headphone (over-ear/neckband), reset to default |
| Device | Custom device name |
| Advanced (Beta) | Advanced rendering, window acrylic blur (Windows only; the window reloads to apply) |

---

## Network Connection

This app **makes no network requests of its own**: there is no version check and no update-server query.

- **No data is uploaded**: it does not collect or upload any device info, earbud data, usage habits, or any personal information.
- The "Get Update" button in Settings simply opens this repository's Releases page in your default browser (the request is made by the browser, not by the app); the app never compares versions in the background.
- No analytics, tracking, or telemetry code is built in.

The app runs fully offline — every local feature keeps working.

---

## FAQ

**Q: The app can't find my earbuds?**
First make sure they're paired and connected in your system's Bluetooth settings. The app only connects to already-paired devices; it doesn't handle pairing.

**Q: Connected, but some features are missing?**
The UI adapts to your model — features your earbuds don't support (no spatial audio, no ANC sub-levels, etc.) won't appear.

**Q: How do I rename my earbuds in the UI?**
Set a custom name under **Personalization → Device → Custom Device Name**.

**Q: My brand only shows battery, with no ANC or sound controls?**
That brand's protocol support is still in progress (see [Supported Brands & Devices](#supported-brands--devices)).
Read-only info such as battery and wear state works regardless.

**Q: ANC level names differ from the official app?**
The ANC level names (Smart / Deep / Medium / Light) match the official app. Smart mode switches levels based on your environment, and the UI shows the currently computed level.

**Q: Turning on game sound turned off spatial sound (or vice versa)?**
That's by design. Game sound and spatial sound are mutually exclusive on the earbuds — only one can be active at a time. Enabling one automatically disables the other and sends that to the earbuds, matching the official app.

**Q: A toggle doesn't match the earbuds / restores wrong after a restart?**
The app continuously reads back the real state from the earbuds (spatial audio mode, game sound, game mode, dual-device, etc.) and restores it on restart. If you briefly see a toggle flicker, that's the read-back syncing with your action — it settles in a moment.

**Q: I don't want the connection pop-up / battery alerts?**
Turn each one off under **Personalization → Notifications**; you can also adjust how long pop-ups stay on screen.

**Q: The app keeps running after I close the window?**
If "minimize to tray" is enabled, closing the window just hides it to the tray. Right-click the tray icon to quit.

**Q: Does it work on Linux?**
Yes. Linux talks to the earbuds over BlueZ (D-Bus) and covers the same feature set as Windows;
the frosted-glass window effect is Windows-only.

---

## Building from Source

Requires **.NET SDK 10.0** or later.

```bash
git clone https://github.com/ZhangYikiier/OppoPodsManager.git
cd OppoPodsManager

# Debug build (the Windows backend is selected by RID or build property)
dotnet build OppoPodsManager.csproj -c Debug

# Run unit tests
dotnet test OppoPodsManager.Tests/OppoPodsManager.Tests.csproj -c Debug

# Publish (NativeAOT self-contained single file; no .NET needed on the target machine)
dotnet publish OppoPodsManager.csproj -c Release -r win-x64      # Windows x64
dotnet publish OppoPodsManager.csproj -c Release -r linux-x64    # Linux x64
```

The backend switches by platform automatically: Windows uses the WinRT Bluetooth APIs
(`net10.0-windows10.0.19041.0`), Linux uses BlueZ over D-Bus (`net10.0` + `Tmds.DBus`).
The same codebase serves both via MSBuild conditionals — no manual code changes needed.
GitHub Actions CI/CD is configured: every push builds and runs unit tests on both Windows and Linux, and `v*` tags build and attach NativeAOT release archives.

---

## Changes in this fork

Based on upstream `v2.0` (2026-09-29).

| Version | Changes |
|---------|---------|
| v2.0.1 / v2.0.2 | Fixed silent startup on auto-start; removed the logging system; trimmed the Settings tool row; rewrote the About page |
| v2.0.3 | "Off" noise mode on its own row in the mini window; restored "Get Update" pointing at this repo (**this release was broken, see below**) |
| v2.0.4 | **Fixes both v2.0.3 regressions**: mini window would not open; "Get Update" was missing |
| v2.0.5 | Mini window sizes to its content (no scrolling); "Get Update" points at the repository home |
| v2.0.6 | Toast-duration dropdown drops the "(Default)" suffix and simply reads `5s` |
| v2.0.7 | Noise-mode order normalized so "Adaptive" sits between "Noise Cancelling" and "Transparency" |
| v2.0.8 | About page drops the "community fix · silent startup repaired" line |
| v2.0.9 | Stability & engineering overhaul: fixed Windows/Linux RFCOMM & socket leaks, `SukiTheme` window memory leak, BLE cache growth, single-instance mutex, lazy silent-startup window, resource/l10n cleanup, unit tests & GitHub Actions CI/CD |

### 1. Silent startup fix (v2.0.1 / v2.0.2)

**"Silent startup" on auto-start stopped working in v2.0** — with auto-start enabled, the main window
popped up on every login instead of quietly staying in the tray. Three regressions were introduced relative to v1.1.x:

| Location | v1.1.x | v2.0 |
|----------|--------|------|
| `App.IsMinimizedStartup()` | Parsed command-line args (`--minimized` / `-minimized` / `/minimized` / `--tray` / `/tray`) | Hard-coded to `false`, so it never matched |
| `WindowsStartup.SetEnabled()` | Wrote the Run value as `"exe" --minimized` | Wrote just `"exe"`, so no arg at startup |
| `App.OnFrameworkInitializationCompleted()` | Left `desktop.MainWindow` unset on silent startup | Always set it; Avalonia calls `Show()` on it once startup completes, so the window always appeared |

Behaviour after the fix matches v1.1.x (and in **v2.0.9** was further improved to create the main window lazily):

- On auto-start the main window is **not instantiated until needed** (from v2.0.9 onward, created lazily when opened from the tray or re-launched), reducing idle memory with no taskbar ghost
- **Auto-connect still runs** on silent startup (the initial connect is now issued explicitly, since an unshown window never fires `Opened`)
- Revealing the window from the tray **restores the taskbar entry** (hidden at construction time for silent startup; covers the window-reload path too)

> **Upgrade note**: coming from v2.0, the existing Run entry has no argument. Toggle
> **Settings → Auto-start** off and on once so the app writes the new `--minimized` value.

Device protocols, noise cancelling, EQ, notifications and multi-device handling are untouched.
Builds cleanly with `.NET SDK 10.0.302` (0 errors), and was verified on a real host:

| Launch mode | Main window handle | Result |
|---|---|---|
| Normal | non-zero | Window shown normally |
| `--minimized` | `0` | No window, process keeps running |

### 2. Logging removed (v2.0.2)

The logging system (`ApplicationLog`) and every log entry point in the UI are **gone**, not just hidden:

- Removed `ApplicationLog`, `FeedbackExportService`, the log page (`LogView`) and the `LogPanel` host
- Cleaned ~354 log statements across 37 files and 97 unused `catch` variables across 27 files

> Side effect: the app used to crash at startup with `UnauthorizedAccessException` when the log
> directory was not writable. With logging gone, that failure point no longer exists.

### 3. Settings tool row trimmed (v2.0.2)

"Submit Feedback" and "View Log" were removed. v2.0.3 restored **Get Update**, pointing at this fork's Releases page.

The Settings tool row is now: **Get Update / Restore hidden devices / About**.

### 4. About page rewritten (v2.0.2)

Version suffix "内测版" removed, GitHub link points at this fork, plus a line noting it is a community
build with the silent-startup fix.

### 5. "Off" on its own row (v2.0.3)

The tray mini window used to cram every noise mode into one row; with 3–4 entries even equal-width
splitting squeezed the labels because each segment has a minimum width. **"Off" now sits on its own row**,
while the remaining modes (Noise cancelling / Transparency / Adaptive…) stay on the row above.

### 6. XAML resource defect fixed (v2.0.4)

**v2.0.3 had two real failures: the mini window would not open at all, and "Get Update" was missing.**

Both had the same root cause: Avalonia's incremental XAML compilation did not recompile the changed
`.axaml` files into the resource bundle. The C# code referenced `AncOffRow` / `BtnCheckUpdate`, but the
compiled XAML resources were stale and did not contain those controls — constructing the mini window
therefore touched a non-existent control field and threw, while the Settings button was simply absent.

v2.0.4 fixes this with a full rebuild (`rm -rf obj bin`) and restores the accidentally deleted
`Settings_GetUpdate` localization key.

> Verified: the Settings tool row was checked via UI Automation and the "Get Update" button is present
> (`autoId=BtnCheckUpdate`). The mini window could not be tested here — the tray icon is not exposed to
> UI Automation, so it cannot be clicked programmatically.

### 7. Mini window auto-sizes (v2.0.5)

The mini window used to be pinned at `MaxHeight="440"`, so anything taller had to be scrolled into view.
The height cap and the `ScrollViewer` are gone: the window grows with its content and every card is
visible at once.

Matching change: when positioning the mini window, the tray controller now clamps the coordinates so the
top edge (and the close button) cannot be pushed off-screen when the content gets tall.

"Get Update" now opens the repository home `https://github.com/ZhangYikiier/OppoPodsManager`
instead of `/releases/latest`.

### 8. Toast duration loses the "(Default)" suffix (v2.0.6)

In Personalize → Toast settings → Toast duration, the 5-second entry used to read `5s (Default)`,
inconsistent with the other entries (3s / 4s / 6s / 7s / 8s). All four languages now simply read `5s`.

The entry still means 5 seconds — the index 2 ↔ 5s mapping is unchanged, so existing settings are kept.

### 9. Noise-mode order normalized (v2.0.7)

The main-mode row used to follow the official JSON's `noiseReductionMode` array **as-is**, and that
array is not consistently ordered — Adaptive (`modeType: 10`) is often placed last. The row therefore
read "Noise Cancelling / Transparency / Adaptive", and the order differed between models.

`BuildOptions` now normalizes to a fixed visual order before returning:

| Order | Mode | Label |
|-------|------|-------|
| 1 | NC | Noise Cancelling |
| 2 | Adaptive | Adaptive |
| 3 | Smart | Smart |
| 4 | Transparency | Transparency |
| 5–7 | Light / Medium / Deep | Light / Medium / Deep |
| 8 | Off | Off |

Unlisted keys sort to the end so future modes cannot land in an odd position.
Only the display order changes; `protocolIndex` and the commands sent to the earbuds are untouched.

### 10. About page trimmed (v2.0.8)

- Removed the "community fix · silent startup repaired" line under the version number
- "Get Update" now points at the repository home (see section 7)

The About page now reads: title → version → GitHub link → acknowledgements.

### 11. Connectivity, memory lifecycle & engineering improvements (v2.0.9)

- **Bluetooth transport**: fixed cross-thread `WSAGetLastError()` and Unicode P/Invoke mismatch in Windows RFCOMM; fixed Linux RFCOMM socket FD leak and added D-Bus `ObjectManager` discovery; filtered and bounded Windows Apple BLE advertisement cache
- **Lifecycle & concurrency**: added single-instance `Mutex` with main-window wake signal; made silent-startup `MainWindow` creation lazy; fixed `SukiTheme.OnBaseThemeChanged` subscription leak; hardened `ControlManager`, `ConnectionLink`, and `SettingsManager` concurrency and case-insensitive normalization
- **Packaging & CI/CD**: excluded `.cs` files from Avalonia resources, removed unused font package and duplicate assets, cleaned dead localization keys and unreachable `DeviceInfoView`, added unit tests and GitHub Actions CI/CD workflows

---

## Maintainers

**Upstream authors**:

- [@Zhaoyi-ya](https://github.com/Zhaoyi-ya)
- [@Dszsu](https://github.com/Dszsu)

**This fork**: [@ZhangYikiier](https://github.com/ZhangYikiier)

---

## Font Notice

This software embeds and uses the MiSans font for its user interface. MiSans is provided by Xiaomi. Copyright and licensing information are subject to Xiaomi's official statements and the MiSans Font Intellectual Property License Agreement:

- MiSans official page: https://hyperos.mi.com/font/
- MiSans FAQ: https://hyperos.mi.com/font/en/faq/

According to MiSans’ official statements, this project specifies the use of the MiSans font in the software, and it does not involve any modification, further development, separate distribution, or sale of the MiSans font files or their components.

---

## Acknowledgements

For the open-source projects and protocol references actually used while adapting each brand, see
[ACKNOWLEDGEMENTS_EN.md](./ACKNOWLEDGEMENTS_EN.md).

---

## License

GPL-3.0-or-later (see [LICENSE](./LICENSE))
