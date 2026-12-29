# 更新记录

## Unreleased

### Changed

- 完成 IoTMate Online API、Workbench 和 WebAssistant 的产品命名、路由、环境变量和在线 Cookie 迁移，保留 sub2api 数据合同并使用 iotmate.platform.session 与 iotmate.session 分离平台和在线会话。
- 后台资料导入停止在 IoTMate Portal 内解压或解析文档。Portal 保存固定源文件和审核元数据，并通过 SonnetDB Copilot DocumentParsing/RAG 摄取和检索。
- 新增 SonnetDBUrl、SonnetDbToken 和 SonnetDbDocsRoot 配置及 SonnetDB 文档网关。

### Added

- 建立 IoTMate .NET 10 solution、Contracts、Core、AtomUI Client 和 Minimal API Portal 初始切片。
- 建立官网静态门户、下载页、文档入口和 IoTMate Logo SVG。
- 建立产品边界、Native UI、Tomur、Couplet、GitCandy、SessionDesk 和开源生态设计文档。
- 新增 Tomur、Couplet、SonnetDB RAG 和 Git 工作区的 Core 集成切片与回归合同。
- 新增 Markdown/TXT 知识库向量化 bundle，PDF/DOC/DOCX 在 SonnetDB #481 完成前显式阻断。
- 重做 AtomUI/Avalonia 工作台和官网首页、文档页、下载页，并加入第三方许可证与 NOTICE 清单。
- 完成 M0 restore、Release build、核心测试、Portal 静态检查和当前客户端 Native AOT 发布验收。
- 完成 M1 客户端基础，包括本地配置、工作区授权、文件和目录选择、通知、Windows 托盘适配器、平台能力矩阵和 11 个核心回归测试。
- 开始 M2 工作区切片，加入目录浏览、UTF-8 文本读取、哈希保护写入、.NET 项目识别和 Git 只读检查。
- 扩展 M2 工作区切片，加入 .NET/NuGet 元数据识别、bounded Git diff、commit preview、build/test/diagnostic 任务回执和 C# Script blocked 回执。
- 在客户端工作区页面接入 Git diff、构建、测试、诊断和任务回执列表。
- M2 核心回归测试扩展到 16 个，包含真实本地 Git diff 和 commit preview 不产生提交的验证。
- M2 工作区页面加入 hash-protected 文本编辑器、完整 diff 文本框、commit preview 文本框和 C# Script blocked 状态按钮。

### Changed

- 新增 IoTMate 平台账户体系、sub2api 账户绑定和本地登录后的在线会话桥接。
- 新增 /account/ 账户页和 /admin/ 管理后台，支持账户角色、停用、行业领域和审核目录管理。
- 新增提示词、范文、文档模板、文档规范、技能、Git ZIP、DOCX、文本资料和作图样图的审核导入。
- 新增按领域、项目类型、用途和可见范围筛选的 SonnetDB RAG stream，已审核资料才参加在线问答和作图上下文。
- 新增客户端工程项目类型、默认行业、临时行业切换和工程助手入口。
- 账户页支持为已绑定或本地账户设置 IoTMate 本地密码。

- 官网统一为 IoTMate 产品入口，收拢在线对话、图片创作、IoTMate 浏览器助手和本地工程客户端。下载页统一指向 IoTMate Client。
- 将在线工作台、在线账户与图片 API、浏览器助手和姿势导入工具归并到 IoTMate 仓库，后续构建不再依赖 Tibo 源码仓库。
- Caddy 配置将原站入口转到 IoTMate，区分网页会话和外部模型密钥请求。不存在的门户资源返回 404。

- 将 IoTMate 自身的开源许可证从 MIT License 改为 GNU Lesser General Public License v3.0 only（LGPL-3.0-only）。

### Planned

- Tomur 真实本地 runtime、模型和聊天质量验收。
- Couplet 真实 MCP 索引、容量和多客户端验收。
- GitCandy fetch/push、冲突处理和远程 commit 回执。
- SonnetDB #481 PDF/DOC/DOCX 解析与 provenance。
- 设备、协议和 HMI 工作流。
