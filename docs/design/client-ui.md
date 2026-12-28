# 客户端 UI 选型

## 当前决策

IoTMate Client 只使用 AtomUI on Avalonia 作为跨平台桌面 UI。客户端采用 C# composition root 和 AtomUI desktop controls，不维护第二套 Windows UI 或 Web UI 组件体系。

官网是独立的 ASP.NET Core Minimal API 静态门户。它不进入桌面客户端，也不把 Web UI 技术带入客户端依赖图。

## AtomUI/Avalonia 边界

- AtomUI 提供桌面控件、主题和设计语言。
- Avalonia 提供跨平台窗口宿主和原生桌面运行环境。
- 客户端通过 `AtomUI.Desktop.Controls.Themes.AntDesign` 和 `AtomUI.Fonts.AlibabaSans` 进入依赖图。
- `THIRD_PARTY_NOTICES.md` 记录 AtomUI LGPL-3.0、Avalonia MIT 和传递依赖的发布要求。
- 不引入其他 UI 组件库、Windows 专用视觉层或 WebView 作为客户端主界面。

## 平台计划

| Platform | UI path | Status |
|---|---|---|
| Windows | AtomUI/Avalonia desktop backend | foundation and Native AOT publish verified, input injection still blocked by local Computer Use activation |
| Linux | AtomUI/Avalonia desktop backend | normal RID build verified, runtime validation pending Linux host |
| macOS | AtomUI/Avalonia desktop backend | normal RID build verified, runtime validation pending macOS host |

Native window, controls, accessibility, IME, DPI, clipboard, dialogs, tray, file associations, touch and high-contrast behavior are separate platform gates. A successful build does not close those gates.

## M1 foundation

The current client surface includes navigation, a workspace view, a tool panel, a status bar, local preference storage, native file and folder pickers, folder authorization persistence, in-window notifications and a Windows native tray adapter. The M2 workspace slice is exposed from the workspace view and keeps directory listing, text reads, hash-protected writes and Git inspection behind the local authorization boundary.
