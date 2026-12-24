# 官网门户与路由

## Portal role

`https://iotmate.net/` is the public portal. It provides product information, downloads, documentation, device materials, sync controls and backup controls.

The client is the primary engineering environment. The portal does not host the local workspace UI and does not execute local device operations.

## Technology

The portal uses an ASP.NET Core Minimal API host with static HTML, CSS and SVG. It does not use Vue, React, Blazor, a JavaScript bundler or a browser runtime dependency beyond the browser rendering the static portal.

Minimal API and static files are selected because ASP.NET Core Native AOT documentation supports Minimal APIs and static files, while MVC is not the Native AOT path. The portal keeps dynamic endpoints small and source-generation-friendly.

## Routes

```text
/
/download
/docs
/account
/sync
/backups
/health
/api/version
/api/product
/v1/*
```

`/v1/*` is an edge reverse-proxy route to the existing `sonnet.vip` model gateway. It must preserve streaming, authorization, status codes, usage behavior and cancellation. It must not redirect to another public host and must not expose administrative sub2api routes.

## Production topology

```text
Internet
    │
    ▼
https://iotmate.net
    │
    ├── /v1/*  → existing sub2api:8080 upstream
    └── other  → IoTMate Portal
```

The current deployment repository uses Caddy and a `sub2api:8080` service. The actual production route must be checked against the live Compose and Caddy configuration before deployment.
