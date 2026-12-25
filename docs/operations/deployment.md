# IoTMate 部署

## Portal container

The portal is a small ASP.NET Core Minimal API host serving static content. A production image should be built from `src/IoTMate.Portal` and published as a self-contained Native AOT Linux binary after the AOT gate passes.

## Edge routing

The intended Caddy shape is:

```text
iotmate.net
    /v1/*  → sub2api:8080
    other  → iotmate-portal:8080
```

The route must be added to the live deployment configuration only after the actual production Compose and Caddy files are read back. The deployment must preserve the existing `sonnet.vip`, `tibo.pw` and other site blocks.

The repository contains a candidate site block at [`deploy/caddy/iotmate.net.Caddyfile`](../../deploy/caddy/iotmate.net.Caddyfile). It is intentionally separate from the sonnet.vip production Caddyfile because the live network name, portal service name and upstream resolution have not been read back in this workspace.

## Required production readback

- pulled target image and digest
- Compose configuration
- Caddy configuration
- portal health response
- `iotmate.net/` title and static assets
- `iotmate.net/download`
- `iotmate.net/docs`
- `iotmate.net/health`
- `iotmate.net/v1/models` authentication behavior
- streaming `/v1/chat/completions`
- no admin route leakage

No production deployment is claimed by this repository initialization.

The local candidate image built in this worktree is `iotmate-portal:0.1.0-dev` for `linux/amd64`. Its local digest and health smoke are recorded in the handoff. Upload, production Compose merge, `caddy validate`, restart, public HTTPS certificate validation and `/v1/*` route verification remain blocked until the production SSH target is reachable.
