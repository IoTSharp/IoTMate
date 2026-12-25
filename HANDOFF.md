# IoTMate 交接记录

## 当前状态

- 日期：2026-12-25 Asia/Shanghai
- 工作目录：`D:\source\IoTMate`
- 分支：`main`
- 当前 HEAD：`524fa870d0c7fa97e4576e85eb598902c4699df9` (`feat: ship AtomUI portal and integration slice`，已推送 `origin/main`)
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
- 新增 `THIRD_PARTY_NOTICES.md`，登记 AtomUI/Avalonia 许可和传递依赖发布复核要求
- 新增 Core 集成合同、知识库和文档格式回归测试

## 已执行验证

- `dotnet build IoTMate.slnx -c Release --no-restore` PASS，0 warning / 0 error
- `dotnet test tests/IoTMate.Core.Tests/IoTMate.Core.Tests.csproj -c Release --no-restore` PASS，5/5
- `docker build -f deploy/docker/Dockerfile -t iotmate-portal:0.1.0-dev .` PASS，Linux Native AOT image manifest `sha256:33767c7557acbc807c921b041c1d1c33362fdf50e735505dcf74554a525ecf77`
- 真实 Tomur、Couplet、SonnetDB CLI、GitCandy 连接尚未在本轮启动，记录为 NOT_RUN
- 官网生产部署尚未执行
- `iotmate.net/v1/*` 到 `sonnet.vip` 内部网关的生产路由尚未验证
- Linux/macOS UI、Native AOT 重新发布和真实模型 embedding 质量尚未执行

## 未完成与授权边界

- 需要在目标服务器读取实际 Compose、Caddy、镜像、健康状态和公开 URL 后，才能部署官网和添加 `iotmate.net` 路由
- GitCandy push/fetch 只实现了只读预览入口，真实远程写入仍需要用户在客户端明确触发
- SonnetDB #481 关闭前，PDF/DOC/DOCX 不会被伪装成已向量化
- 本轮未修改 Tomur、Couplet、SonnetDB 或 GitCandy 源码，只创建了 SonnetDB 任务
- IoTMate 当前工作树包含本轮未提交改动。并行 AtomUI 提交已保留，未执行 reset、clean 或覆盖恢复。
- Portal 候选镜像：`iotmate-portal:0.1.0-dev`, `linux/amd64`, manifest `sha256:33767c7557acbc807c921b041c1d1c33362fdf50e735505dcf74554a525ecf77`
- 生产阻碍：只读 SSH 到已知 sonnet.vip 目标 `103.120.82.100:22000` 仍在握手阶段超时，自动代理尝试也未完成连接。公开 `https://iotmate.net/` 回读分别遇到连接失败和 TLS 安全通道错误。无法读取 live Compose/Caddy，未执行上传、切换或重启，也未绕过该阻碍。
