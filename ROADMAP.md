# IoTMate 路线图

状态基线为初始化阶段。计划项不会被写成已实现能力。

## M0 项目和品牌初始化

状态 `in-progress`

- 建立 IoTMate GitHub 公开仓库
- 建立 .NET 10 solution 和 central package management
- 建立 C# 协作约束、架构文档、数据边界和质量门禁
- 建立 `iotmate.net` 官网门户骨架
- 建立 Logo SVG 和无外部字体的官网视觉基线
- 建立 AtomUI/Avalonia 原生客户端切片
- 固定 AtomUI/Avalonia 为唯一桌面 UI 路径并维护许可证清单

验收条件

- `dotnet restore`、`dotnet build`、核心测试通过
- 官网可由 Minimal API 托管
- 官网页面没有 Vue、React、Blazor 或 CDN 依赖
- 客户端使用 AtomUI/Avalonia 的 C# UI，不使用 Vue、React、Blazor 或 Electron
- UI 主依赖有本地 build、publish 和基础交互证据

## M1 原生客户端基础

状态 `planned`

- AtomUI 主窗口、导航、工作区、工具面板和状态栏
- Windows、Linux、macOS 平台运行矩阵
- 文件选择、目录授权、托盘和通知
- 本地配置和用户数据目录
- 客户端普通构建和 Native AOT 发布

## M2 本地工作区和代码工程

状态 `in-progress`

- 工作区打开、文件浏览、读取、写入和哈希保护
- Git status、diff、branch、commit preview
- C#、.NET 和 NuGet 项目识别
- 构建、测试、诊断和任务回执
- C# Script 受限执行入口

## M3 Couplet 代码知识

状态 `in-progress`

- Couplet 本地索引启动和状态读取
- IoTMate Core 已接入 Couplet stdio MCP v1 handshake 和 workspace_status probe
- C# / TypeScript / JavaScript 代码检索
- symbol、relations、dependency path 和 impact analysis
- context pack 接入 Agent
- workspace revision 和索引 revision 回读
- 以 Couplet 当前正确性、恢复和容量门禁作为发布前提

## M4 Tomur 本地 AI

状态 `in-progress`

- Tomur 进程发现、启动、健康检查和版本回读
- IoTMate Core 已接入 Tomur loopback health、version、models、runtime status probe
- `/v1/models`、`/v1/chat/completions` 和 runtime status 接入
- `/v1/embeddings` 已用于本地知识库文本向量生成切片
- 本地模型优先策略
- 远程 `iotmate.net/v1` 模型 fallback
- 本地语音、OCR、TTS 和图像能力适配
- 数据出站提示和用户选择

## M5 Agent 和任务工作流

状态 `planned`

- Microsoft Agent Framework C# 接入
- Function tools、approval、session 和 workflow
- 只读工具自动执行
- 文件、Git、设备写入和网络连接需要审批
- Agent 运行、工具调用、审批和结果写入本地 SonnetDB
- 任务取消、恢复、超时和未知状态

## M6 设备和协议

状态 `planned`

- DeviceProfile 和 ProtocolProfile
- MQTT、HTTP、Modbus TCP、Modbus RTU、CoAP
- 串口和自定义 TCP 协议
- 抓包、回放、CRC、字节序和参数校验
- 设备模拟器和协议测试帧
- IoTEmbedded 设备端协作合同

## M7 HMI 工作台

状态 `planned`

- HmiCraft 工程导入和变量映射
- AtomUI 本地预览
- HMI 页面、报警、趋势和参数界面
- LVGL / BASIC / C 生成物管理
- 设备 profile 到 HMI 的生成流程

## M8 GitCandy 同步和备份

状态 `in-progress`

- GitCandy 账户连接和私有仓库选择
- IoTMate Core 已接入 Git status、revision、remote 和敏感路径排除预览
- 工程初始化、commit preview、push、fetch 和冲突处理
- Git LFS 资源同步
- Release 交付包和 checksums
- 远程 commit 回执和本地同步状态
- 密钥、模型、日志和构建物默认排除

## M9 现场工程能力

状态 `planned`

- SSH、SFTP、VNC、串口、数据库和网络诊断
- SessionDesk 能力参考的安全工具模型
- 连接会话、工具审批和传输队列
- 设备现场报告和恢复记录

## M10 生态和发布

状态 `planned`

- IoTMate NuGet SDK
- Device Pack、Protocol Pack、HMI Pack
- GitCandy 工程模板
- 设备厂商扩展包
- Windows / Linux / macOS 安装和自动更新
- 正式签名、发布清单、回滚和长期支持
