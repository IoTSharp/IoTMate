# ADR 0003 Portal 和 `/v1` 路由

状态 `accepted`

IoTMate exposes one public apex domain, `iotmate.net`. The portal serves static and minimal API content. `/v1/*` is routed at the edge to the existing `sonnet.vip` sub2api upstream on the same server. IoTMate does not create a second billing gateway or redirect API clients to another public host.
