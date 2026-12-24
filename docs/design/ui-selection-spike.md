# 原生 UI 选型 Spike

## Candidate set

| Candidate | Scope | License | Current role |
|---|---|---|---|
| AtomUI | Ant Design desktop control system on Avalonia | LGPL-3.0 | Primary UI selection |
| AwAUI | Pure C# self-drawn cross-platform UI with broad controls and platform services | MIT | Alternative candidate |
| MewUI | Pure C# cross-platform native UI, code-first and Native AOT-oriented | MIT | IoTSharp-owned alternative and reference |
| Lumina.Forms | Windows WinForms-compatible Native AOT layer | MIT | Windows enhancement and compatibility path |
| AntdUI | Ant Design controls for Windows WinForms | Apache-2.0 | Windows visual reference |

## Selection rule

The primary UI must satisfy the following evidence.

- C# code-first usage for IoTMate screens
- Windows Native AOT publish
- Linux and macOS target compilation
- native window and input handling
- IME and keyboard navigation
- DPI scaling
- file dialogs and clipboard
- theme switching
- no Vue, React, Blazor or Electron runtime
- no unreviewed dependency with unclear AOT or license behavior

## Current decision

AtomUI on Avalonia is the primary UI selection by user decision. Its official project documents Ant Design controls, theme tokens and cross-platform Avalonia desktop support. Local restore, build, Native AOT, Linux/macOS and license review remain separate gates. Lumina stays a Windows-specific integration layer. AntdUI, AwAUI and MewUI remain references.

## Spike result fields

The eventual decision must record the following fields in this document.

```text
candidate
package_version
commit_or_package_hash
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
