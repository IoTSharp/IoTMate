# IoTMate 官网与在线工作台

`iotmate.net` 是产品主域名。官网沿用原 Tibo 在线版的配色、插画与对话入口。桌面工程由 IoTMate Client 处理，使用 AtomUI/Avalonia。原 Tibo Windows 安装器与便携包不作为 IoTMate 发布物。

## 请求归属

| 路径 | 处理方 |
|---|---|
| `/`、`/download/`、`/docs/`、`/extension/`、`/about/` | ASP.NET Core Minimal API 提供静态页面、本地插画和原生浏览器脚本 |
| `/health`、`/api/version`、`/api/product` | IoTMate Portal |
| `/workbench`、`/login`、`/register`、`/reset-password`、嵌入入口 | 独立构建的原在线工作台，由 Caddy 同源托管 |
| `/api/sonnet/*`、`/api/tibo/*` | 现有会话服务与创作 API |
| `GET /api/online/models` | 工作台的会话模型列表 |
| `POST /api/online/chat/completions` | 扩展会话对话，需来源标头 |
| `/v1`、`/v1/*` | 原模型网关，保留密钥认证、流式响应和计费 |

工作台的框架、依赖和账户实现留在原服务。IoTMate 门户没有引入前端框架、外部脚本或第二套桌面 UI。开发机只运行 Portal 时可检查所有公开页面，登录、工作台、扩展包和模型接口还依赖边缘路由。

## 会话与资料

浏览器按域名隔离 Cookie 与本地存储。用户在新域名重新登录，沿用现有服务端账号、会话和生成图片。原域名下的本地偏好、分组及未发送草稿不会跨域复制。首页只在当前标签页的 sessionStorage 暂存用户主动提交的提示词，工作台读取后移除。模式可通过查询参数传入，提示词不进入 URL，生成需在工作台确认。

本地项目和设备凭据保留在客户端。同步与备份须由用户主动开启。门户不代理本地目录或设备操作。
