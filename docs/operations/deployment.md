# 发布 IoTMate 门户和在线工作台

桌面产品沿用 IoTMate Client。门户、在线工作台及浏览器扩展分别生成发布物。前两者一起验证后切换入口，避免旧版页面引用已下线的下载或会话接口。

## 发布物

1. 从 IoTMate 根目录执行 `docker build -f deploy/docker/Dockerfile -t iotmate-portal:0.2.0-dev .`。本地运行候选镜像，检查首页、文档、下载、扩展、关于、Logo、插画、健康和未知路径 404。核对镜像架构、归档 SHA-256 和 Compose。
2. 在独立的在线工作台项目设置以 `iotmate-online-` 开头的 `TIBO_RELEASE`，检查类型、账号测试，再运行 Vite 构建。构建会跳过原 public 目录。仅打包本次 index.html 实际引用的 JS/CSS、build-info.json、public/themes 下的六个 SVG 和新版扩展 ZIP。使用新的输出目录。不得上传旧桌面包、私有源码、依赖目录或环境文件。
3. 扩展 ZIP 的根目录含 manifest.json、_locales、icons、background.js、i18n.js、options 与 popup 及 sidepanel 的 HTML 和 JS、styles.css、tibo-config.js、weixin-qr.svg、weixin.png 和 LICENSE。版本与下载链接必须一致。修改扩展版本时同步静态页和 Caddy 路径。

## 生产路由

使用 [主机级配置](../../deploy/caddy/iotmate.net.Caddyfile)。[容器网络模板](../../deploy/caddy/iotmate.Caddyfile) 仅适用于已连接相应服务网络且挂载工作台发布目录的容器。生产使用主机级 Caddy，Portal、原工作台 API 入口、原网关分别监听回环 18090、18089、18088。

- 先核对实际服务、Compose、镜像 ID、Caddy 文件与当前公网响应。备份入口、门户 Compose、部署清单和在线静态目录指针。以校验和保护并行变更。
- 工作台按版本解压至独立只读目录，验证内容和权限后切换 current。仅替换主机入口的 tibo.pw 和 iotmate.net 配置段。用正在运行的 Caddy 二进制验证整个候选配置，在回环预演页面、静态文件、跳转和 API 分流。
- 仅更新门户服务。现有工作台 API、数据库和计费服务保持运行。配置文件驱动的 Caddy 2.11 支持 SIGUSR1 重读同一文件，执行后检查 PID、错误日志、站点内容和公开 HTTPS。
- 核对旧域名根路径、深链接、旧安装器与新版扩展，确认 /v1/models 未认证返回 401，后台路径不可访问。真实登录和计费生成单独验收。
- 回滚时先核对当前文件与本次部署记录。若期间其他站点有变更，仅恢复这两个站点。验证后重载 Caddy，恢复旧门户镜像和工作台指针。核对健康、公开入口以及网关容器 ID，不回退业务数据。
