# 客户端 UI 选型

## 当前决策

IoTMate Client uses AtomUI on Avalonia as the primary cross-platform desktop UI layer.

The client does not use Vue, React, Blazor or Electron as its primary desktop UI. The project uses a C# composition root and AtomUI controls. Avalonia is the desktop host required by AtomUI, while IoTMate does not build a separate Avalonia application stack outside AtomUI.

## AtomUI integration

AtomUI provides the Ant Design desktop control system and theme tokens used by the IoTMate workbench. The current client uses the AtomUI desktop controls package and a C# composition root.

MewUI remains an IoTSharp-owned alternative and source reference. It is not part of the current client dependency graph.

## AtomUI boundary

AtomUI's official README describes an Ant Design 6 component system for Avalonia desktop applications with Windows, Linux and macOS support, desktop controls, theme tokens, DataGrid, ColorPicker, localization and source generators. The current official README uses the 6.3.1 package family, Avalonia 12.2.0 and an LGPL-3.0 project license.

IoTMate will use a C# composition root first. XAML, design-language resources, optional generators and DevTools require their own validation. IoTMate will not use AtomUI browser or WebView targets as its primary client UI.

## Lumina role

Lumina remains important for the Windows client.

- Mica, Acrylic, Blur and Windows title-bar visual effects
- Windows-native dialogs and tray integration where applicable
- WinForms-compatible migration support for existing IoTSharp tools
- Windows-specific AOT experiments and platform diagnostics

Lumina is not placed in the shared cross-platform core. Its own repository describes LuminaForms as a Windows/WinForms replacement path for `net10.0` and Native AOT.

## AntdUI and AtomUI role

AntdUI is useful as a Windows design and control reference. Its official project targets WinForms and uses pure GDI rendering. It is not a cross-platform UI layer for IoTMate.

AtomUI provides the primary Ant Design controls for the desktop client. Its Avalonia dependency and LGPL-3.0 boundary must be included in dependency and release reviews.

## Lumina role

Lumina remains a Windows-specific enhancement for Mica, Acrylic, Win32 visual effects, dialogs and WinForms compatibility. It is not the shared cross-platform UI layer.

## Platform plan

| Platform | Primary UI path | Status |
|---|---|---|
| Windows | AtomUI/Avalonia desktop backend, optional Lumina enhancement | initial client slice |
| Linux | AtomUI/Avalonia desktop backend | planned |
| macOS | AtomUI/Avalonia desktop backend | planned |

Native window, controls, accessibility, IME, DPI, clipboard, dialogs, tray, file associations, touch and high-contrast behavior are separate platform gates.
