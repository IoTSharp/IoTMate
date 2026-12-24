# ADR 0002 原生跨平台 UI

状态 `accepted`

The primary UI uses MewUI because the IoTSharp project documents a lightweight, code-first, Native AOT-oriented cross-platform UI with Windows, Linux/X11 and macOS hosts.

Lumina remains an optional Windows platform layer for Win32 visual effects and WinForms-compatible migration. AntdUI and AtomUI are reference material, not primary dependencies. Avalonia is not used by IoTMate.
