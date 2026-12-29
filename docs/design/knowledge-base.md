# IoTMate 知识库与文档向量化

本文件描述下载后的 IoTMate Client 如何处理本地工程资料。平台服务端的审核知识、账户、领域筛选和在线 RAG 见平台账户与领域知识设计。

## 客户端格式边界

平台后台只保存管理员提交的固定源文件和审核元数据，然后调用 SonnetDB Copilot DocumentParsing/RAG 处理正文。IoTMate Portal 不解压、不读取 DOCX/XML、不执行仓库内容，也不自行实现第二套文档解析器。后台摄取需要 Portal 与 SonnetDB 共享文档根目录。

## 当前可用路径

```text
Markdown / TXT
    ↓
IoTMate bounded scan
    ↓
deterministic chunks
    ↓
Tomur /v1/embeddings (loopback)
    ↓
SonnetDB RAG bundle
    ↓
Document + FullText + Vector generation
```

每个 chunk 绑定正文 SHA-256、相对路径、偏移和稳定 ID。SonnetDB 的 profile、维度、有限数值和 generation receipt 继续作为最终合同。

## 明确的未完成项

PDF、DOC 和 DOCX 解析没有在 IoTMate 中伪造实现。SonnetDB 当前要求调用方提供文本清单，官方对象 embedding 能力也明确拒绝未解析 PDF。自动解析、页码/段落 provenance、损坏文件恢复和解析依赖评估已在 [SonnetDB #481](https://github.com/IoTSharp/SonnetDB/issues/481) 建任务。

在 #481 完成并取得独立证据前，IoTMate 对这些扩展名返回 `blocked`，旧的 active generation 保持不变。

## 数据边界

- 默认使用 Tomur loopback，本地 embedding 不出站。
- 远程 provider 不由知识库服务默认开启。
- 临时 RAG bundle 在 `sndb` 进程结束后删除。
- 供应商审计、外发策略和 vector profile 由 SonnetDB 合同负责。
