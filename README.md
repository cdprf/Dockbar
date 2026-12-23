# PackageDockBar

A modern, lightweight Windows **AppBar / Dock** utility inspired by classic Windows edge toolbars — built to automatically discover and launch apps installed via **Scoop**, **Chocolatey**, and custom portable toolkits (**NirLauncher / NirSoft**, **Sysinternals**, **PuTTY**, etc.).

![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)
![Platform: Windows 10/11 x64](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6)

## Features

- **Classic Windows AppBar & 4-Edge Docking**:
  - Drag the grip handle (`⋮⋮`) to snap to **Top**, **Bottom**, **Left**, or **Right** screen edges, or drop in the center for **Floating** mode.
  - **Stick (AppBar Mode)** via Win32 `SHAppBarMessage` reserves desktop workspace so maximized windows never overlap the bar.
  - **Always on Top (Topmost)**, **Auto-Hide**, **Lock Position**, **Show/Hide Labels**, **Icon Sizes (18/24/32 px)**, and **Opacity** slider.
- **Smart Package Discovery & Real Icons**:
  - **Scoop** (`%USERPROFILE%\scoop\apps` + `manifest.json` shortcuts/bins)
  - **Chocolatey** (`%ProgramData%\chocolatey\bin` + `lib`)
  - **Custom Tool Folders** (add any portable suite directory like Sysinternals)
  - Extracts and caches real `.exe` and folder icons.
- **Top-Level Buttons & Searchable Sub-Menus**:
  - Single-app packages appear directly as top-level buttons.
  - Multi-tool suites (`NirLauncher`, `Sysinternals`, `PuTTY`, `UniExtract`, `BCU`) automatically become **Folder Sub-Menus** preserving directory hierarchy (`NirSoft`, `x64`, etc.) with built-in live search.
- **Power User Tools**:
  - **`Ctrl+Space`** (or 🔍 button) opens a global **Quick Search** across all packages and sub-tools.
  - Right-click any app to **Launch**, **Run as Administrator**, **Open Folder in Explorer**, **Open in Terminal**, **Pin to Main Bar**, or **Hide**.
  - Live `FileSystemWatcher` auto-refreshes when you install/uninstall packages.
- **Bilingual UI (EN / TR)** + **Microsoft Store (MSIX) Ready** (`asInvoker`, `LocalApplicationData` storage, `msix/AppxManifest.xml` & Store assets included).

## Downloads & Installation

Download from [GitHub Releases](https://github.com/cdprf/package-dock-bar/releases):

- **`PackageDockBar-Setup-v1.0.0.exe`** *(Recommended)* — Bilingual (EN/TR) Windows Installer, **zero prerequisites** (no .NET runtime required).
- **`PackageDockBar-Portable-x64.exe`** — Zero-dependency standalone portable executable.
- **`PackageDockBar.exe`** — Lightweight framework-dependent executable (requires [.NET 7.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/7.0)).

## Build from Source & MSIX Packaging

```powershell
git clone https://github.com/cdprf/package-dock-bar.git
cd package-dock-bar

# Build lightweight EXE, zero-dependency Portable EXE, and Inno Setup installer
.\build-release.ps1

# Optional: Create Microsoft Store MSIX package (requires Windows 10/11 SDK makeappx.exe)
.\build-msix.ps1
```

## License

MIT License — see [LICENSE](LICENSE).
