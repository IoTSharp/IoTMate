# IoTMate 交接记录

## 2026-12-29 迁移收口与 SonnetDB 文档解析

- 迁移基线已由提交 8a5b6a0 feat: consolidate online products into IoTMate 合入 IoTMate main，并已回读 origin/main。
- 本轮只处理该基线之后的 IoTMate 增量，未提交 D:\\source\\tibo。
- IoTMate Online API、Workbench 和 WebAssistant 的内部命名、公开路由、来源标头、环境变量和在线 Cookie 已统一到 IoTMate。
- 平台 Cookie 使用 iotmate.platform.session，在线服务 Cookie 使用 iotmate.session。
- Portal 不再解压或解析 DOCX、PDF、Git ZIP 等文档。Portal 保存源文件并调用 SonnetDB Copilot DocumentParsing/RAG。
- 新增 SonnetDbKnowledgeGateway，配置 Platform:SonnetDbUrl、Platform:SonnetDbToken 和 Platform:SonnetDbDocsRoot。
- 迁移后的 IoTMate OnlineApi、Portal、Client 和 Core Release build 通过，核心测试 19/19，Workbench TypeScript 检查和账户测试 10/10 通过。
- 当前未执行生产部署、真实 SonnetDB 服务回读、真实在线账户登录或公开 HTTPS 验收。

## 2026-12-29 平台账户与领域知识切片

- 工作目录：D:\source\IoTMate，分支：main。
- 本轮增加 IoTMate Client、Online 和 Admin 的分工说明。
- Portal 增加 /account/ 和 /admin/ 页面，提供本地账户、sub2api 绑定、默认领域、管理员、审核目录和 SonnetDB RAG 管理。
- Tibo API 增加平台身份校验、账户停用门禁和本地账户登录后的在线会话桥接。桥接使用配置的 Platform:BridgeKey，不传递密码或上游令牌。
- Client 增加工程项目创建、10 种物联网工程类型、行业选择、默认行业、临时行业和领域助手。
- 知识资料按用途、行业、工程类型、可见范围和审核状态管理。Git 资料使用无凭据 HTTPS、完整提交号和 ZIP 快照。资料不会 checkout 或执行。
- 服务端索引使用 SonnetDB.Core 5.3.0，stream 为 iotmate-approved。私有资料在检索前按用户授权转换为 allowed document ID 集合。
- 平台持久目录必须位于静态文件根目录之外。管理员初始配置、在线地址、桥接密钥和模型配置应通过安全部署配置注入。
- 本轮只修改源码和文档，没有提交、生产部署或公开发送。

### 本轮验证

- IoTMate Portal、Client 和 Core Release build PASS，0 warning / 0 error。
- Tibo API Release build PASS，0 warning / 0 error。
- IoTMate.Core.Tests PASS，19/19。
- Portal Native AOT 分析随 Release build PASS。
- Portal Native AOT Windows 发布 PASS，产物大小 35,618,816 bytes，SHA-256 为 e1917ba8ec262239e16b880379f0cfbd3cb6a85ca0f69427bde6f4a6e18ea830。
- Client Native AOT Windows 发布 PASS，产物大小 31,376,896 bytes，SHA-256 为 1e4955b5d8e04e018d5a36b4227f53fb8c9d2c3221c41325d50fb21f8e079811。
- 后台脚本和账户脚本使用 Node 语法检查 PASS。

### 仍需单独验收

- 真实 Platform:OnlineUrl、Platform:BridgeKey、管理员初始化和同域 Cookie 回读。
- 真实 sub2api 登录、双因素、账户停用和线上工作台无感登录。
- 真实 Tomur embedding、模型问答/作图质量、SonnetDB 生产目录容量和检索指标。
- Portal 与 Tibo API 生产部署、Caddy 路由、公开 HTTPS、Linux/macOS 客户端窗口和物联网现场设备。

## 当前状态

- 日期：2026-12-25 Asia/Shanghai
- 工作目录：`D:\source\IoTMate`
- 分支：`main`
- 上一部署提交：`123b3060f0f8fe18819cf6ff06591c2f0054c2c7` (`deploy: publish iotmate portal`)，本次 Logo 修复随后提交并推送到 `origin/main`
- 主 UI：AtomUI on Avalonia，已清理其他桌面 UI 组件叙述和依赖边界
- 官网：`https://iotmate.net/`
- SonnetDB 文档任务：[#481](https://github.com/IoTSharp/SonnetDB/issues/481)

## 本轮已完成

- 新增 IoTMate Core 集成合同和服务
  - Tomur loopback health、version、models、runtime status probe
  - Couplet stdio MCP v1 initialize 和 `workspace_status` probe
  - SonnetDB `sndb rag ingest` 本地文本 bundle builder 和 receipt 读取
  - Git status、revision、remote 和敏感路径排除预览
- 新增 Markdown / plain text 知识库扫描、稳定分块、Tomur `/v1/embeddings` 调用和 SonnetDB RAG bundle
- PDF、DOC、DOCX 在摄取前显式阻断，并指向 SonnetDB #481
- AtomUI/Avalonia 客户端工作台重做，加入运行时检查和 Git 预览按钮
- 官网首页、文档页和下载页全新设计，仍使用 Minimal API、静态 HTML、CSS 和 SVG
- 官网已部署到当前 `sonnet.vip` 同机生产服务器 `43.162.99.166`，门户容器绑定 `127.0.0.1:18090`
- 主机级 Caddy 已新增 `iotmate.net`，`/v1/*` 进入现有 `127.0.0.1:18088` 模型网关，其他路径进入 IoTMate Portal
- 修复官网 Logo 静态文件发布路径，将 `assets/brand/iotmate-mark.svg` 显式纳入 Portal 的 `wwwroot` 发布输出
- 新增 `THIRD_PARTY_NOTICES.md`，登记 AtomUI/Avalonia 许可和传递依赖发布复核要求
- 新增 Core 集成合同、知识库和文档格式回归测试

## 已执行验证

- `dotnet build IoTMate.slnx -c Release --no-restore` PASS，0 warning / 0 error
- `dotnet test tests/IoTMate.Core.Tests/IoTMate.Core.Tests.csproj -c Release --no-restore` PASS，5/5
- `docker build -f deploy/docker/Dockerfile -t iotmate-portal:0.1.0-dev .` PASS，Linux Native AOT image manifest `sha256:33767c7557acbc807c921b041c1d1c33362fdf50e735505dcf74554a525ecf77`
- 生产镜像归档 SHA-256 `04cbab5ff850aac7e1547fbe6c6e909ed02c0e333812e6463421281a74e7be75`，服务器加载后的镜像 ID `sha256:6fec6daa6e077425be70fee03e1ed73203385ec07aaf7e96709e6f7c146e1c32`
- 生产容器 `iotmate-portal-portal-1` running，`http://127.0.0.1:18090/health` 返回 `ok`
- 公开回读：`iotmate.net/`、`/docs/`、`/download/` 为 200，`/health` 为 `ok`，未认证 `/v1/models` 为 401，`sonnet.vip/health` 为 200
- Logo 修复镜像 `iotmate-portal:0.1.1-dev` 已部署，镜像 ID `sha256:0b5500837275e9ade9116cc5fcc4141c2d5e915e75c1c9a1bed5e70660abb656`
- `iotmate.net/assets/brand/iotmate-mark.svg` 公网返回 200，`Content-Type: image/svg+xml`，响应 SHA-256 `a5af5170f904dcaf0f2ee3d4b5cf049f6519d789bc3a8b338854ef67e198c29f`
- Let’s Encrypt 已为 `iotmate.net` 签发证书，Caddy 重启后路由生效
- 真实 Tomur、Couplet、SonnetDB CLI、GitCandy 连接尚未在本轮启动，记录为 NOT_RUN
- Linux/macOS UI、Native AOT 重新发布和真实模型 embedding 质量尚未执行

## 未完成与授权边界

- 当前生产服务器的部署目录为 `/opt/iotmate`，运行清单为 `/opt/iotmate/deployment-manifest.txt`，Caddy 备份保留在 `/opt/healthchecks-runtime/ingress/backups/`
- GitCandy push/fetch 只实现了只读预览入口，真实远程写入仍需要用户在客户端明确触发
- SonnetDB #481 关闭前，PDF/DOC/DOCX 不会被伪装成已向量化
- 本轮未修改 Tomur、Couplet、SonnetDB 或 GitCandy 源码，只创建了 SonnetDB 任务
- Portal 生产镜像：`iotmate-portal:0.1.1-dev`, `linux/amd64`, manifest `sha256:639db261f7d7fc684ffdfa1b1c88f336b7f8c24aef0c631ca9cde4cbb049d838`
- 旧的 `103.120.82.100:22000` 仅为过期香港过渡入口，本轮未使用。实际部署目标是 `43.162.99.166:22`，现已完成容器启动、Caddy 生效和公网回读。

## 2026-12-27 M0/M1 收口与 M2 开始

- 工作目录：`D:\source\IoTMate`，分支：`main`，开始本轮时 `main` 与 `origin/main` 同步。
- 开始本轮时已有 `CHANGELOG.md`、`Directory.Build.props`、`LICENSE`、`README.md`、`README.en.md` 和两个 Portal 页面修改。本轮保留这些并行改动，只增改 IoTMate M0/M1/M2 相关文件。
- M0 已收口。当前源码通过 `dotnet restore`、Release build、核心测试 11/11、Portal/Client 禁止技术栈扫描和 Windows Native AOT 发布。
- M0 的当前原生文件为 `artifacts/m1-aot-client-win-x64/IoTMate.exe`，文件大小 `30,202,368` bytes，最终 SHA-256 为 `bb5213657ff3b06c3a40e8275408e49e9f1eae52f411976da0b4e20c75804ece`。
- 为修复原生启动，客户端覆盖 `InvariantGlobalization=false`。原因是 AtomUI 语言定义启动需要解析 `en-us`，全局 invariant 模式会抛出 `CultureNotFoundException`。
- M1 已实现。新增本地偏好设置、用户本地路径、文件/文件夹选择和授权、窗口内通知、Windows 原生托盘适配器、平台能力矩阵、工作区页面和工具面板操作按钮。
- Linux x64 和 macOS ARM64 客户端普通 RID 构建通过。当前 Windows 主机没有完成 Linux/macOS 真实窗口、托盘和通知运行验收。
- M2 已开始。`WorkspaceService` 提供有界目录浏览、UTF-8 文本读取、哈希保护写入、项目描述文件识别和路径边界检查。`GitWorkspaceDetailsService` 提供 branch、revision、status 和 diff stat 只读回读。核心测试覆盖这些能力。
- 原生 AOT 和普通 win-x64 发布物均能创建名为 `IoTMate` 的窗口。Computer Use 回读了完整无障碍树，确认导航、工作区授权、文件选择、刷新、通知、托盘、退出和右侧工具按钮已真实创建。Computer Use 的输入调用在窗口激活层返回 `failed to activate captured window`，所以按钮点击后的状态变化没有独立回读。普通发布物的截图被捕获为桌面背景，AOT 发布物截图为黑色。这是本机 Computer Use/捕获限制，未据此声称点击验收通过。
- 两个本轮测试客户端进程已按已核对的 PID 清理，当前不应残留 `artifacts/m1-aot-client-win-x64/IoTMate.exe` 或 `artifacts/m1-normal-client-win-x64/IoTMate.exe` 进程。

## M2 continuation

- 本轮没有使用 Computer Use，只执行源码、测试、构建和发布验证。
- `WorkspaceService` 新增了有界 .NET 项目 XML 识别，包括 TargetFramework、PackageReference 和 central package management。XML 使用禁止 DTD、无外部 resolver 和文档大小上限。
- `GitWorkspaceDetailsService` 新增 bounded working-tree diff 和只读 commit preview。preview 不 stage、不 commit、不 push。
- `WorkspaceTaskService` 新增 build、test、`dotnet --info` diagnostic 的 bounded task receipt。任务使用 `ProcessStartInfo.ArgumentList`，不经过 shell，具有超时、取消、进程树清理和有限输出。
- C# Script 当前只返回 `Blocked` receipt。没有安装或猜测 runner，也没有执行脚本。
- 客户端工作区页面新增 Git diff、构建、测试、诊断按钮和任务回执列表。
- 客户端工作区页面现在还包含 hash-protected 文本编辑器、保存按钮、Git diff/commit preview 文本框和 C# Script blocked 状态按钮。保存使用选中文件的原始 SHA-256，检测到外部修改时拒绝覆盖。
- 本轮构建通过，核心测试 16/16。包含编辑器和任务回执的最终 M2 Windows Native AOT 发布通过，隔离输出为 `artifacts/m2-aot-client-win-x64-3/IoTMate.exe`，文件大小 `30,652,416` bytes，SHA-256 为 `12bf316da97ad9f6444523c9db884566edfda61122c5faf06ed2a528ba76b339`。第一次同名输出目录发布返回无输出 exit 1，改用新的隔离目录后成功，未据第一次结果重复覆盖未知产物。

## 2026-12-29 官网与在线工作台合并

- IoTMate `main` 基线 `b50b04ff0fbd9c8d97854f368feb8dd05d25ad50`，工作台 `main` 基线 `36cbec218f818067bdf2e0432dc48600ee8dec17`。生产构建先于源码提交，构建信息中的 SHA 为上述基线。工作台和扩展的后续提交为 `0d30e2f57891918317da6afae5a6509f904995d8`，已回读 `origin/main` 确认一致。门户变更与本条记录一同提交。
- `iotmate.net` 提供公开页面和原工作台，`tibo.pw` 的 HTTP 和 HTTPS 入口返回 308。旧 Windows 安装器和便携包跳转到 IoTMate 下载页。浏览器扩展更新为 1.0.1。原用户需要在新域名重新登录。
- `sonnet.vip` 的用户菜单通过管理接口只更新了原 Tibo 项，回读显示其余设置未变。公开 CSP 已允许新工作台嵌入。未重启 Caddy、原在线 API、数据库或模型网关。
- 门户 Linux amd64 Native AOT 镜像 `iotmate-portal:0.2.0-dev`，生产镜像 ID `sha256:78c23058b282a066c433a9ccf071209acfe8466409fdbef028a0fc6469ee8659`。四个运行时层复用，两个新层通过 SHA-256 核对，已确认运行容器、Compose 和本地镜像的配置 ID 与文件层一致。
- 发布 `iotmate-online-20261229-01`。工作台归档 SHA-256 `c8e74ce06e71ef0a99fdb6930106e258bb8eff6c6a281dd17d9a3d329c424da3`。部署记录 `/opt/iotmate/deployment-manifest.txt`，备份 `/opt/iotmate/backups/online-20261229-01/`，包括菜单、旧 Compose、入口配置和部署记录。回退时还原原菜单 URL 及名称，校验嵌入策略。
- Release 构建零警告、零错误，Core 16/16，页面静态检查、工作台类型检查及账号测试 10/10 通过。回环预演 22/22，公网 34/34，未登录业务入口 401，后台测试路径 404。门户健康正常，工作台 JS 和扩展 ZIP 摘要一致。未执行真实用户登录、图片和付费模型生成、浏览器扩展安装及客户端签名安装验收。
- 已回收预演容器、临时服务及服务器中间文件。本地发布目录保留了 `release.tar`、`online.tar.gz` 和部分中间文件，均未纳入版本控制。桌面产品仍为 IoTMate Client，未发布未签名的桌面安装包。
