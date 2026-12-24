# 客户端 UI 选型

## 当前决策

IoTMate Client uses MewUI as the initial IoTSharp-owned cross-platform native UI baseline. AwAUI is a valid alternative candidate and receives a local build/publish spike before the first stable client UI contract is frozen.

The client does not use Vue, React, Blazor, Electron or Avalonia as its primary desktop UI. The project is code-first and uses C# controls so the application can keep a small Native AOT-friendly surface.

## Why MewUI

The IoTSharp MewUI repository documents the following direction.

- Native AOT and trimming first
- C# markup instead of XAML
- Windows, Linux/X11 and macOS platform hosts
- small control surface
- explicit AOT-friendly bindings
- platform-specific rendering backends
- no required browser runtime for the primary UI

The current IoTMate skeleton uses the MewUI NuGet package. The source repository is recorded as an optional submodule for source review and coordinated development.

## AwAUI evaluation

AwAUI's official README describes a pure C# self-drawn UI engine with Windows, Linux and macOS desktop backends, Native AOT direction, platform services, controls, DataGrid, charts, source generators and a C# / `.awaui` declarative layer. The NuGet package is MIT-licensed and the current public package is `0.3.16`.

AwAUI is worth evaluating because it has a broader control and desktop-workspace surface than the first MewUI slice. It is also a newer independent dependency, so IoTMate must obtain local restore, normal build, Native AOT publish and basic input/DPI evidence before switching the primary baseline. IoTMate will use only C# components or source-generated markup and will not introduce a Web frontend because AwAUI also exposes a browser target.

The UI spike must compare MewUI and AwAUI on the same sample window.

- cold start
- publish size
- private bytes after startup
- text input and IME
- DPI scaling
- keyboard navigation
- file dialog ownership
- dark theme
- DataGrid rendering
- Windows Native AOT publish
- Linux and macOS compilation path

No benchmark or support claim is made before this spike runs.

## Lumina role

Lumina remains important for the Windows client.

- Mica, Acrylic, Blur and Windows title-bar visual effects
- Windows-native dialogs and tray integration where applicable
- WinForms-compatible migration support for existing IoTSharp tools
- Windows-specific AOT experiments and platform diagnostics

Lumina is not placed in the shared cross-platform core. Its own repository describes LuminaForms as a Windows/WinForms replacement path for `net10.0` and Native AOT.

## AntdUI and AtomUI role

AntdUI is useful as a Windows design and control reference. Its official project targets WinForms and uses pure GDI rendering. It is not a cross-platform UI layer for IoTMate.

AtomUI provides Ant Design controls for Avalonia desktop applications. It is useful for studying design tokens, control grouping and enterprise interaction patterns. Its Avalonia dependency and LGPL-3.0 boundary keep it out of the IoTMate primary dependency graph.

## Platform plan

| Platform | Primary UI path | Status |
|---|---|---|
| Windows | MewUI Win32 backend, optional Lumina enhancement | initial client slice |
| Linux | MewUI X11 backend, Wayland evaluation later | planned |
| macOS | MewUI macOS backend | planned |

Native window, controls, accessibility, IME, DPI, clipboard, dialogs, tray, file associations, touch and high-contrast behavior are separate platform gates.
