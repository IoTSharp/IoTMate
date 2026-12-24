# 质量门禁

| Gate | Scope | Status |
|---|---|---|
| Q0 | Repository structure and UTF-8 documents | PASS-local |
| Q1 | .NET restore, build and core tests | PASS-local |
| Q2 | Portal static page and health endpoint | partial, browser NOT_RUN |
| Q3 | AtomUI/Avalonia native window on Windows | build PASS, UI smoke NOT_RUN |
| Q4 | Native AOT Windows publish | PASS-local for Portal and AtomUI Client |
| Q5 | Linux and macOS UI builds | planned |
| Q6 | Tomur local model health and chat | planned |
| Q7 | Couplet index and context pack | planned |
| Q8 | GitCandy private repository push/pull | planned |
| Q9 | Device and protocol real hardware | planned |
| Q10 | Production DNS, Caddy, `/v1` route and public readback | planned |

No later gate is marked complete based on an earlier local build. Real model, remote sync, device, installation and production evidence remain separate.
