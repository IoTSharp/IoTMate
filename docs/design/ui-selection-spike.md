# 原生 UI 选型记录

## 当前决策

IoTMate Client 只使用 AtomUI on Avalonia。该决定覆盖 Windows、Linux 和 macOS，不保留第二套 UI 组件候选或 Windows 专用视觉层。

## 选型依据

- C# code-first composition root
- AtomUI desktop controls and theme system
- Avalonia native window host
- Windows、Linux 和 macOS target support
- Native AOT 兼容性门禁
- IME、键盘、DPI、文件对话框和可访问性独立验收
- 依赖版本、许可证、Native AOT/trim 状态和 unavailable behavior 可记录

## 依赖清单

| Package | Version | License | Role |
|---|---:|---|---|
| AtomUI.Desktop.Controls.Themes.AntDesign | 6.3.1 | LGPL-3.0 | desktop controls and theme |
| AtomUI.Fonts.AlibabaSans | 6.3.2 | package license and font provenance notice | bundled typography |
| Avalonia | 12.2.0 | MIT | desktop host |

完整传递依赖和发布要求见 [`THIRD_PARTY_NOTICES.md`](../../THIRD_PARTY_NOTICES.md)。

## 证据字段

```text
package_version
package_hash
normal_build
native_aot_win_x64
linux_build
macos_build
startup_ms
publish_size_bytes
private_bytes_after_start
input_ime
dpi
accessibility
file_dialog
license
known_gaps
decision
```
