# IoTSharp 开源生态协作

## Project roles

| Project | IoTMate relationship |
|---|---|
| IoTMate | Product client and IoT engineering workflows |
| Tomur | Local AI runtime and model assets |
| Couplet | Local code knowledge and context engine |
| GitCandy | Git repository, LFS, collaboration and backup backend |
| SonnetDB | Embedded data and index engine |
| HmiCraft | HMI generation, preview and device-oriented output |
| IoTEmbedded | Embedded C/BASIC runtime, BSP and device-side execution |
| AtomUI / Avalonia | Cross-platform desktop controls and design language |
| MewUI | IoTSharp-owned alternative UI and source reference |
| Lumina | Windows native effects and WinForms-compatible layer |
| SessionDesk | Protocol, session, database and MCP capability reference |

## Reuse policy

IoTMate may use public NuGet packages, stable APIs, Git submodules and documented protocols. It does not copy source from these projects into the IoTMate tree without a separately reviewed license and source attribution decision.

Integration contracts must identify the upstream project, commit or package version, license, data boundary, AOT/trim status and unavailable behavior.

## Closed loop

```text
IoTMate Client
    ↓
Tomur local AI + Couplet code context
    ↓
SonnetDB local engineering state
    ↓
HmiCraft / IoTEmbedded device workflow
    ↓
GitCandy version and backup
```
