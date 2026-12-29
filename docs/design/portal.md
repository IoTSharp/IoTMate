# IoTMate 官网与在线工作台

`iotmate.net` 是产品主域名。官网把在线对话、图片创作、IoTMate 浏览器助手和桌面工程收拢为同一产品入口，延续现有在线工作台的配色、插画与对话入口。桌面工程由 IoTMate Client 处理，使用 AtomUI/Avalonia。旧 Windows 安装器与便携包不作为 IoTMate 发布物。

## 请求归属

门户还提供账户页和平台管理页。账户页负责 IoTMate 账户登录、sub2api 绑定和默认行业设置。管理页负责平台用户、领域、知识资产和审核状态。

| 路径 | 处理方 |
|---|---|
| `/`、`/download/`、`/docs/`、`/extension/`、`/about/` | ASP.NET Core Minimal API 提供静态页面、本地插画和原生浏览器脚本。`/extension/` 是 IoTMate 浏览器助手说明页 |
| `/health`、`/api/version`、`/api/product` | IoTMate Portal |
| `/workbench`、`/login`、`/register`、`/reset-password`、嵌入入口 | 独立构建的原在线工作台，由 Caddy 同源托管 |
| `/api/sonnet/*`、`/api/iotmate/*` | IoTMate Online 会话服务与创作 API |
| `GET /api/online/models` | 工作台的会话模型列表 |
| `POST /api/online/chat/completions` | IoTMate 浏览器助手会话对话，需来源标头 |
| `/v1`、`/v1/*` | 原模型网关，保留密钥认证、流式响应和计费 |

在线工作台源码位于 `apps/IoTMate.Workbench`，账户和生成接口源码位于 `apps/IoTMate.OnlineApi`，浏览器助手源码位于 `extensions/IoTMate.WebAssistant`。IoTMate 门户没有引入前端框架、外部脚本或第二套桌面 UI。开发机只运行 Portal 时可检查所有公开页面，登录、工作台、IoTMate 浏览器助手安装包和模型接口还依赖边缘路由。

## 会话与资料

平台管理 API 由 IoTMate Portal 提供，覆盖本地账户、在线身份绑定、领域偏好、用户角色、知识资料提交和审核。管理后台页面位于 /admin/，账户页位于 /account/。

浏览器按域名隔离 Cookie 与本地存储。用户在新域名重新登录，沿用现有服务端账号、会话和图片创作。原域名下的本地偏好、分组及未发送草稿不会跨域复制。首页只在当前标签页的 sessionStorage 暂存用户主动提交的提示词，工作台读取后移除。模式可通过查询参数传入，提示词不进入 URL，生成需在工作台确认。IoTMate 浏览器助手只在用户主动总结或提问时发送网页内容。

本地项目和设备凭据保留在客户端。同步与备份须由用户主动开启。门户不代理本地目录或设备操作。

客户端可以把项目类型、行业领域和用户主动输入的需求发送给平台助手。客户端不会因为选择领域而自动上传工程目录。线上工作台可使用用户默认行业和一次性领域选择，工程项目字段由客户端承担。
