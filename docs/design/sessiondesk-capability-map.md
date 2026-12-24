# SessionDesk 能力参考

IoTMate can reuse SessionDesk's capability ideas through new contracts and independent implementations. No SessionDesk source, UI code or private implementation is copied into IoTMate.

## Capabilities worth carrying into the roadmap

| SessionDesk capability | IoTMate direction |
|---|---|
| Multi-protocol sessions | Device and protocol sessions with explicit ownership and cancellation |
| SSH and terminal | Field diagnostics with command policy, timeout and approval |
| Telnet and serial | Industrial device commissioning and protocol debugging |
| SFTP and file transfer | Approved remote file transfer with preview and recovery |
| VNC screenshot and input | Remote HMI inspection with high-risk approval |
| Database workbench | Read-only schema and telemetry inspection first |
| Connection manager | Shared session registry with bounded lifetime |
| MCP tool provider | IoTMate tools exposed through Agent Framework and MCP contracts |
| Activity Bar and tool panels | AtomUI/Avalonia workbench information architecture |
| Transfer queue | Resumable artifact and firmware transfer queue |

## Safety boundary

SessionDesk documentation lists many tools, while IoTMate must register capabilities in stages. Read-only inspection can be automatic. Connections, writes, deletes, remote input, SQL mutation, device control and deployment require explicit approval and audit.

## Independent implementation rule

IoTMate will use its own `IoTMate.Device`, `IoTMate.Protocol`, `IoTMate.Git` and `IoTMate.Agent` contracts. SessionDesk is a capability reference and an IoTSharp ecosystem collaborator, not a source-code dependency in the first slice.
