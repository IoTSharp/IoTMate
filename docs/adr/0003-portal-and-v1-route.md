# ADR 0003 Portal 和 `/v1` 路由

状态 `accepted`

IoTMate exposes one public apex domain, `iotmate.net`. The portal serves static and minimal API content. `/v1/*` is routed at the edge to the existing `sonnet.vip` sub2api upstream on the same server. IoTMate does not create a second billing gateway or redirect API clients to another public host.

## 域名合并

`tibo.pw` 的 HTTP 与 HTTPS 入口以 308 跳转到 `https://iotmate.net`，保留常规路径和查询。旧版安装器、便携包与旧扩展包改指向新下载或 IoTMate 浏览器助手说明页，避免继续分发过期客户端。

ASP.NET Core 门户负责公开页面。登录和在线工作台由现有服务独立构建，在同一域名提供。网页会话和 IoTMate 浏览器助手使用受限的 `/api/online/` 路径，外部密钥调用继续使用原 `/v1`。现有服务端业务数据原地保留。用户在新域名重新登录，本地工程和设备操作仍由 IoTMate Client 执行。
