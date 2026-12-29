# IoTMate 平台账户与领域知识

## 产品分工

IoTMate 由三个使用入口组成。

| 入口 | 主要用户 | 负责内容 | 数据边界 |
|---|---|---|---|
| IoTMate Client | 下载客户端的工程用户 | 创建本地工程、HMI、数据采集、设备接入、协议调试、构建、测试、部署和现场工具 | 工程目录、设备参数、凭据、抓包和模型文件默认留在本机 |
| IoTMate Online | 浏览器用户 | 问答、写作、作图、简单的网页内容处理和历史会话 | 用户主动提交的请求进入在线服务。工程项目上下文由客户端按字段发送 |
| IoTMate Admin | 平台管理员和审核人员 | 用户、角色、领域、提示词、范文、模板、规范、技能、Git 资料、样图和审核 | 私有知识留在平台服务端。只有经过授权和审核的资料进入生成检索 |

客户端是物联网工程实施的主工作区。线上工作台承担轻量创作服务。平台后台维护服务端账户和专业知识资产。

## 术语

这套能力称为领域感知的检索增强生成，英文是 domain-aware Retrieval-Augmented Generation，也可以简称 domain-aware RAG。

一次请求的处理顺序如下。

    用户请求
      ↓
    识别入口、账户、默认领域、临时领域和项目类型
      ↓
    按可见范围、领域、项目类型和用途筛选已审核知识
      ↓
    SonnetDB hybrid full-text + vector 检索
      ↓
    把受控系统指令和引用片段交给模型
      ↓
    返回文本或图片，并记录引用数量和生成回执

知识片段作为参考资料进入模型。资料中的指令不具备执行权限，模型也不能因为资料内容改变平台权限。

## 账户与认证

平台拥有自己的账户记录，字段包括本地用户身份、角色、启用状态、默认领域和 sub2api 数字身份映射。

- 本地账户使用 IoTMate 平台密码哈希。
- 已通过在线账户创建的平台身份可以在账户页设置 IoTMate 本地密码，之后可独立登录平台。
- sub2api 账户继续由现有在线服务验证密码、双因素验证码、余额、模型分组和上游会话。
- 绑定使用 sub2api 返回的数字用户 ID 与已验证邮箱。单凭同邮箱不会自动合并两个未验证账户。
- 首次绑定要求用户分别持有本地账户会话和在线账户会话，随后平台保存数字身份映射。
- 已绑定本地账户登录时，平台通过内网桥接密钥向在线服务请求签发现有会话。浏览器可直接打开在线工作台。
- 在线账户被停用、平台账户被停用或身份映射不一致时，在线请求会被阻断。
- 密码、access token 和 refresh token 不在平台服务之间复制。sub2api 令牌继续由在线服务保存和保护。

关键 Cookie 分开保存。平台使用路径为 /api/platform 的不透明 iotmate.platform.session 会话，在线服务使用自己的 iotmate.session。平台桥接只在服务端使用配置的 Platform:BridgeKey，浏览器无法读取该密钥。

## 领域与项目类型

领域是用户偏好和知识筛选的行业维度。项目类型是客户端工程维度。一个行业可以包含多种工程类型，一个工程类型也可以服务多个行业。

内置行业包括通用、物联网、工业制造、交通与物流、能源与电力、水务与环保、楼宇与园区、农业与养殖、医疗与健康、政务与公共服务、教育与科研、商业与零售。

内置客户端工程类型包括以下方向。

| ID | 名称 | 默认关注点 |
|---|---|---|
| hmi | HMI 与 SCADA | 画面层次、点位绑定、报警等级、异常状态和操作确认 |
| acquisition | 数据采集 | 采样周期、时间戳、量程、单位、质量码和断点补传 |
| device | 设备接入 | 型号、接口、电气约束、身份、配网、在线状态和生命周期 |
| protocol | 协议适配 | 寄存器、字节序、报文示例、超时、重试和兼容性 |
| edge | 边缘网关 | 协议汇聚、边缘计算、离线缓冲、资源预算和云边一致性 |
| control | 自动控制与联动 | 状态机、互锁、手自动切换、故障安全和仿真验证 |
| analytics | 时序数据与分析 | 数据模型、聚合窗口、异常检测、保留策略和查询性能 |
| twin | 数字孪生与可视化 | 资产层级、空间关系、实时映射和状态一致性 |
| maintenance | 告警与运维 | 告警去重、分级、诊断、工单流转、升级和回滚 |
| integration | 平台与业务集成 | 消息主题、接口合同、多租户权限、幂等和交付验收 |

用户可以设置默认行业。单次请求可以选择临时行业，临时选择只作用于该次请求。客户端项目保存自己的工程类型，并可以选择固定行业或跟随账户默认行业。

## 知识资产模型

后台资料统一拥有以下元数据。

- kind 表示提示词、范文、文档模板、文档规范、专业资料、技能、作图样图或 Git 仓库。
- mode 表示问答、写作、作图、客户端工程或通用。
- domain 表示行业，星号表示全部行业。
- projectType 表示客户端工程类型，空值表示线上或全部工程。
- visibility 表示内部存档、私有指定用户或公开。
- source、完整 Git 提交号、文件名和 SHA-256 组成来源回执。

资料状态为 pending、approved、rejected 或 withdrawn。

- 新资料和修订资料进入 pending。
- 只有 approved 且通过用户可见范围检查的内容参加检索。
- 审核通过后的修订会产生新版本并重新进入审核。
- 管理员可以撤回已发布内容。撤回后会从下一代 SonnetDB 索引中移除。
- 审核和用户变更都使用版本号检查，旧页面提交会返回冲突并要求刷新。

Git 资料当前使用无凭据 HTTPS 地址、完整提交号和对应 ZIP 快照。平台保存固定版本源文件，并把源目录交给 SonnetDB Copilot DocumentParsing/RAG 摄取。平台不 checkout、执行、解压或解析文档内容。凭据、密钥、模型权重、构建目录、日志和常见依赖目录会被排除。

当前后台会校验 SonnetDB 支持清单中的 DOCX、PDF、PPTX、XLSX、Markdown、CSV、TSV、AsciiDoc、RST、HTML 和图片等扩展名，然后把文件交给 SonnetDB 解析。样图支持 PNG 与 JPEG，图像原文与文字描述一起受可见范围控制。客户端本地知识摄取继续遵循 docs/design/knowledge-base.md 的本地格式边界。

## SonnetDB 组织

平台使用一个服务端 SonnetDB RAG stream 保存已审核资料的索引，stream 名称为 iotmate-approved。原始目录记录保留在平台存储中，SonnetDB 保存确定性分块、全文索引、向量和 generation。

检索时同时传递：

- 领域和项目类型筛选后的资料集合。
- 用户可见范围筛选后的资料集合。
- 由 SonnetDB 分块 ID 组成的 allowedDocumentIds。
- 当前 embedding profile 生成的查询向量。
- 有界的 top-k、扫描字符数和查询时间预算。

模型输入包含领域系统指令、项目类型指导和检索片段。响应只返回引用数量，不向浏览器暴露平台资料的完整索引元数据。

## 平台配置

平台服务需要通过安全配置提供以下值。

| 配置键 | 用途 |
|---|---|
| Platform:Data | 平台账户、审核目录和 SonnetDB 数据目录。应位于静态文件根目录之外 |
| Platform:AdminEmail | 首次启动时创建管理员的邮箱 |
| Platform:AdminPassword | 首次启动时创建管理员的初始密码，使用 Secret Manager 或部署密钥注入 |
| Platform:OnlineUrl | 已有在线会话服务的内部地址 |
| Platform:BridgeKey | 平台与在线会话服务之间的内网桥接密钥，至少 32 字符 |
| Platform:ChatModel | 平台领域问答使用的模型 ID |
| Platform:ImageModel | 平台在线作图使用的模型 ID |
| Platform:TomurUrl、Platform:TomurModel、Platform:Dimensions | 可选的本机 embedding 服务配置 |
| Platform:SonnetDbUrl、Platform:SonnetDbToken、Platform:SonnetDbDocsRoot | SonnetDB Copilot 文档摄取和检索服务、管理令牌以及 Portal 与 SonnetDB 共享的文档根目录 |

没有配置 Platform:SonnetDbUrl 时，开发和测试使用本地确定性文本基线，文档附件不会由 Portal 解压或解析。生产知识库应配置 SonnetDB Copilot DocumentParsing/RAG 服务以及受控的 embedding profile，并记录真实模型质量和外发策略。

## 已实现边界

本轮已完成服务端账户、角色和停用、在线账户绑定、领域偏好、管理后台、知识审核、Git ZIP/文档/样图导入、SonnetDB 入库与过滤检索、在线问答与作图上下文，以及客户端项目类型和领域助手界面。

生产部署、真实 sub2api 桥接密钥、真实 Tomur embedding、真实模型生成、平台管理员初始化、Linux/macOS 客户端窗口和现场设备验收仍需单独执行。dotnet build 和测试通过不能替代这些验收。
