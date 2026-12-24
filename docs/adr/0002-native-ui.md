# ADR 0002 原生跨平台 UI

状态 `accepted`

The primary UI uses AtomUI on Avalonia because the user selected its Ant Design control system for a richer desktop workbench surface.

Lumina remains an optional Windows platform layer for Win32 visual effects and WinForms-compatible migration. AntdUI remains a Windows control reference. AtomUI is a primary dependency and its LGPL-3.0 license must be included in release and NOTICE reviews.
