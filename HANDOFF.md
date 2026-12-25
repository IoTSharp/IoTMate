# IoTMate 交接记录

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
