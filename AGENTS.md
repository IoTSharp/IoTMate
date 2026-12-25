# IoTMate 协作约束

## 产品边界

- IoTMate 是面向设备、协议、HMI、代码、数据和现场工程的本地优先客户端。
- `https://iotmate.net/` 是官网门户、客户端下载、文档、资料托管、同步控制和备份入口。
- IoTMate Client 是主战场，负责本地项目、设备、协议、HMI、Agent、构建、测试和部署。
- `/v1/*` 由部署层映射到现有 `sonnet.vip` 模型网关，不在 IoTMate 中重新实现模型计费或上游账号路由。
- Tomur 是可选本地 AI runtime。IoTMate 不复制 Tomur 源码，也不改变 Tomur 的本地运行时定位。
- Couplet 是可选本地代码知识和上下文引擎。IoTMate 通过稳定合同或 MCP 使用它，不复制其实现。
- GitCandy 是工程 Git 仓库、版本同步和备份后端。IoTMate 通过 Git 协议和明确的同步合同接入，不复制 GitCandy 源码。
- Cordonix 不属于 IoTMate 的依赖、运行时、源码或交付范围。

## 技术选型

- 产品代码使用 C# 和 .NET 10。
- 桌面主 UI 使用 AtomUI on Avalonia，采用 C#、跨平台和 Native AOT 路线。
- 不引入 Vue、React、Blazor、Electron、MAUI 或其他 Web UI 框架作为 IoTMate Client 的主界面。Avalonia 只通过 AtomUI 的桌面包进入主 UI 依赖。
- IoTMate Client 只使用 AtomUI on Avalonia 作为桌面 UI。Windows、Linux 和 macOS 不再引入第二套 UI 组件或平台视觉层。
- AtomUI/Avalonia 的 LGPL-3.0 和 MIT 许可边界必须随发布记录和 `THIRD_PARTY_NOTICES.md` 维护。
- 官网使用 ASP.NET Core Minimal API、静态 HTML、CSS 和 SVG，不使用 Vue 或其他前端框架。
- 生产运行时禁止依赖 PowerShell、Python、Node.js 或 shell 脚本。开发辅助脚本优先使用 C#、dotnet CLI 和 C# Script，并设置明确边界。
- JSON 使用 `System.Text.Json` source generation。需要 AOT 的项目启用 AOT analyzer，禁止压制 IL/AOT 警告。
- NuGet 版本集中管理。每个新增依赖必须记录用途、许可证、Native AOT/trim 状态和不可用行为。

## 本地、云端和数据

- 本地项目、设备凭据、设备连接参数、Tomur 模型、现场抓包和未选择同步的资料留在客户端。
- 云端同步必须由用户显式启用，并提供预览、冲突、哈希和远程 commit 回执。
- 私有资料上传前必须经过排除规则。凭据、密钥、模型权重、日志和构建目录默认排除。
- 本地 SonnetDB 是工程索引、Agent 会话、工具回执和同步状态的本地数据底座。
- GitCandy 远程仓库保存用户确认的工程版本。GitCandy 服务器的数据库、仓库、LFS、SSH host key 和 Data Protection key 需要分别备份。

## 文档与状态

- `README.md` 只描述真实入口和已实现能力。
- `ROADMAP.md` 只描述计划，未实现能力使用 `planned`、`in-progress` 或 `blocked`。
- `CHANGELOG.md` 只记录已完成的行为变化。
- `HANDOFF.md` 记录当前分支、提交、验证、未完成项、授权边界和临时资源。
- 行为、公共合同或阶段边界变更时同步更新 README、ROADMAP、相关设计文档、ADR 和 CHANGELOG。
- 不把文档基线、mock、源码构建、AOT、安装、生产部署和现场验收混为同一项 PASS。

## Git 和验证

- 保留其他仓库和并行工作。只提交 IoTMate 相关文件。
- 提交使用 Conventional Commits。
- 初始化阶段执行 `dotnet build`、`dotnet test` 和 portal 静态检查。Native AOT、真实 Tomur、Couplet、GitCandy、生产 DNS 和官网部署分别记录。
- 生产部署前必须回读实际 Compose、Caddy、镜像、健康状态和公开 URL。结果未知时不重复部署。
