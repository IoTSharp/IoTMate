# IoTMate 集成切片

## Tomur

IoTMate Core 通过 loopback HTTP 检查 Tomur 的 `/health`、`/api/version`、`/v1/models` 和 `/api/runtime/status`。工作台只把实际成功回执显示为 `ready`。聊天和 embedding 使用 Tomur 的 OpenAI-compatible API，凭据不写入 IoTMate 合同或日志。

默认地址是 `http://127.0.0.1:5137/`，可由 `IOTMATE_TOMUR_URL` 覆盖。Tomur 仍然拥有自己的本地模型资产和 runtime 生命周期。

## Couplet

IoTMate Core 启动独立的 Couplet MCP Server 进程，显式传入 `serve --workspace <path> --database <path>`，发送 MCP `initialize` 和只读 `workspace_status` 请求。IoTMate 不复制 Couplet 的索引、图或 SonnetDB 数据。

可执行文件通过 `IOTMATE_COUPLET_MCP` 配置，工作区和数据库分别使用 `IOTMATE_WORKSPACE`、`IOTMATE_COUPLET_DB`。真实索引新鲜度、C1/C2/C3 门禁和容量状态以 Couplet 返回的 revision、capability 和 diagnostics 为准。

## SonnetDB knowledge base

`KnowledgeIngestionService` 只读取 Markdown 和纯文本，调用 Tomur `/v1/embeddings` 生成本地向量，再生成符合 SonnetDB `sndb rag ingest` 合同的临时 bundle。SonnetDB 负责 Document、FullText、Vector、Hybrid Search、generation 原子发布和恢复续跑。

`IOTMATE_SONNETDB_CLI` 指向 `sndb`，`IOTMATE_SONNETDB_PATH` 指向本地数据库目录。临时 bundle 在 `sndb rag ingest` 返回后删除，结果只保留脱敏 receipt。

PDF、DOC 和 DOCX 在本地摄取前返回 `blocked`，不会生成部分索引。SonnetDB 的文档解析任务见 [issue #481](https://github.com/IoTSharp/SonnetDB/issues/481)。

## GitCandy

GitCandy 通过标准 Git 协议接入。当前 Core 切片执行只读 `status`、`rev-parse HEAD` 和 `remote get-url origin`，并过滤凭据、模型、日志、构建物和常见私钥扩展名。预览结果包含待同步路径、排除路径、本地 revision 和远程地址。

push、fetch、冲突解决和远程 commit 回执进入下一步同步工作流。预览不会改变本地仓库，也不会自动发送网络写入。
