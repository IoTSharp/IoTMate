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
