namespace IoTMate.OnlineApi.Services;

/// <summary>
/// Versioned, read-only catalog for the models, agents and capabilities surfaced
/// by IoTMate Studio. Availability and evidence refer to the upstream release.
/// Integration describes how IoTMate presents the entry.
/// </summary>
public static class StudioCatalog
{
    public const string Version = "2026-12-10";

    public static IReadOnlyList<StudioCatalogItem> Items { get; } =
    [
        BuiltIn("iotmate-chat", "IoTMate 对话", "IoTMate", "文字对话、SSE 流式输出和会话持久化。", ["chat", "streaming", "conversation"], "built_in"),
        BuiltIn("iotmate-image", "IoTMate 图片生成", "IoTMate", "图片生成、编辑、图片资产保存和姿势参考。", ["image_generation", "image_editing", "pose_reference"], "built_in"),
        BuiltIn("iotmate-image-tool", "图片工具调用", "IoTMate Online API", "JSON 对话 API 可调用 generate_image 工具并回写当前会话。", ["tool_calling", "image_generation"], "built_in"),
        BuiltIn("iotmate-translate-text", "文本翻译", "IoTMate Studio", "将翻译模板填入会话，由当前选定的对话模型处理粘贴的文本。", ["translation", "prompt_template"], "built_in"),
        BuiltIn("iotmate-extract-text", "文本结构化提取", "IoTMate Studio", "由当前选定的对话模型根据模板从粘贴文本中提取 JSON 字段与来源句。", ["structured_data", "extraction", "prompt_template"], "built_in"),
        BuiltIn("iotmate-classify-text", "候选分类", "IoTMate Studio", "由当前选定的对话模型根据模板按给定候选分类。", ["classification", "decision", "prompt_template"], "built_in"),
        BuiltIn("iotmate-browser-summary", "浏览器页面摘要", "IoTMate 浏览器助手", "通过 IoTMate 浏览器助手总结和讨论当前页面。", ["browser", "summarization", "page_context"], "built_in"),
        BuiltIn("iotmate-local-workspace", "本地工作区", "IoTMate Client", "在 Windows 桌面客户端读取和写入项目文件，并确认执行受支持的命令。", ["workspace", "file_read", "file_write", "command_execution"], "built_in"),
        BuiltIn("iotmate-prompt-library", "提示词库", "IoTMate", "写作和图片提示词的分类、检索与复用。", ["prompt_library", "search"], "built_in"),
        BuiltIn("iotmate-pose-library", "姿势库", "IoTMate", "图片姿势参考、筛选和会话内使用。", ["image_reference", "pose_library"], "built_in"),

        ApiModel("plamo-3-translate-8b", "PLaMo 3 Translate 8B API", "Preferred Networks", "通过 PFN 托管的 API 使用 8B 翻译模型。", ["translation"], "PFN API 条款", "https://ai.watch.impress.co.jp/docs/news/2162782.html"),
        ApiModel("ernie-5.5-flash-preview", "ERNIE 5.5 Flash Preview", "Baidu", "百度千帆提供的预览模型，面向长上下文中文、代码和 Agent 工作流。", ["chat", "coding", "long_context"], "千帆 API 条款", "https://ernie.baidu.com/release/ernie-5-5-flash-preview/", "preview"),
        ApiModel("amazon-ergo", "Amazon Ergo · Bedrock", "Amazon FMR", "Amazon Bedrock 提供的长上下文模型，面向代码和复杂任务。", ["chat", "coding", "long_context"], "Amazon Bedrock 条款", "https://www.aboutamazon.com/amazon-ergo"),
        ApiModel("gpt-6-sol-luna", "GPT-6 Sol / Luna", "OpenAI", "面向通用工作与高频任务的 GPT-6 系列模型。", ["chat", "coding", "tool_calling"], "OpenAI API 条款", "https://openai.com/index/introducing-gpt-6-sol-and-luna/"),
        ApiModel("gpt-6.1-sol", "GPT-6.1 Sol", "OpenAI", "面向代码、知识工作和工具调用的通用模型。", ["chat", "coding", "tool_calling"], "OpenAI API 条款", "https://openai.com/index/introducing-gpt-6-1-sol/"),
        ApiModel("claude-opus-5.5", "Claude Opus 5.5", "Anthropic", "面向复杂推理、代码和长周期任务。", ["chat", "reasoning", "coding", "long_context"], "Anthropic API 条款", "https://www.anthropic.com/claude-opus-5-5"),
        ApiModel("claude-sonnet-5.5", "Claude Sonnet 5.5", "Anthropic", "面向通用任务、代码和长上下文文档。", ["chat", "coding", "long_context"], "Anthropic API 条款", "https://www.anthropic.com/claude-sonnet-5-5"),
        ApiModel("gemini-4-argon", "Gemini 4 Argon", "Google", "用于长过程代码和多模态工具调用。", ["chat", "coding", "multimodal", "tool_calling"], "Gemini API 条款", "https://blog.google/innovation-and-ai/models-and-research/gemini-models/gemini-4-argon/"),
        ApiModel("gemini-4-carbon", "Gemini 4 Carbon", "Google", "用于复杂推理、长上下文分析和编码。", ["chat", "reasoning", "coding", "long_context"], "Gemini API 条款", "https://blog.google/innovation-and-ai/models-and-research/gemini-models/gemini-4-carbon-now-available/"),
        ApiModel("gemini-4-hydrogen", "Gemini 4 Hydrogen", "Google", "面向快速代码迭代、长上下文和工具调用的模型。", ["chat", "coding", "long_context", "tool_calling"], "Gemini API 条款", "https://blog.google/innovation-and-ai/models-and-research/gemini-models/introducing-gemini-4-hydrogen/"),
        ApiModel("gemini-decision-1", "Gemini Decision 1", "Google", "面向是非题、候选选择和有序评分的多模态决策 API。", ["decision", "classification", "multimodal"], "Gemini API 条款", "https://blog.google/innovation-and-ai/technology/developers-tools/gemini-decisions-api/"),
        ApiModel("gemini-omni-1.2-flash", "Gemini Omni 1.2 Flash", "Google", "支持视频生成和编辑的 Gemini Omni 系列模型。", ["video_generation", "video_editing", "multimodal"], "Gemini API 条款", "https://blog.google/innovation-and-ai/technology/developers-tools/introducing-gemini-omni-1-2-flash/"),
        ApiModel("cohere-embed-5", "Cohere Embed 5", "Cohere", "多语言、多模态嵌入模型，适合长文档检索。", ["embeddings", "multimodal", "retrieval"], "Cohere API 条款", "https://cohere.com/blog/embed-5"),
        ApiModel("longcat-2.5", "LongCat-2.5", "Meituan", "美团发布的长上下文多模态 MoE。", ["chat", "multimodal", "long_context", "tool_calling"], "LongCat API 条款", "https://www.longcatai.org/news/longcat-2-5"),
        ApiModel("muse-ember", "Muse Ember", "Meta", "面向低成本工具调用、提取和路由的模型。", ["chat", "extraction", "tool_calling", "long_context"], "Meta API 条款", "https://research.meta.ai/blog/muse-ember"),
        ApiModel("mistral-large-4", "Mistral Large 4 API", "Mistral AI", "支持图文输入的长上下文通用模型，由 Mistral 托管。", ["chat", "vision", "coding", "long_context"], "Mistral API 条款", "https://docs.mistral.ai/models/mistral-large-4-0"),
        MarketplaceModel("gpt-6.2-copilot", "GPT-6.2 Astra / Sol · GitHub Copilot", "OpenAI / GitHub", "GitHub Copilot 已发布的 GPT-6.2 系列，适用套餐和用量以 GitHub 公告为准。", ["chat", "coding", "code_review"], "product_available", "GitHub Copilot 条款", "https://github.blog/changelog/2026-11-17-openais-gpt-6-2-astra-and-gpt-6-2-sol-now-available/", "online"),
        MarketplaceModel("mai-code-2", "MAI Code 2 / Flash · GitHub Copilot", "Microsoft / GitHub", "在 GitHub Copilot 提供的编码模型和轻量版本。", ["coding", "code_review", "tool_calling"], "product_available", "GitHub Copilot 条款", "https://github.blog/changelog/2026-11-17-mai-code-2-and-mai-code-2-flash-in-github-copilot/", "online"),
        MarketplaceModel("glm-5.4", "GLM-5.4 · Coding Plan", "Z.ai", "简报记录为 Coding Plan 用户提供的长上下文多模态模型。", ["coding", "tool_calling", "multimodal", "long_context"], "product_available", "Z.ai Coding Plan 条款", "https://z.ai", "online"),

        Online("tokedex", "Tokedex", "Artificial Analysis", "自托管的多供应商路由网关，提供预算、重试和故障转移。", ["model_routing", "budget", "fallback", "tracing"], "open_source", "MIT", "https://github.com/ArtificialAnalysis/tokedex", "local"),
        Online("firecrawl", "Firecrawl", "Firecrawl", "为 Agent 提供搜索、抓取和结构化网页内容。", ["web_search", "web_crawl", "structured_data"], "open_source", "AGPL-3.0", "https://github.com/firecrawl/firecrawl", "online"),
        Online("chrome-devtools-mcp", "Chrome DevTools MCP", "Chrome DevTools", "本地运行的 MCP 工具，让编码 Agent 读取浏览器页面、网络、性能和调试信息。", ["browser", "devtools", "network_inspection"], "open_source", "Apache-2.0", "https://github.com/ChromeDevTools/chrome-devtools-mcp", "local"),
        Online("opencli", "OpenCLI", "OpenCLI", "把浏览器交互包装成可调用的 CLI 接口。", ["browser", "automation", "cli"], "open_source", "See upstream repository", "https://github.com/jackwener/OpenCLI", "local"),
        Online("openui", "OpenUI", "thesysdev", "模型驱动的可交互 UI 生成规范和工具链。", ["generative_ui", "interactive_ui", "streaming_ui"], "open_source", "See upstream repository", "https://github.com/thesysdev/openui", "local"),
        Online("stitch-skills", "Stitch Skills", "Google Labs", "把 Stitch MCP 能力封装为可移植的 Agent Skills。", ["design", "generative_ui", "mcp"], "open_source", "See upstream repository", "https://github.com/google-labs-code/stitch-skills", "online"),
        Online("n8n-nod", "Nod", "n8n", "本地运行的个人 Agent，执行网页任务并在关键动作前请求确认。", ["personal_agent", "browser", "human_in_the_loop"], "open_source", "See upstream repository", "https://github.com/n8n-io/nod", "local"),
        Online("autoclip", "AutoClip", "AutoClip", "本地优先的视频转短视频、字幕、封面、文案和 MCP 服务。", ["video", "subtitles", "content_repurposing", "mcp"], "open_source", "See upstream repository", "https://github.com/zhouxiaoka/autoclip", "local"),
        Online("diagram-design", "Diagram Design", "cathrynlavery", "面向多个编码 Agent 的编辑式图表设计技能。", ["diagrams", "svg", "html"], "open_source", "See upstream repository", "https://github.com/cathrynlavery/diagram-design", "local"),
        Online("magnitude", "Magnitude", "Magnitude", "按 GPU、系统内存、SSD 和 CPU 分层调度本地模型。", ["local_inference", "resource_scheduling", "quantization"], "open_source", "See upstream repository", "https://github.com/magnitudedev/magnitude", "local"),
        Online("superpowers", "Superpowers", "obra", "Agent 技能包和软件开发方法论。", ["agent_skills", "software_development"], "open_source", "See upstream repository", "https://github.com/obra/superpowers", "local"),
        Online("cli-anything", "CLI-Anything", "HKUDS", "将应用包装为 CLI 和 Agent 工具的生成式工具链。", ["cli", "tool_generation", "agent"], "open_source", "See upstream repository", "https://github.com/HKUDS/CLI-Anything", "local"),
        Online("llama-cpp", "llama.cpp", "ggml-org", "用于下载后在本地运行开源模型的推理引擎。", ["local_inference", "gguf", "model_serving"], "open_source", "See upstream repository", "https://huggingface.co/blog/ggml-org/llama-cpp-v1", "local"),
        Online("cuga-voice-agent", "CUGA 语音 Agent", "IBM Research", "用多语言检索提供带来源的语音回答，可配合云端或本地语音模型。", ["voice_agent", "rag", "multilingual"], "author_eval", "See upstream terms", "https://huggingface.co/blog/ibm-research/an-indic-voice-agent-with-cuga", "preview"),
        Online("copilot-fusion", "GitHub Copilot Fusion", "GitHub", "根据任务自动编排单模型、级联或多模型评审的 Copilot 功能。", ["model_routing", "coding", "multi_agent"], "product_available", "GitHub Copilot 条款", "https://github.blog/changelog/2026-11-17-github-copilot-fusion-updates-more-availability-benchmarks-and-models/", "online"),
        Provider("hf-inference-providers", "Hugging Face Inference Providers", "Hugging Face", "通过统一入口访问模型供应商。", ["model_routing", "provider_catalog", "inference"], "published_api", "Hugging Face 条款", "https://huggingface.co/docs/inference-providers"),
        Provider("openrouter", "OpenRouter", "OpenRouter", "统一多供应商模型 API 和路由入口。", ["model_routing", "provider_catalog", "fallback"], "published_api", "OpenRouter 条款", "https://openrouter.ai/docs"),
        BuiltIn("iotmate-provider", "IoTMate 模型网关", "IoTMate", "iotmate.net 的默认在线模型入口，使用账户会话和统一模型目录。", ["chat", "image_generation", "provider"], "built_in"),
        Provider("deepseek-provider", "DeepSeek Provider", "DeepSeek", "可在 IoTMate 浏览器助手中配置的 DeepSeek 模型入口。", ["chat", "coding", "provider"], "configured", "DeepSeek API 条款", "https://www.deepseek.com"),
        Provider("openai-provider", "OpenAI Provider", "OpenAI", "可在 IoTMate 浏览器助手中配置的 OpenAI 模型入口。", ["chat", "image_generation", "tool_calling", "provider"], "configured", "OpenAI API 条款", "https://platform.openai.com/docs"),
        Provider("gemini-provider", "Gemini Provider", "Google", "可在 IoTMate 浏览器助手中配置的 Gemini 模型入口。", ["chat", "multimodal", "provider"], "configured", "Gemini API 条款", "https://ai.google.dev"),
        Provider("anthropic-provider", "Anthropic Provider", "Anthropic", "可在 IoTMate 浏览器助手中配置的 Anthropic 模型入口。", ["chat", "reasoning", "provider"], "configured", "Anthropic API 条款", "https://docs.anthropic.com"),

        Local("specter3", "SPECTER3", "Ai2", "科研与专利检索嵌入模型，支持整篇论文和证据召回。", ["embeddings", "research_search", "rag", "patent_search"], "open_weight", "See model card", "https://huggingface.co/blog/allenai/specter3"),
        Local("plamo-3-translate-weights", "PLaMo 3 Translate · 开放权重", "Preferred Networks", "上游提供 0.8B、2B、8B 和 31B 翻译模型权重。", ["translation", "local_inference"], "open_weight", "PLaMo Community License", "https://huggingface.co/collections/pfnet/plamo-3-translate"),
        Local("amazon-ergo-weights", "Amazon Ergo · 开放权重", "Amazon FMR", "代码与长上下文模型的自托管权重，部署需要服务器级计算资源。", ["coding", "long_context", "local_inference"], "open_weight", "Amazon 定制许可", "https://huggingface.co/Amazon-FMR/Ergo"),
        Local("ernie-5.5-flash-base", "ERNIE 5.5 Flash Base", "Baidu", "支持长上下文的基础权重，用于自托管与微调。", ["long_context", "fine_tuning", "local_inference"], "open_weight", "百度定制许可", "https://huggingface.co/baidu/ERNIE-5.5-Flash-Base"),
        Local("mistral-large-4-weights", "Mistral Large 4 · 开放权重", "Mistral AI", "用于自托管的长上下文图文模型。", ["chat", "vision", "long_context"], "open_weight", "Mistral Ecosystem Open-Weight License", "https://mistral.ai/news/mistral-large-4-oss/"),
        Local("minimax-h3-image", "MiniMax H3-Image", "MiniMax", "支持文本生图、参考图生成和图像编辑的开放权重图像模型。", ["image_generation", "image_editing", "image_reference"], "open_weight", "参见上游模型许可", "https://www.minimax.io/blog/minimax-h3-image"),
        Local("falcon-ocr-arabic", "Falcon-OCR-Arabic", "TII", "面向阿拉伯语文档的文字识别模型。", ["ocr", "document_parsing"], "open_weight", "参见上游模型许可", "https://huggingface.co/blog/tiiuae/falcon-ocr-arabic"),
        Local("lfm3", "Liquid LFM3", "Liquid AI", "包括面向文本、视觉、音频和闭集决策的小型模型。", ["chat", "vision", "audio", "decision", "tool_calling"], "open_weight", "参见上游模型许可", "https://www.liquid.ai/blog/lfm3"),
        Local("granite-switch-4.1", "Granite Switch 4.1 / 4.1.1", "IBM", "提供对话、决策与语音适配器的开放权重模型系列。", ["chat", "decision", "speech"], "open_weight", "Apache-2.0", "https://huggingface.co/blog/ibm-granite/granite-switch-4-1-1"),
        Local("granite-timeseries-ttm", "Granite Time-Series TTM", "IBM", "可在 CPU 部署的时间序列预测模型，可用于流式预测和异常检测。", ["forecasting", "anomaly_detection", "time_series"], "open_weight", "参见上游模型许可", "https://huggingface.co/ibm-granite/granite-timeseries-ttm-r1"),
        Local("maya2-native", "Maya2 Native", "Maya Research", "多语言语音生成模型，覆盖多种印度语言和英语。", ["speech", "tts", "multilingual"], "open_weight", "参见上游模型许可", "https://huggingface.co/blog/maya-research/maya2-native"),
        Local("phonon-tts", "Phonon TTS", "Phonon", "端侧小型语音合成模型。英语版采用 Apache-2.0，多语言版采用非商业许可。", ["speech", "tts", "edge_inference"], "open_weight", "按模型版本区分", "https://huggingface.co/blog/phonon-tts"),
        Local("molmoweb-2", "MolmoWeb 2", "Ai2", "视觉网页 Agent，开放模型权重、数据、训练代码和评测流程。", ["browser_agent", "vision", "web_automation"], "open_weight", "See model card", "https://allenai.org/blog/molmoweb2"),
        Local("granite-docling-v2", "Granite Docling V2", "IBM", "把页面转换为带布局和类型信息的 Markdown、HTML 或 JSON。", ["document_parsing", "ocr", "layout", "rag"], "open_weight", "Apache-2.0", "https://huggingface.co/blog/ibm-granite/granite-docling-v2-compact-vision-language-models"),
        Local("t-decision-1", "T-Decision-1", "T-Tech", "对候选答案做 Choice、Yes/No 或评分，适合分流和策略执行。", ["decision", "classification", "reranking"], "open_weight", "Apache-2.0", "https://huggingface.co/blog/t-tech/t-decision-1"),
        Local("minicpm5-15b-a2.5b", "MiniCPM5-15B-A2.5B", "OpenBMB", "低激活参数 MoE 推理模型，面向低成本本地推理。", ["chat", "reasoning", "local_inference"], "open_weight", "See model card", "https://huggingface.co/openbmb/MiniCPM5-15B-A2.5B"),
        Local("olmicro", "Olimicro", "Ai2", "全流程开放的小型混合架构模型族，适合研究和端侧推理。", ["chat", "long_context", "local_inference", "fine_tuning"], "open_weight", "See model card", "https://huggingface.co/blog/allenai/olmicro"),
        Local("zonos3-mini", "ZONOS3-Mini", "Zyphra", "低延迟多语言实时语音、零样本音色克隆和流式控制。", ["speech", "tts", "voice_cloning", "streaming"], "open_weight", "Apache-2.0", "https://huggingface.co/blog/Zyphra/zonos3-mini"),
        Local("sov-transcribe-1", "SOV-Transcribe-1", "Salesforce", "多语言语音转写，支持转录风格、上下文偏置和专名控制。", ["speech", "asr", "transcription"], "open_weight", "Apache-2.0", "https://huggingface.co/salesforce-sovereign-intelligence/SOV-Transcribe-1"),
        Local("rumble-2-flash", "Rumble-2-Flash", "Rumble", "小型多语言批量语音转写模型。", ["speech", "asr", "batch_transcription"], "open_weight", "Apache-2.0", "https://huggingface.co/blog/rumble-2-flash"),
        Local("ive-4b", "IVE-4B / Ivonnet-0.8B", "Hugging Face community", "从页面像素直接做文档决策、重排和 Web 动作选择。", ["decision", "document_understanding", "reranking"], "open_weight", "Apache-2.0", "https://huggingface.co/blog/QuentinJG/ive-release"),
        Local("inkling-2-mini", "Inkling 2 Mini", "Hugging Face community", "循环式多模态 MoE，支持 1M 上下文、工具调用和本地推理后端。", ["chat", "vision", "tool_calling", "local_inference"], "author_eval", "See model card", "https://huggingface.co/blog/inkling2mini"),
        Local("ltx-2.5", "LTX-2.5", "Lightricks", "带音频的视频生成模型，简报记录了 AWS Trainium3 上的并行推理优化。", ["video", "audio", "generation", "local_inference"], "author_eval", "See model card", "https://huggingface.co/blog/video-trainium3"),
        Local("nemotron-parse-dflash2", "Nemotron 3.5 Parse + DFlash2", "NVIDIA", "文档解析数据、SFT/GRPO 方案和投机解码优化。", ["document_parsing", "speculative_decoding", "fine_tuning"], "author_eval", "See upstream terms", "https://huggingface.co/blog/nvidia/building-on-nemotron-35-parse-open-data-fine-tunin"),
        Local("modernelectra-edgecoder", "ModernELECTRA / EdgeCoder", "Knowledgator", "小型多语言编码器，适合分类、检索和端侧特征提取。", ["embeddings", "classification", "retrieval", "edge_inference"], "author_eval", "See model card", "https://huggingface.co/blog/knowledgator/modernelectra"),

        Research("atlas", "Atlas", "World Labs", "文本、图像、视频和 3D 世界生成与重建模型。代码和权重承诺 2027 年初开放。", ["world_model", "3d", "video", "spatial_intelligence"], "research_only", "Unavailable", "https://worldlabs.ai/blog/atlas-paper"),
        Research("ash-droid", "Ash-Droid / Ash-Libero", "Multiverse", "压缩后的机器人 VLA，可在低显存边缘设备运行。真实机器人和商业许可仍待验证。", ["robotics", "vla", "edge_inference"], "author_eval", "See upstream terms", "https://huggingface.co/blog/MultiverseComputingCAI/ash-a-compact-robot-model"),
        Research("freehand", "Microsoft FreeHand", "Microsoft", "极简 Agent harness，当前设计没有沙箱或审批提示，不能直接执行不可信代码。", ["agent_runtime", "memory", "tool_calling"], "research_only", "See upstream license", "https://github.com/microsoft/FreeHand"),
        Research("autofa", "NVIDIA AutoFA", "NVIDIA", "从模型和 Agent 失败轨迹中发现失效模式并生成可重复检测器。", ["evaluation", "failure_analysis", "agent_traces"], "author_eval", "See upstream license", "https://huggingface.co/blog/nvidia/autofa"),
        Research("model-risk-bench", "Model Risk Bench", "NVIDIA and partners", "统一模型风险分类与评测流程，覆盖网络安全、数据保护、内容安全和偏见。", ["evaluation", "safety", "governance"], "open_source", "See upstream license", "https://github.com/NVIDIA/model-risk-bench"),
        Research("llmon", "LLMON / Granite 4.1", "IBM", "区分数据、指令和要求的结构化标记实验，用于研究文档与工具调用的指令边界。", ["structured_data", "rag", "evaluation"], "research_only", "参见上游模型许可", "https://huggingface.co/blog/ibm-granite/llmon-an-llm-native-markup-language-now-in-granite"),
        Research("statebench", "StateBench", "Ai2", "面向长上下文事实更新与状态跟踪的基准。", ["evaluation", "long_context", "state_tracking"], "research_only", "参见上游评测许可", "https://huggingface.co/blog/allenai/statebench"),
        Research("decision-pipeline", "Decision Models", "Hugging Face", "用于闭集选择、评分和是非判断的统一模型接口。", ["decision", "classification", "model_serving"], "open_source", "参见上游许可", "https://huggingface.co/blog/decision"),
        Research("os-omni", "OS-Omni", "Research", "跨 Windows、Linux、macOS、iOS、Android 和 Web 的长流程 Agent 评测集。", ["evaluation", "computer_use", "cross_platform"], "research_only", "See paper terms", "https://arxiv.org/abs/2611.34232"),
        Research("training-swarms", "Training Swarms", "Hugging Face", "共享策略驱动多上下文 Agent 的可复现实验。", ["multi_agent", "coordination", "rl"], "author_eval", "See experiment terms", "https://huggingface.co/blog/training-swarms"),
        Research("qwen3-swarm-policy", "Qwen3-0.6B Swarm Policy", "Hugging Face", "用共享 Qwen3-0.6B 策略驱动四个独立上下文 Agent 的多智能体训练实验。", ["multi_agent", "coordination", "qwen", "rl"], "author_eval", "See experiment terms", "https://huggingface.co/blog/training-swarms"),
        Research("gdn2", "Stable Gated DeltaNet-2", "Research", "用于长上下文递归状态稳定性的研究方法。", ["long_context", "architecture", "research"], "research_only", "See paper terms", "https://arxiv.org/abs/2611.34051"),
    ];

    public static object Snapshot() => new
    {
        version = Version,
        generatedAt = "2026-12-10",
        evidenceLevels = new[] { "built_in", "published_api", "product_available", "configured", "open_source", "open_weight", "author_eval", "preview", "research_only" },
        availability = new[] { "built_in", "online", "local", "preview", "research_only" },
        items = Items,
    };

    private static StudioCatalogItem BuiltIn(string id, string name, string provider, string summary, string[] capabilities, string evidence)
        => new(id, "capability", "embedded", name, provider, summary, capabilities, "built_in", evidence, "IoTMate", null, true, null);

    private static StudioCatalogItem Online(string id, string name, string provider, string summary, string[] capabilities, string evidence, string license, string sourceUrl, string availability)
        => new(id, "agent", "marketplace", name, provider, summary, capabilities, availability, evidence, license, sourceUrl, false, null);

    private static StudioCatalogItem ApiModel(string id, string name, string provider, string summary, string[] capabilities, string license, string sourceUrl, string availability = "online")
        => new(id, "model", "marketplace", name, provider, summary, capabilities, availability, "published_api", license, sourceUrl, false, null);

    private static StudioCatalogItem MarketplaceModel(string id, string name, string provider, string summary, string[] capabilities, string evidence, string license, string sourceUrl, string availability)
        => new(id, "model", "marketplace", name, provider, summary, capabilities, availability, evidence, license, sourceUrl, false, null);

    private static StudioCatalogItem Provider(string id, string name, string provider, string summary, string[] capabilities, string evidence, string license, string sourceUrl)
        => new(id, "capability", "marketplace", name, provider, summary, capabilities, "online", evidence, license, sourceUrl, false, null);

    private static StudioCatalogItem Local(string id, string name, string provider, string summary, string[] capabilities, string evidence, string license, string sourceUrl)
        => new(id, "model", "marketplace", name, provider, summary, capabilities, "local", evidence, license, sourceUrl, false, "self_hosted");

    private static StudioCatalogItem Research(string id, string name, string provider, string summary, string[] capabilities, string evidence, string license, string sourceUrl)
        => new(id, "research", "research", name, provider, summary, capabilities, "research_only", evidence, license, sourceUrl, false, null);
}

public sealed record StudioCatalogItem(
    string Id,
    string Kind,
    string Integration,
    string Name,
    string Provider,
    string Summary,
    IReadOnlyList<string> Capabilities,
    string Availability,
    string EvidenceLevel,
    string License,
    string? SourceUrl,
    bool EnabledByDefault,
    string? Runtime);
