# IoTMate 交接记录

## 当前状态

- 日期：2026-12-25 Asia/Shanghai
- 工作目录：`D:\source\IoTMate`
- Git 状态：`main` 与 `origin/main` 已同步，工作树 clean
- GitHub 公开仓库：`https://github.com/IoTSharp/IoTMate`
- AtomUI 基础提交：`cd2574c9483fab39b5d8c5bc16d7597da1876f59` `feat(client): adopt AtomUI desktop foundation`
- 初始基线：`b13b4ef7ff34c9a82702d5a4e5c45b06adbe8091`
- 产品名称：IoTMate
- 官网：`https://iotmate.net/`
- 主 UI：AtomUI on Avalonia
- Windows 增强：Lumina 可选
- 本地 AI：Tomur 适配计划
- 代码知识：Couplet 适配计划
- 工程同步：GitCandy 适配计划

## 已完成

- 读取并确认项目目标、Tibo、Tomur、Couplet、GitCandy、Lumina、MewUI、HmiCraft、AtomUI 和 sonnet.vip 的边界资料。
- 创建 IoTMate 初始目录和 .NET solution 文件。
- 创建 Contracts、Core、AtomUI Client、Portal 和 Core.Tests 初始项目。
- 创建项目协作约束、路线图、架构和生态规划文件。
- 创建官网 Logo 和静态门户设计初稿。
- 普通 Release 构建通过，`0` warning / `0` error。
- 核心测试通过，`2/2`。
- Portal Windows x64 Native AOT publish 通过。
- AtomUI/Avalonia Client Windows x64 Native AOT publish 通过，输出目录为 `artifacts/client-atomui-win-x64`。
- AOT 首次失败原因已确认是 Cordonix 进程环境缺少 `OS=Windows_NT`，补齐后通过。

## 未完成

- AtomUI Client 的 Linux/macOS UI 编译和 Native AOT publish 尚未执行。
- 官网生产部署尚未执行。当前 sonnet.vip Caddy/Compose 需要在目标服务器上回读后再增加 `iotmate.net` 路由。
- `iotmate.net/v1/*` 到 `sub2api:8080` 的生产路由尚未验证。
- Tomur、Couplet 和 GitCandy 尚未接入代码。
- 商标、域名以外的包名和应用商店名称尚未完成清查。

## 下一顺序

1. 完成 AtomUI/Avalonia 窗口 smoke、输入、DPI 和 Linux/macOS UI 门禁。
2. 取得服务器目标和凭据后，部署官网并回读公开健康状态。
3. 接入 Tomur、Couplet 和 GitCandy 的第一个本地垂直切片。
