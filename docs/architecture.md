# IoTMate 架构

## 产品分层

```text
IoTMate Client
    ├── AtomUI/Avalonia 原生跨平台 UI
    ├── Agent Framework
    ├── 本地工作区和 Git
    ├── Device / Protocol / HMI tools
    ├── Tomur Local AI adapter
    ├── Couplet Code Intelligence adapter
    ├── GitCandy Sync adapter
    └── SonnetDB.Core local state

iotmate.net
    ├── Portal
    ├── Downloads
    ├── Documentation
    ├── Sync and backup controls
    └── /v1 reverse proxy to sonnet.vip gateway
```

IoTMate Client is the primary engineering environment. The portal does not replace the client and does not receive local project content automatically.

## Layer ownership

| Layer | Owns | Does not own |
|---|---|---|
| IoTMate.Client | native UI, workspace, task UX and local execution | cloud model billing and upstream account routing |
| IoTMate.Contracts | stable DTOs and capability contracts | persistence implementation |
| IoTMate.Core | product policy, sync policy and local orchestration primitives | UI framework details |
| AtomUI / Avalonia | cross-platform desktop controls, themes and native window host | IoTMate domain logic |
| Lumina | Windows visual effects and WinForms-compatible optional layer | Linux/macOS primary UI |
| Tomur | local model assets, local inference and runtime diagnostics | IoT device domain |
| Couplet | code indexing, code graph, retrieval and context packs | general database implementation |
| SonnetDB.Core | embedded storage and index primitives | IoTMate code schema and MCP contracts |
| GitCandy | remote Git repositories, LFS, collaboration and releases | local device control |
| Portal | public content, downloads and sync control | local file access and device operations |

## UI strategy

AtomUI is the primary UI because its current project provides Ant Design controls, theme tokens, desktop controls and cross-platform Avalonia hosts for Windows, Linux and macOS. IoTMate uses C# UI code and does not introduce a Vue, React, Blazor or Electron frontend.

Lumina is kept as a Windows-specific enhancement. Its current project is a WinForms-compatible layer targeting the Windows/native AOT path. It can provide Windows visual effects, dialogs, tray integration and a compatibility route where useful.

AntdUI is a Windows WinForms control library. AtomUI is an Avalonia/Ant Design control system with an LGPL-3.0 boundary. Both remain visual and interaction references, and neither is an IoTMate primary dependency.

## Runtime boundaries

```text
IoTMate Agent
    ├── local Tomur model provider
    ├── remote iotmate.net/v1 provider
    ├── Couplet read-only context tools
    ├── workspace tools
    ├── Git tools
    └── device / protocol tools
```

Agent Framework owns planning, sessions, tools, approvals and workflows. IoTMate owns the permission policy and actual tool implementations. Tomur can expose a local API, but IoTMate keeps the main task and approval boundary in the client.
