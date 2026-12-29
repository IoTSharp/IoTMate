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
    ├── Static portal
    ├── Online workbench (separate release, existing account service)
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
| Tomur | local model assets, local inference and runtime diagnostics | IoT device domain |
| Couplet | code indexing, code graph, retrieval and context packs | general database implementation |
| SonnetDB.Core | embedded storage and index primitives | IoTMate code schema and MCP contracts |
| GitCandy | remote Git repositories, LFS, collaboration and releases | local device control |
| Portal | public content, documentation, downloads and workbench links | local file access and device operations |

## UI strategy

AtomUI on Avalonia is the only desktop UI path. IoTMate uses C# UI code, AtomUI desktop controls and Avalonia native windows across the supported platforms. IoTMate does not introduce a second UI component system or a Vue, React, Blazor or Electron frontend.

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
