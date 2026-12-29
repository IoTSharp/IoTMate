# IoTMate

IoTMate 是面向设备、协议、HMI、代码、数据和现场工程的 AI 工程客户端。

```text
代码、设备、协议、HMI 和数据，一处完成。
```

## 产品边界

IoTMate Client 是主战场。它在用户本机完成项目管理、代码理解、设备配置、协议调试、HMI 设计、本地 AI、构建测试和部署。

[iotmate.net](https://iotmate.net/) 提供[在线工作台](https://iotmate.net/workbench)、[客户端与浏览器扩展](https://iotmate.net/download/)和[文档](https://iotmate.net/docs/)。原 Tibo 用户可在新站使用原账号重新登录，继续对话和图片创作。桌面端统一为本仓库的 IoTMate Client，签名安装包待发布。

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
