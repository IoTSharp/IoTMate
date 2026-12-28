# 质量门禁

| Gate | Scope | Status |
|---|---|---|
| Q0 | Repository structure and UTF-8 documents | PASS-local |
| Q1 | .NET restore, build and core tests | PASS-local, 16/16 |
| Q2 | Portal static page and health endpoint | PASS-local, public browser evidence is historical |
| Q3 | AtomUI/Avalonia native window on Windows | startup and accessibility tree PASS-local, input injection blocked by Computer Use activation |
| Q4 | Native AOT Windows publish | PASS-local for current AtomUI Client |
| Q5 | Linux and macOS UI builds | normal RID build PASS-local, runtime smoke planned |
| Q6 | Tomur local model health and chat | planned |
| Q7 | Couplet index and context pack | planned |
| Q8 | GitCandy private repository push/pull | planned |
| Q9 | Device and protocol real hardware | planned |
| Q10 | Production DNS, Caddy, `/v1` route and public readback | planned |

No later gate is marked complete based on an earlier local build. Real model, remote sync, device, installation and production evidence remain separate.
