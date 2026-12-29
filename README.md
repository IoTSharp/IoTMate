# IoTMate

IoTMate 是面向设备、协议、HMI、代码、数据和现场工程的 AI 工程客户端。

```text
代码、设备、协议、HMI 和数据，一处完成。
```

## 产品边界

IoTMate 还提供三个清晰分工的入口。下载后的 Client 负责真正的物联网工程实施。Online 负责问答、写作、作图和简单网页业务。Admin 负责平台账户、领域、提示词、范文、文档模板、文档规范、技能、Git 资料、样图和审核。

按领域筛选知识并交给模型生成的能力称为领域感知的检索增强生成（domain-aware RAG）。后台资料通过审核、可见范围、行业领域、项目类型和用途筛选后进入 SonnetDB。客户端项目可以选择 HMI、数据采集、设备接入、协议适配、边缘网关、自动控制、时序分析、数字孪生、告警运维和平台集成等类型。详情见[平台账户与领域知识](docs/design/platform-control.md)。

IoTMate Client 是主战场。它在用户本机完成项目管理、代码理解、设备配置、协议调试、HMI 设计、本地 AI、构建测试和部署。

[iotmate.net](https://iotmate.net/) 提供[在线工作台](https://iotmate.net/workbench)、图片创作、[IoTMate 浏览器助手](https://iotmate.net/extension/)、[客户端](https://iotmate.net/download/)和[文档](https://iotmate.net/docs/)。现有在线账号可在新站重新登录，继续对话和图片创作。浏览器助手把网页或选中文本带入同一工作台，桌面端统一为本仓库的 IoTMate Client，签名安装包待发布。

在线工作台、在线账户与图片 API、IoTMate 浏览器助手和姿势导入工具都已归并到本仓库，分别位于 `apps/IoTMate.Workbench`、`apps/IoTMate.OnlineApi`、`extensions/IoTMate.WebAssistant` 和 `tools/pose-gallery`。这些产品组件不再以 Tibo 仓库作为源码依赖。

本地工程不会自动上传，GitCandy 目前提供同步前的只读预览。`/v1` 通过部署层映射到现有 `sonnet.vip` 模型网关。

## 组件关系

```text
IoTMate Client
    ├── AtomUI/Avalonia 原生跨平台界面
    ├── Microsoft Agent Framework
    ├── Tomur 本地 AI runtime
    ├── Couplet 代码知识引擎
    ├── SonnetDB.Core 本地工程数据
    └── GitCandy 工程同步和备份
```

## 当前初始化状态

当前仓库已经建立 .NET 10 solution、契约库、核心库、AtomUI/Avalonia 客户端骨架、ASP.NET Core Minimal API 门户、官网静态页面、品牌 SVG、协作文档和路线图。

M0 项目初始化已完成。M1 原生客户端基础已接入主窗口、导航、工具面板、状态栏、文件和目录选择、工作区授权、本地配置、通知、Windows 托盘适配器以及 Windows Native AOT 发布。M2 已进入工作区工程切片，当前提供有界目录浏览、hash-protected 文本编辑、.NET/NuGet 项目识别、Git diff 和 commit preview、bounded build/test/diagnostic 任务回执。

Tomur、Couplet、SonnetDB 文本知识库、远程同步、生产部署和 Linux/macOS 真实窗口验收仍按路线图独立记录。真实模型质量、远程写入和现场设备能力不由本地客户端构建推导。

## 项目结构

```text
IoTMate/
├── assets/brand/                 Logo 和品牌源文件
├── deploy/                       Caddy、容器和部署模板
├── docs/                         架构、设计、ADR、运行和生态文档
├── src/
│   ├── IoTMate.Contracts/        跨层稳定合同
│   ├── IoTMate.Core/             产品元数据和本地策略
│   ├── IoTMate.Client/           AtomUI/Avalonia 原生客户端
│   ├── IoTMate.Client.Abstractions/ 平台 UI 合同
│   └── IoTMate.Portal/           Minimal API 和静态官网
├── apps/
│   ├── IoTMate.Workbench/        在线工作台源码
│   └── IoTMate.OnlineApi/        在线账户、会话和图片 API 源码
├── extensions/IoTMate.WebAssistant/ IoTMate 浏览器助手源码
├── tests/IoTMate.Core.Tests/     核心合同测试
├── Directory.Build.props
├── Directory.Packages.props
├── IoTMate.slnx
└── ROADMAP.md
```

## 构建和测试

```text
dotnet restore IoTMate.slnx
dotnet build IoTMate.slnx -c Release --no-restore
dotnet test tests/IoTMate.Core.Tests/IoTMate.Core.Tests.csproj -c Release --no-restore
```

客户端 Native AOT 发布将在 UI 垂直切片通过普通构建后执行：

```text
dotnet publish src/IoTMate.Client/IoTMate.Client.csproj -c Release -r win-x64 -p:IoTMateAot=true
```

官网 Native AOT 发布：

```text
dotnet publish src/IoTMate.Portal/IoTMate.Portal.csproj -c Release -r linux-x64
```

## 文档导航

## 平台入口

- /account/ 用于 IoTMate 账户登录、sub2api 账户绑定和默认行业设置。
- /admin/ 用于管理员账户、领域和知识资产审核。
- /workbench 保持在线轻业务定位。客户端的项目、设备和工程目录操作仍由原生 Client 完成。

- [架构](docs/architecture.md)
- [路线图](ROADMAP.md)
- [桌面 UI 选型](docs/design/client-ui.md)
- [官网和路由](docs/design/portal.md)
- [Tomur 本地 AI](docs/design/tomur-local-ai.md)
- [Couplet 代码知识](docs/design/couplet-code-intelligence.md)
- [集成切片](docs/design/integrations.md)
- [知识库与文档向量化](docs/design/knowledge-base.md)
- [GitCandy 同步](docs/design/gitcandy-sync.md)
- [SessionDesk 能力参考](docs/design/sessiondesk-capability-map.md)
- [开源生态协作](docs/design/open-source-ecosystem.md)
- [数据边界](docs/design/data-boundary.md)
- [Native AOT 门禁](docs/design/native-aot.md)
- [部署说明](docs/operations/deployment.md)
- [质量门禁](docs/quality-gates.md)
- [第三方许可证与 NOTICE](THIRD_PARTY_NOTICES.md)

## 开源许可

本仓库采用 [GNU Lesser General Public License v3.0 only (LGPL-3.0-only)](LICENSE)。第三方依赖和子项目继续遵守各自许可证，详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 和依赖清单。
