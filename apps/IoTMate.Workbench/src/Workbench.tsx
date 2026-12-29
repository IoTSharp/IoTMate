import { FormEvent, KeyboardEvent, useEffect, useMemo, useRef, useState } from "react";
import {
  Accessibility,
  ChevronDown,
  ChevronLeft,
  CircleHelp,
  Info,
  Archive,
  FileText,
  Folder,
  FolderOpen,
  Image as ImageIcon,
  KeyRound,
  LogOut,
  Menu,
  MessageSquare,
  MoreHorizontal,
  Paperclip,
  Pencil,
  Pin,
  Plus,
  RefreshCw,
  Send,
  Sparkles,
  Store,
  SquarePen,
  Settings,
  Trash2,
  X,
} from "lucide-react";
import { type AccountTab } from "./AccountPanel";
import WorkbenchSettings, { type SettingsSection } from "./WorkbenchSettings";
import PromptLibraryPanel, { type PromptLibraryKind } from "./PromptLibraryPanel";
import PoseLibraryPanel, { type PoseSelection } from "./PoseLibraryPanel";
import CatalogPanel from "./CatalogPanel";
import SettingsAbout from "./SettingsAbout";
import NativeWindowChrome from "./NativeWindowChrome";
import MarkdownContent from "./MarkdownContent";
import { SonnetUser } from "./lib/sonnetApi";
import { isClientSurface } from "./lib/nativeBridge";
import { reasoningCapabilityForModel, reasoningChoiceLabel, reasoningEffortLabels, reasoningEfforts, type ModelReasoningMetadata, type ReasoningCapability, type ReasoningChoice, type ReasoningEffort } from "./modelReasoning";
import { readTheme, themeFor, themeStyle, type IoTMateThemeId, writeTheme } from "./themes";

type WorkbenchMode = "chat" | "image";
type MessageRole = "user" | "assistant";

type WorkbenchMessage = {
  id: string;
  role: MessageRole;
  content: string;
  mode: WorkbenchMode;
  imageUrl?: string;
  createdAt: number;
};

type Conversation = {
  id: string;
  title: string;
  messages: WorkbenchMessage[];
  messagesLoaded?: boolean;
  updatedAt: number;
  projectId?: string;
  isPinned?: boolean;
  isArchived?: boolean;
};

type Project = {
  id: string;
  name: string;
  workdir: string;
  updatedAt: number;
  isPinned?: boolean;
  isArchived?: boolean;
};

type ContextMenu = {
  type: "project" | "conversation";
  id: string;
  x: number;
  y: number;
};

type ModelOption = {
  id: string;
  label: string;
  description: string;
  mode: WorkbenchMode;
  created: number;
  reasoning: ReasoningCapability;
};

type GatewayModel = ModelReasoningMetadata & {
  id?: string;
  display_name?: string;
  created?: number;
  owned_by?: string;
  capabilities?: unknown;
};

type Props = {
  user: SonnetUser;
  onUser: (user: SonnetUser | null) => void;
  onSettings: (tab?: AccountTab) => void;
  accountTab?: AccountTab | null;
  onCloseSettings?: () => void;
  onSignOut?: () => void;
};

const CONVERSATIONS_STORAGE = "iotmate.workbench.conversations";
const PROJECTS_STORAGE = "iotmate.workbench.projects.v1";
const PREFERENCES_STORAGE = "iotmate.workbench.preferences.v2";
const MODEL_CACHE_STORAGE = "iotmate.workbench.models.v2";
const MODEL_CACHE_TTL = 10 * 60 * 1000;

const fallbackModels: ModelOption[] = [
  { id: "gpt-6.1-sol", label: "GPT-6.1 Sol", description: "最新工作模型，适合复杂任务", mode: "chat", created: 1790640000, reasoning: reasoningCapabilityForModel("gpt-6.1-sol") },
  { id: "gpt-6-astra", label: "GPT-6 Astra", description: "前沿推理模型，回答更深入", mode: "chat", created: 1788480000, reasoning: reasoningCapabilityForModel("gpt-6-astra") },
  { id: "gpt-6", label: "GPT-6 Astra", description: "GPT-6 默认入口", mode: "chat", created: 1788480000, reasoning: reasoningCapabilityForModel("gpt-6") },
  { id: "gpt-5.6", label: "GPT-5.6 Sol", description: "稳定、均衡的长文本模型", mode: "chat", created: 1780876800, reasoning: reasoningCapabilityForModel("gpt-5.6") },
  { id: "gpt-5.5", label: "GPT-5.5", description: "适合复杂任务和长文本", mode: "chat", created: 1776873600, reasoning: reasoningCapabilityForModel("gpt-5.5") },
  { id: "gpt-4o", label: "GPT-4o", description: "轻量、响应迅速", mode: "chat", created: 1710000000, reasoning: reasoningCapabilityForModel("gpt-4o") },
  { id: "gpt-image-2.5-flare", label: "GPT Image 2.5 Flare", description: "最新图片模型，细节和风格更强", mode: "image", created: 1788825600, reasoning: reasoningCapabilityForModel("gpt-image-2.5-flare", undefined, "image") },
  { id: "gpt-image-2.5-sunburst", label: "GPT Image 2.5 Sunburst", description: "高表现力图片生成模型", mode: "image", created: 1788825600, reasoning: reasoningCapabilityForModel("gpt-image-2.5-sunburst", undefined, "image") },
  { id: "gpt-image-2", label: "GPT Image 2", description: "稳定的图片生成模型", mode: "image", created: 1738368000, reasoning: reasoningCapabilityForModel("gpt-image-2", undefined, "image") },
];

const starterPrompts = [
  { icon: MessageSquare, title: "整理一个想法", prompt: "帮我把这个想法整理成一页清晰的产品方案" },
  { icon: ImageIcon, title: "生成一张图片", prompt: "生成一张有留白感的极简香氛产品图" },
  { icon: Sparkles, title: "继续我的工作", prompt: "给我一个今天值得优先完成的工作计划" },
];

const textTemplates = {
  "iotmate-translate-text": "请将以下原文翻译成[目标语言]。保留原来的结构、专有名词和数字。\n\n原文\n",
  "iotmate-extract-text": "请从以下原文提取[字段列表]并输出 JSON。缺失字段填 null，每个已提取字段附上原文中的依据。\n\n原文\n",
  "iotmate-classify-text": "请从[候选分类]中为以下文本选择最合适的一项，给出一句依据。没有合适选项时返回待确认。\n\n原文\n",
};

const makeConversation = (): Conversation => ({
  id: crypto.randomUUID(),
  title: "新会话",
  messages: [],
  updatedAt: Date.now(),
});

const safeLoadConversations = (userId: number | string): Conversation[] => {
  try {
    const raw = localStorage.getItem(`${CONVERSATIONS_STORAGE}.${userId}`);
    const parsed = raw ? JSON.parse(raw) : null;
    if (!Array.isArray(parsed)) return [makeConversation()];
    const valid = parsed
      .filter((item): item is Conversation => Boolean(item?.id && item?.title && Array.isArray(item.messages)))
      .map(item => ({ ...item, messagesLoaded: false, messages: item.messages.map(message => message.imageUrl?.startsWith("data:") ? { ...message, imageUrl: undefined } : message) }));
    return valid.length > 0 ? valid.slice(0, 24) : [makeConversation()];
  } catch {
    return [makeConversation()];
  }
};

const safeLoadProjects = (userId: number | string): Project[] => {
  try {
    const raw = localStorage.getItem(`${PROJECTS_STORAGE}.${userId}`);
    const parsed = raw ? JSON.parse(raw) : null;
    if (!Array.isArray(parsed)) return [];
    return parsed.filter((item): item is Project => Boolean(item?.id && item?.name)).map(item => ({
      id: item.id,
      name: item.name,
      workdir: typeof item.workdir === "string" ? item.workdir : "",
      updatedAt: Number(item.updatedAt) || Date.now(),
      isPinned: Boolean(item.isPinned),
      isArchived: Boolean(item.isArchived),
    }));
  } catch {
    return [];
  }
};

const initials = (user: SonnetUser) => (user.username || user.email || "T").trim().slice(0, 1).toUpperCase();
const formatDate = (value: number) => new Intl.DateTimeFormat("zh-CN", { hour: "2-digit", minute: "2-digit" }).format(value);
const generatedImageMarkdown = /!\[[^\]]*\]\(\s*(?:<)?(?:https?:\/\/[^/\s)]+)?\/api\/iotmate\/images\/[^)\s>]+(?:>)?(?:\s+(?:"[^"]*"|'[^']*'))?\s*\)/g;
const visibleMessageContent = (content: string) => content.replace(generatedImageMarkdown, "").trim();
const preferenceKey = (userId: number | string) => `${PREFERENCES_STORAGE}.${userId}`;
const catalogKey = (userId: number | string) => `${MODEL_CACHE_STORAGE}.${userId}`;
const readPreferences = (userId: number | string) => {
  try { return JSON.parse(localStorage.getItem(preferenceKey(userId)) || "{}"); } catch { return {}; }
};
const readReasoningPreferences = (preferences: Record<string, unknown>, chatModel: string) => {
  const saved = preferences.reasoningByModel;
  const byModel: Record<string, ReasoningChoice> = {};
  if (saved && typeof saved === "object" && !Array.isArray(saved)) {
    for (const [modelId, choice] of Object.entries(saved)) {
      if (choice === "default" || (typeof choice === "string" && reasoningEfforts.includes(choice as ReasoningEffort))) byModel[modelId] = choice as ReasoningChoice;
    }
  }
  const legacy = preferences.reasoning;
  if (!byModel[chatModel] && typeof legacy === "string" && reasoningEfforts.includes(legacy as ReasoningEffort) && reasoningCapabilityForModel(chatModel).efforts.includes(legacy as ReasoningEffort)) {
    byModel[chatModel] = legacy as ReasoningEffort;
  }
  return byModel;
};
const sortModels = (models: ModelOption[]) => [...models].sort((left, right) => right.created - left.created || left.label.localeCompare(right.label));
const modelFromApi = (item: GatewayModel): ModelOption | null => {
  if (typeof item?.id !== "string" || !item.id.trim()) return null;
  if (/(?:^|[\/_.-])(?:audio|realtime|live|tts|embedding|embed|rerank|transcribe|imagen|veo|decision|cyber|mythos)(?:$|[\/_.-])/i.test(item.id)) return null;
  const isImage = item.id.startsWith("gpt-image");
  const recognizedChat = /(?:^|\/)(?:gpt|o\d|claude|gemini|deepseek|doubao|qwen|glm|ernie|mistral|devstral|kimi|grok|longcat|llama|gemma|minimax|liquid|nemotron|granite|plamo|falcon|phi|yi|internlm|hunyuan|command|jamba|sonar)-/i.test(item.id);
  const supportsChat = Array.isArray(item.capabilities)
    ? item.capabilities.includes("chat")
    : recognizedChat && !/(?:^|[\/_.-])(?:image|omni|video|ocr)(?:$|[\/_.-])/i.test(item.id);
  if (!isImage && !supportsChat) return null;
  const mode: WorkbenchMode = isImage ? "image" : "chat";
  const fallback = fallbackModels.find(model => model.id === item.id);
  const description = fallback?.description || (mode === "image" ? "图片生成模型" : "对话模型");
  const provider = typeof item.owned_by === "string" ? item.owned_by.trim() : "";
  return {
    id: item.id,
    label: item.display_name || fallback?.label || item.id,
    description: provider ? `${provider} · ${description}` : description,
    mode,
    created: Number.isFinite(item.created) ? Number(item.created) : fallback?.created || 0,
    reasoning: reasoningCapabilityForModel(item.id, item, mode),
  };
};
const readCatalog = (userId: number | string): ModelOption[] | null => {
  try {
    const cached = JSON.parse(localStorage.getItem(catalogKey(userId)) || "null");
    if (!cached || Date.now() - Number(cached.fetchedAt) > MODEL_CACHE_TTL || !Array.isArray(cached.models)) return null;
    return cached.models.filter((item: ModelOption) => item?.id && (item.mode === "chat" || item.mode === "image")).map((item: ModelOption) => {
      const reasoning = item.reasoning?.status ? item.reasoning : reasoningCapabilityForModel(item.id, item, item.mode);
      return { ...item, reasoning };
    });
  } catch { return null; }
};
class ApiResponseError extends Error {
  constructor(message: string, readonly status: number) { super(message); }
}

async function readResponse(response: Response) {
  const body = await response.json().catch(() => null);
  if (!response.ok) {
    const error = body?.error?.message || body?.message || `请求失败（${response.status}）`;
    throw new ApiResponseError(error, response.status);
  }
  return body;
}

type GeneratedMessageResponse = { id: string; role: MessageRole; mode: WorkbenchMode; content: string; imageUrl?: string; createdAt: string };
type GenerateResponse = { messages?: GeneratedMessageResponse[]; message?: GeneratedMessageResponse; imageUrl?: string; conversation?: { title: string; updatedAt: string } };
type StreamCompleteEvent = { type: "complete"; message: GeneratedMessageResponse; conversation?: { title: string; updatedAt: string } };

const parseStreamEvent = (chunk: string) => {
  const payload = chunk.trim().split("\n").filter(line => line.trim() && line.trim() !== "[DONE]").map(line => line.replace(/^data:\s?/, "")).join("\n");
  if (!payload) return null;
  try { return JSON.parse(payload) as { type?: string; content?: string; message?: GeneratedMessageResponse | string; conversation?: { title: string; updatedAt: string }; };
  } catch { return null; }
};

const readChatStream = async (response: Response, onDelta: (content: string) => void): Promise<StreamCompleteEvent> => {
  if (!response.body) throw new Error("流式响应不可用，请稍后重试。");
  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";
  let complete: StreamCompleteEvent | null = null;
  let eventCount = 0;
  try {
    while (eventCount++ < 100000) {
      const { done, value } = await reader.read();
      buffer += decoder.decode(value || new Uint8Array(), { stream: !done });
      const chunks = buffer.split(/\r?\n\r?\n/);
      buffer = chunks.pop() || "";
      for (const chunk of chunks) {
        const event = parseStreamEvent(chunk);
        if (!event) continue;
        if (event.type === "delta" && event.content) onDelta(event.content);
        if (event.type === "error") throw new Error(typeof event.message === "string" ? event.message : event.content || "流式生成失败，请稍后重试。");
        if (event.type === "complete" && event.message && typeof event.message !== "string") complete = event as StreamCompleteEvent;
      }
      if (complete || done) break;
    }
    if (!complete && buffer.trim()) {
      const event = parseStreamEvent(buffer);
      if (event?.type === "complete" && event.message && typeof event.message !== "string") complete = event as StreamCompleteEvent;
      else if (event?.type === "error") throw new Error(typeof event.message === "string" ? event.message : event.content || "流式生成失败，请稍后重试。");
    }
  } finally {
    reader.releaseLock();
  }
  if (!complete) throw new Error("流式响应未完成，请刷新会话核对结果。");
  return complete;
};

export default function Workbench({ user, onUser, onSettings, accountTab = null, onCloseSettings, onSignOut }: Props) {
  const [conversations, setConversations] = useState<Conversation[]>(() => safeLoadConversations(user.id));
  const [projects, setProjects] = useState<Project[]>(() => safeLoadProjects(user.id));
  const [activeId, setActiveId] = useState(() => conversations[0]?.id || "");
  const [projectFilter, setProjectFilter] = useState("all");
  const [mode, setMode] = useState<WorkbenchMode>(() => new URLSearchParams(window.location.search).get("mode") === "image" ? "image" : "chat");
  const [account, setAccount] = useState<{ user: { domain: string }; domains: { id: string; name: string }[] } | null>(null);
  const [domain, setDomain] = useState("");
  const [writing, setWriting] = useState(false);
  const [references, setReferences] = useState<number | null>(null);
  const [linkNeeded, setLinkNeeded] = useState(false);
  useEffect(() => {
    const controller = new AbortController();
    setAccount(null);
    setDomain("");
    setLinkNeeded(false);
    fetch("/api/platform/connect", {
      method: "POST", headers: { "X-IoTMate-Request": "1" }, credentials: "same-origin",
      signal: AbortSignal.any([controller.signal, AbortSignal.timeout(12000)]),
    }).then(async response => {
      if (response.status === 409) setLinkNeeded(true);
      if (!response.ok) return;
      const view = await response.json();
      if (!controller.signal.aborted && view?.user && Array.isArray(view.domains)) setAccount(view);
    }).catch(() => { /* Standalone workbench has no platform endpoint. */ });
    return () => controller.abort();
  }, [user.id]);

  const saveDomain = async () => {
    if (!domain || !account) return;
    try {
      const response = await fetch("/api/platform/domain", {
        method: "POST", credentials: "same-origin", signal: AbortSignal.timeout(10000),
        headers: { "Content-Type": "application/json", "X-IoTMate-Request": "1" },
        body: JSON.stringify({ domain }),
      });
      if (!response.ok) throw new Error();
      setAccount({ ...account, user: await response.json() });
      setDomain("");
      setNotice("已保存默认领域。");
    } catch { setNotice("保存失败，请刷新并检查登录状态。"); }
  };
  const initialPreferences = useMemo(() => readPreferences(user.id), [user.id]);
  const [modelCatalog, setModelCatalog] = useState<ModelOption[]>(fallbackModels);
  const [gatewayCatalogLoaded, setGatewayCatalogLoaded] = useState(false);
  const [chatModel, setChatModel] = useState<string>(() => String(initialPreferences.chatModel || sortModels(fallbackModels.filter(model => model.mode === "chat"))[0].id));
  const [imageModel, setImageModel] = useState<string>(() => String(initialPreferences.imageModel || sortModels(fallbackModels.filter(model => model.mode === "image"))[0].id));
  const [reasoningByModel, setReasoningByModel] = useState<Record<string, ReasoningChoice>>(() => readReasoningPreferences(initialPreferences, String(initialPreferences.chatModel || sortModels(fallbackModels.filter(model => model.mode === "chat"))[0].id)));
  const [draft, setDraft] = useState(() => sessionStorage.getItem("iotmate.pending_prompt") || "");
  const [busy, setBusy] = useState(false);
  const [busyMode, setBusyMode] = useState<WorkbenchMode>("chat");
  const [notice, setNotice] = useState("");
  const [catalogBusy, setCatalogBusy] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  const [myIoTMateOpen, setMyIoTMateOpen] = useState(false);
  const [aboutDialogOpen, setAboutDialogOpen] = useState(false);
  const [settingsSection, setSettingsSection] = useState<SettingsSection | null>(accountTab);
  const [projectsOpen, setProjectsOpen] = useState(true);
  const [recentsOpen, setRecentsOpen] = useState(true);
  const [collapsedProjects, setCollapsedProjects] = useState<string[]>([]);
  const [expandedProjectLists, setExpandedProjectLists] = useState<string[]>([]);
  const [themeId, setThemeId] = useState<IoTMateThemeId>(() => readTheme(user.id));
  const [libraryKind, setLibraryKind] = useState<PromptLibraryKind | null>(null);
  const [poseLibraryOpen, setPoseLibraryOpen] = useState(false);
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [selectedPose, setSelectedPose] = useState<PoseSelection | null>(null);
  useEffect(() => { setSelectedPose(null); setPoseLibraryOpen(false); setCatalogOpen(false); }, [activeId, user.id]);
  const [contextMenu, setContextMenu] = useState<ContextMenu | null>(null);
  const [projectEditor, setProjectEditor] = useState<{ id?: string } | null>(null);
  const [conversationEditor, setConversationEditor] = useState<{ id: string } | null>(null);
  const [projectDraft, setProjectDraft] = useState({ name: "", workdir: "" });
  const [conversationDraft, setConversationDraft] = useState("");
  const scrollRef = useRef<HTMLDivElement>(null);
  const accountMenuRef = useRef<HTMLDivElement>(null);
  const accountTriggerRef = useRef<HTMLButtonElement>(null);
  const creatingConversationRef = useRef(false);
  const clientSurface = isClientSurface();

  useEffect(() => { if (accountTab) setSettingsSection(accountTab); }, [accountTab]);
  const openSettings = (section: SettingsSection = "general") => {
    if (section === "about" && clientSurface) {
      setAboutDialogOpen(true);
      setSettingsSection(null);
      setMyIoTMateOpen(false);
      setMobileOpen(false);
      onCloseSettings?.();
      return;
    }
    setSettingsSection(section);
    setMyIoTMateOpen(false);
    setMobileOpen(false);
    if (section === "profile" || section === "payment" || section === "redeem" || section === "keys") onSettings(section);
    else onCloseSettings?.();
  };
  const closeSettings = () => {
    setSettingsSection(null);
    onCloseSettings?.();
    requestAnimationFrame(() => accountTriggerRef.current?.focus());
  };
  useEffect(() => {
    const handleKey = (event: globalThis.KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key === ",") { event.preventDefault(); openSettings(); }
      if (event.key === "Escape") {
        setContextMenu(null);
        if (aboutDialogOpen) { setAboutDialogOpen(false); return; }
        if (myIoTMateOpen) { setMyIoTMateOpen(false); accountTriggerRef.current?.focus(); }
        else setMobileOpen(false);
      }
    };
    const outside = (event: PointerEvent) => { if (!accountMenuRef.current?.contains(event.target as Node)) setMyIoTMateOpen(false); };
    document.addEventListener("keydown", handleKey);
    document.addEventListener("pointerdown", outside);
    return () => { document.removeEventListener("keydown", handleKey); document.removeEventListener("pointerdown", outside); };
  }, [aboutDialogOpen, myIoTMateOpen, onSettings, onCloseSettings]);
  useEffect(() => { if (myIoTMateOpen) accountMenuRef.current?.querySelector<HTMLButtonElement>('[role="menuitem"]')?.focus(); }, [myIoTMateOpen]);
  useEffect(() => { setThemeId(readTheme(user.id)); }, [user.id]);
  useEffect(() => {
    const close = () => setContextMenu(null);
    document.addEventListener("click", close);
    return () => document.removeEventListener("click", close);
  }, []);

  const active = useMemo(() => conversations.find(item => item.id === activeId) || conversations[0], [activeId, conversations]);
  const visibleProjects = useMemo(() => projects.filter(item => !item.isArchived).sort((left, right) => Number(Boolean(right.isPinned)) - Number(Boolean(left.isPinned)) || right.updatedAt - left.updatedAt), [projects]);
  const archivedProjects = useMemo(() => projects.filter(item => item.isArchived).sort((left, right) => right.updatedAt - left.updatedAt), [projects]);
  const visibleConversations = useMemo(() => conversations.filter(item => !item.isArchived && !projects.some(project => project.id === item.projectId && project.isArchived)).sort((left, right) => Number(Boolean(right.isPinned)) - Number(Boolean(left.isPinned)) || right.updatedAt - left.updatedAt), [conversations, projects]);
  const archivedConversations = useMemo(() => conversations.filter(item => item.isArchived).sort((left, right) => right.updatedAt - left.updatedAt), [conversations]);
  const chatModels = useMemo(() => sortModels(modelCatalog.filter(item => item.mode === "chat")), [modelCatalog]);
  const imageModels = useMemo(() => sortModels(modelCatalog.filter(item => item.mode === "image")), [modelCatalog]);
  const visibleModels = mode === "chat" ? chatModels : imageModels;
  const selectedModelId = mode === "chat" ? chatModel : imageModel;
  const selectedModel = visibleModels.find(item => item.id === selectedModelId) || visibleModels[0] || fallbackModels[0];
  const savedReasoningChoice = reasoningByModel[selectedModel.id];
  const reasoningChoice: ReasoningChoice = selectedModel.reasoning.status === "supported" && savedReasoningChoice && (savedReasoningChoice === "default" || selectedModel.reasoning.efforts.includes(savedReasoningChoice))
    ? savedReasoningChoice
    : "default";
  const reasoningForRequest: ReasoningEffort | undefined = selectedModel.reasoning.status === "supported" && reasoningChoice !== "default" ? reasoningChoice : undefined;
  const theme = themeFor(themeId);
  const selectTheme = (next: IoTMateThemeId) => { setThemeId(next); writeTheme(user.id, next); };
  const chooseReasoning = (choice: ReasoningChoice) => {
    setReasoningByModel(current => {
      if (choice === "default") {
        if (!(selectedModel.id in current)) return current;
        const next = { ...current };
        delete next[selectedModel.id];
        return next;
      }
      return { ...current, [selectedModel.id]: choice };
    });
  };

  const applyCatalog = (models: ModelOption[], fromGateway = false) => {
    const normalized = models.length > 0 ? sortModels(models) : fallbackModels;
    setModelCatalog(normalized);
    setGatewayCatalogLoaded(fromGateway);
    const availableChat = normalized.filter(item => item.mode === "chat");
    const availableImage = normalized.filter(item => item.mode === "image");
    setChatModel(current => availableChat.some(item => item.id === current) ? current : availableChat[0]?.id || current);
    setImageModel(current => availableImage.some(item => item.id === current) ? current : availableImage[0]?.id || current);
  };

  const refreshModelCatalog = async (key: string, force = false) => {
    if (!key) { applyCatalog(fallbackModels); return; }
    if (!force) {
      const cached = readCatalog(user.id);
      if (cached?.length) { applyCatalog(cached, true); return; }
    }
    setCatalogBusy(true);
    try {
      const response = await fetch("/api/online/models", { headers: { Accept: "application/json" }, credentials: "include", signal: AbortSignal.timeout(20000) });
      const body = await readResponse(response) as { data?: GatewayModel[] };
      const models = (body.data || []).map(modelFromApi).filter((model): model is ModelOption => Boolean(model));
      if (!models.length) throw new Error("模型服务没有返回可用模型。");
      localStorage.setItem(catalogKey(user.id), JSON.stringify({ fetchedAt: Date.now(), models }));
      applyCatalog(models, true);
    } catch (error) {
      applyCatalog(fallbackModels);
      if (force) setNotice(error instanceof Error ? `模型目录刷新失败：${error.message}；已使用缓存模型。` : "模型目录刷新失败，已使用缓存模型。");
    } finally {
      setCatalogBusy(false);
    }
  };

  const loadConversation = async (id: string) => {
    const response = await fetch(`/api/iotmate/conversations/${id}`, { credentials: "include", headers: { Accept: "application/json" }, signal: AbortSignal.timeout(20000) });
    const detail = await readResponse(response) as { id: string; title: string; updatedAt: string; messages: Array<{ id: string; role: MessageRole; mode: WorkbenchMode; content: string; imageUrl?: string; createdAt: string }> };
    const mapped: Conversation = {
      id: detail.id,
      title: detail.title,
      messagesLoaded: true,
      updatedAt: Date.parse(detail.updatedAt) || Date.now(),
      messages: detail.messages.map(message => ({ id: message.id, role: message.role, mode: message.mode, content: message.content, imageUrl: message.imageUrl, createdAt: Date.parse(message.createdAt) || Date.now() })),
    };
    setConversations(current => current.map(item => item.id === mapped.id ? { ...mapped, projectId: item.projectId, isPinned: item.isPinned, isArchived: item.isArchived } : item));
  };

  useEffect(() => {
    let cancelled = false;
    creatingConversationRef.current = true;
    const load = async () => {
      try {
        const response = await fetch("/api/iotmate/conversations", { credentials: "include", headers: { Accept: "application/json" }, signal: AbortSignal.timeout(20000) });
        const summaries = await readResponse(response) as Array<{ id: string; title: string; updatedAt: string }>;
        if (cancelled) return;
        if (!summaries.length) {
          const created = await readResponse(await fetch("/api/iotmate/conversations", { method: "POST", credentials: "include", headers: { Accept: "application/json", "X-IoTMate-Request": "1" }, signal: AbortSignal.timeout(20000) })) as { id: string; title: string; updatedAt: string };
          if (cancelled) return;
          setConversations([{ id: created.id, title: created.title, messages: [], messagesLoaded: true, updatedAt: Date.parse(created.updatedAt) || Date.now() }]);
          setActiveId(created.id);
          return;
        }
        const cached = safeLoadConversations(user.id);
        const cachedById = new Map(cached.map(item => [item.id, item]));
        const next = summaries.map(item => {
          const previous = cachedById.get(item.id);
          return { id: item.id, title: item.title, messages: [], updatedAt: Date.parse(item.updatedAt) || Date.now(), projectId: previous?.projectId, isPinned: previous?.isPinned, isArchived: previous?.isArchived };
        });
        setConversations(next);
        const first = next.some(item => item.id === activeId) ? activeId : next[0].id;
        setActiveId(first);
        await loadConversation(first);
      } catch {
        if (!cancelled) setNotice("历史会话读取失败，当前显示本地缓存。");
      } finally {
        if (!cancelled) creatingConversationRef.current = false;
      }
    };
    void load();
    return () => { cancelled = true; };
  }, [user.id]);

  useEffect(() => {
    const persisted = conversations.map(conversation => ({
      ...conversation,
      messages: conversation.messages.map(message => message.imageUrl?.startsWith("data:") ? { ...message, imageUrl: undefined } : message),
    }));
    localStorage.setItem(`${CONVERSATIONS_STORAGE}.${user.id}`, JSON.stringify(persisted));
  }, [conversations, user.id]);

  useEffect(() => {
    localStorage.setItem(`${PROJECTS_STORAGE}.${user.id}`, JSON.stringify(projects));
  }, [projects, user.id]);

  useEffect(() => {
    localStorage.setItem(preferenceKey(user.id), JSON.stringify({ chatModel, imageModel, reasoningByModel }));
  }, [user.id, chatModel, imageModel, reasoningByModel]);

  useEffect(() => {
    void refreshModelCatalog("server");
  }, [user.id]);
  useEffect(() => { sessionStorage.removeItem("iotmate.pending_prompt"); }, []);

  useEffect(() => {
    const node = scrollRef.current;
    if (node) node.scrollTo({ top: node.scrollHeight, behavior: "smooth" });
  }, [active?.messages.length, busy]);

  const updateConversation = (id: string, update: (conversation: Conversation) => Conversation) => {
    setConversations(current => current.map(conversation => conversation.id === id ? update(conversation) : conversation));
  };

  const openContextMenu = (event: React.MouseEvent, type: ContextMenu["type"], id: string) => {
    event.preventDefault();
    event.stopPropagation();
    setContextMenu({ type, id, x: Math.min(event.clientX, window.innerWidth - 220), y: Math.min(event.clientY, window.innerHeight - 220) });
  };

  const openContextMenuAt = (event: React.MouseEvent, type: ContextMenu["type"], id: string) => {
    event.stopPropagation();
    const rect = event.currentTarget.getBoundingClientRect();
    setContextMenu({ type, id, x: Math.min(rect.right, window.innerWidth - 220), y: Math.min(rect.bottom + 4, window.innerHeight - 220) });
  };

  const openProjectEditor = (project?: Project) => {
    setContextMenu(null);
    setProjectEditor(project ? { id: project.id } : {});
    setProjectDraft(project ? { name: project.name, workdir: project.workdir } : { name: "", workdir: "" });
  };

  const saveProject = (event: FormEvent) => {
    event.preventDefault();
    const name = projectDraft.name.trim();
    if (!name) return;
    const now = Date.now();
    if (projectEditor?.id) {
      setProjects(current => current.map(item => item.id === projectEditor.id ? { ...item, name, workdir: projectDraft.workdir.trim(), updatedAt: now } : item));
    } else {
      const project: Project = { id: crypto.randomUUID(), name, workdir: projectDraft.workdir.trim(), updatedAt: now };
      setProjects(current => [project, ...current]);
      setProjectFilter(project.id);
    }
    setProjectEditor(null);
  };

  const editConversation = (conversation: Conversation) => {
    setContextMenu(null);
    setConversationEditor({ id: conversation.id });
    setConversationDraft(conversation.title);
  };

  const saveConversation = async (event: FormEvent) => {
    event.preventDefault();
    if (!conversationEditor) return;
    const title = conversationDraft.trim();
    if (!title) return;
    try {
      const response = await fetch(`/api/iotmate/conversations/${conversationEditor.id}`, { method: "PATCH", credentials: "include", headers: { Accept: "application/json", "Content-Type": "application/json", "X-IoTMate-Request": "1" }, body: JSON.stringify({ title }), signal: AbortSignal.timeout(20000) });
      if (!response.ok) throw new Error("会话改名未确认，请稍后刷新核对。");
      updateConversation(conversationEditor.id, current => ({ ...current, title, updatedAt: Date.now() }));
      setConversationEditor(null);
    } catch (error) {
      setNotice(error instanceof Error ? error.message : "会话改名失败。");
    }
  };

  const toggleProjectPin = (id: string) => { setProjects(current => current.map(item => item.id === id ? { ...item, isPinned: !item.isPinned, updatedAt: Date.now() } : item)); setContextMenu(null); };
  const toggleProjectArchive = (id: string) => {
    setProjects(current => current.map(item => item.id === id ? { ...item, isArchived: !item.isArchived, updatedAt: Date.now() } : item));
    if (projectFilter === id && !projects.find(item => item.id === id)?.isArchived) setProjectFilter("all");
    setContextMenu(null);
  };
  const deleteProject = (id: string) => {
    setProjects(current => current.filter(item => item.id !== id));
    setConversations(current => current.map(item => item.projectId === id ? { ...item, projectId: undefined } : item));
    if (projectFilter === id) setProjectFilter("all");
    setContextMenu(null);
  };
  const toggleConversationPin = (id: string) => { updateConversation(id, current => ({ ...current, isPinned: !current.isPinned, updatedAt: Date.now() })); setContextMenu(null); };
  const toggleConversationArchive = (id: string) => { updateConversation(id, current => ({ ...current, isArchived: !current.isArchived, updatedAt: Date.now() })); setContextMenu(null); };
  const moveConversationToProject = (conversationId: string, projectId?: string) => {
    updateConversation(conversationId, current => ({ ...current, projectId, updatedAt: Date.now() }));
    setProjects(current => current.map(project => project.id === projectId ? { ...project, updatedAt: Date.now() } : project));
  };

  const createConversation = async (projectId?: string) => {
    if (creatingConversationRef.current) return;
    creatingConversationRef.current = true;
    try {
      const response = await fetch("/api/iotmate/conversations", { method: "POST", credentials: "include", headers: { Accept: "application/json", "X-IoTMate-Request": "1" }, signal: AbortSignal.timeout(20000) });
      const next = await readResponse(response) as { id: string; title: string; updatedAt: string };
      const conversation: Conversation = { id: next.id, title: next.title, messages: [], messagesLoaded: true, updatedAt: Date.parse(next.updatedAt) || Date.now(), projectId };
      setProjectFilter(projectId || "all");
      if (projectId) { setProjectsOpen(true); setCollapsedProjects(current => current.filter(id => id !== projectId)); }
      setConversations(current => [conversation, ...current.filter(item => item.id !== conversation.id)].slice(0, 24));
      setActiveId(conversation.id);
      setDraft("");
      setNotice("");
      setMode("chat");
      setLibraryKind(null);
      setPoseLibraryOpen(false);
      setSelectedPose(null);
      setMobileOpen(false);
    } catch (error) {
      setNotice(error instanceof Error ? `新建会话失败：${error.message}` : "新建会话失败。");
    } finally {
      creatingConversationRef.current = false;
    }
  };

  const startConversation = (projectId?: string) => {
    setCatalogOpen(false);
    if (active?.messagesLoaded && active.messages.length === 0 && !draft.trim()
      && !active.isArchived && !projects.some(project => project.id === active.projectId && project.isArchived)
      && (!projectId || active.projectId === projectId)) {
      setProjectFilter(projectId || "all");
      if (projectId) { setProjectsOpen(true); setCollapsedProjects(current => current.filter(id => id !== projectId)); }
      setLibraryKind(null);
      setPoseLibraryOpen(false);
      setSelectedPose(null);
      setMobileOpen(false);
      requestAnimationFrame(() => document.querySelector<HTMLTextAreaElement>(".workbench-composer textarea")?.focus());
      return;
    }
    void createConversation(projectId);
  };

  const removeConversation = async (event: React.MouseEvent, id: string) => {
    event.stopPropagation();
    try {
      const response = await fetch(`/api/iotmate/conversations/${id}`, { method: "DELETE", credentials: "include", headers: { "X-IoTMate-Request": "1" }, signal: AbortSignal.timeout(20000) });
      if (!response.ok) throw new Error("删除会话未确认，请刷新核对。");
      const remaining = conversations.filter(item => item.id !== id);
      setConversations(remaining);
      if (remaining.length === 0) await createConversation();
      else if (id === activeId) { setActiveId(remaining[0].id); await loadConversation(remaining[0].id); }
    } catch (error) { setNotice(error instanceof Error ? error.message : "删除会话失败。"); }
  };

  const deleteConversation = async (id: string) => {
    await removeConversation({ stopPropagation: () => undefined } as React.MouseEvent, id);
    setContextMenu(null);
  };

  const chooseMode = (next: WorkbenchMode) => {
    setMode(next);
    if (next === "chat") setSelectedPose(null);
    setLibraryKind(null);
    setPoseLibraryOpen(false);
    setNotice("");
  };

  const openLibrary = (kind: PromptLibraryKind) => {
    setCatalogOpen(false);
    setLibraryKind(kind);
    setPoseLibraryOpen(false);
    setMode(kind === "image" ? "image" : "chat");
    if (kind === "writing") setSelectedPose(null);
    setNotice("");
    setMobileOpen(false);
  };

  const openPoseLibrary = () => {
    setCatalogOpen(false);
    setPoseLibraryOpen(true);
    setLibraryKind(null);
    setMode("image");
    setNotice("");
    setMobileOpen(false);
  };

  const openCatalog = () => {
    setCatalogOpen(true);
    setLibraryKind(null);
    setPoseLibraryOpen(false);
    setNotice("");
    setMobileOpen(false);
  };

  const openComposer = (nextMode: WorkbenchMode, template?: string) => {
    setCatalogOpen(false);
    chooseMode(nextMode);
    if (template) setDraft(current => template + current);
    requestAnimationFrame(() => document.querySelector<HTMLTextAreaElement>(".workbench-composer textarea")?.focus());
  };

  const catalogActions = {
    ...Object.fromEntries((gatewayCatalogLoaded ? modelCatalog : []).map(model => [model.id, {
      label: "在工作台使用",
      run: () => {
        if (model.mode === "chat") setChatModel(model.id);
        else setImageModel(model.id);
        openComposer(model.mode);
      },
    }])),
    "iotmate-chat": { label: "打开", run: () => openComposer("chat") },
    "iotmate-image": { label: "打开", run: () => openComposer("image") },
    "iotmate-prompt-library": { label: "打开", run: () => openLibrary("writing") },
    "iotmate-pose-library": { label: "打开", run: openPoseLibrary },
    ...Object.fromEntries(Object.entries(textTemplates).map(([id, prompt]) => [id, {
      label: "使用模板",
      run: () => openComposer("chat", prompt),
    }])),
  };

  const useLibraryPrompt = (prompt: string) => {
    setDraft(prompt);
    setLibraryKind(null);
    setNotice("提示词已填入输入框，可以继续修改后发送。");
    requestAnimationFrame(() => document.querySelector<HTMLTextAreaElement>(".workbench-composer textarea")?.focus());
  };

  const usePose = (pose: PoseSelection) => {
    setSelectedPose(pose);
    setMode("image");
    setPoseLibraryOpen(false);
    setNotice("");
    requestAnimationFrame(() => document.querySelector<HTMLTextAreaElement>(".workbench-composer textarea")?.focus());
  };

  const generate = async (conversationId: string, prompt: string, selectedMode: WorkbenchMode, model: string, reasoning: ReasoningEffort | undefined, pose?: PoseSelection | null, onDelta?: (content: string) => void): Promise<GenerateResponse | StreamCompleteEvent> => {
    const response = await fetch(`/api/iotmate/conversations/${conversationId}/generate`, {
      method: "POST",
      headers: { Accept: selectedMode === "chat" ? "text/event-stream" : "application/json", "Content-Type": "application/json", "X-IoTMate-Request": "1" },
      credentials: "include",
      body: JSON.stringify({
        prompt,
        mode: selectedMode,
        domain: account && domain ? domain : undefined,
        writing: Boolean(account && writing && selectedMode === "chat"),
        model,
        reasoning,
        imageModel: selectedMode === "chat" ? imageModel : undefined,
        poseId: pose?.id,
        includePoseReference: Boolean(pose?.includeReference),
        size: pose ? "1024x1536" : "1024x1024",
      }),
      signal: AbortSignal.timeout(300000),
    });
    if (!response.ok) throw new ApiResponseError((await readResponse(response) as { message?: string }).message || `请求失败（${response.status}）`, response.status);
    const count = response.headers.get("X-IoTMate-References");
    setReferences(count === null ? null : Number(count));
    return selectedMode === "chat" ? await readChatStream(response, onDelta || (() => undefined)) : await readResponse(response) as GenerateResponse;
  };

  const submit = async (event?: FormEvent) => {
    event?.preventDefault();
    const prompt = draft.trim();
    if (!prompt || busy || !active) return;
    const requestMode: WorkbenchMode = mode;
    const requestModel = selectedModelId;
    const poseForRequest = requestMode === "image" ? selectedPose : null;
    const userMessage: WorkbenchMessage = { id: crypto.randomUUID(), role: "user", content: poseForRequest ? `${prompt}\n\n姿势：${poseForRequest.title}（${poseForRequest.includeReference ? "含参考图" : "仅描述"}）\n${poseForRequest.prompt}` : prompt, mode: requestMode, createdAt: Date.now() };
    const conversationId = active.id;
    const nextTitle = active.messages.length === 0 ? prompt.slice(0, 28) + (prompt.length > 28 ? "…" : "") : active.title;
    updateConversation(conversationId, current => ({ ...current, title: nextTitle, updatedAt: Date.now(), messages: [...current.messages, userMessage] }));
    setDraft("");
    setBusy(true);
    setBusyMode(requestMode);
    setReferences(null);
    setDomain("");
    setNotice("");
    const assistantId = crypto.randomUUID();
    if (requestMode === "chat") {
      updateConversation(conversationId, current => ({ ...current, messages: [...current.messages, { id: assistantId, role: "assistant", mode: requestMode, createdAt: Date.now(), content: "" }] }));
    }
    try {
      const result = await generate(conversationId, prompt, requestMode, requestModel, requestMode === "chat" ? reasoningForRequest : undefined, poseForRequest, delta => {
        updateConversation(conversationId, current => ({ ...current, messages: current.messages.map(message => message.id === assistantId ? { ...message, content: message.content + delta } : message) }));
      });
      const generatedMessages = ("messages" in result ? (result.messages?.length ? result.messages : result.message ? [result.message] : []) : [result.message]).filter((message): message is GeneratedMessageResponse => Boolean(message));
      updateConversation(conversationId, current => ({
        ...current,
        title: result.conversation?.title || current.title,
        updatedAt: Date.parse(result.conversation?.updatedAt || "") || Date.now(),
        messages: [...current.messages.filter(message => message.id !== assistantId), ...generatedMessages.map(message => ({ id: message.id, role: message.role, mode: message.mode, imageUrl: message.imageUrl, createdAt: Date.parse(message.createdAt) || Date.now(), content: message.content }))],
      }));
    } catch (error) {
      const resultUnknown = requestMode === "image" && (!(error instanceof ApiResponseError) || error.status >= 500);
      const failureMessage = resultUnknown ? "生成结果暂未确认，请先刷新会话核对图片，避免重复生成。" : error instanceof Error ? error.message : "这次请求没有完成，请检查输入。";
      updateConversation(conversationId, current => ({ ...current, updatedAt: Date.now(), messages: [...current.messages.filter(message => message.id !== assistantId), { id: crypto.randomUUID(), role: "assistant", mode: requestMode, createdAt: Date.now(), content: failureMessage }] }));
    } finally {
      setBusy(false);
    }
  };

  const handleComposerKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === "Enter" && !event.shiftKey) {
      event.preventDefault();
      void submit();
    }
  };

  const switchModel = (value: string) => {
    const next = visibleModels.find(item => item.id === value);
    if (!next) return;
    if (next.mode === "chat") setChatModel(next.id);
    else setImageModel(next.id);
  };

  const selectConversation = (conversation: Conversation) => {
    setCatalogOpen(false);
    setActiveId(conversation.id);
    setProjectFilter(conversation.projectId || "all");
    setLibraryKind(null);
    setPoseLibraryOpen(false);
    setMobileOpen(false);
    void loadConversation(conversation.id).catch(error => setNotice(error instanceof Error ? error.message : "会话读取失败，请重试。"));
  };
  const renderConversation = (conversation: Conversation, nested = false) => <div key={conversation.id} draggable className={`workbench-conversation-row ${nested ? "is-nested" : ""} ${conversation.id === active?.id && !libraryKind && !poseLibraryOpen ? "is-active" : ""}`} onDragStart={event => { event.dataTransfer.setData("text/iotmate-conversation", conversation.id); event.dataTransfer.effectAllowed = "move"; }} onContextMenu={event => openContextMenu(event, "conversation", conversation.id)}>
    <button className="workbench-conversation-link" onClick={() => selectConversation(conversation)} title={conversation.title} aria-current={conversation.id === active?.id && !libraryKind && !poseLibraryOpen ? "page" : undefined}>{conversation.isPinned && <Pin size={12} />}<span>{conversation.title}</span></button>
    <button className="workbench-row-menu" aria-label={`${conversation.title} 菜单`} onClick={event => openContextMenuAt(event, "conversation", conversation.id)}><MoreHorizontal size={16} /></button>
  </div>;

  return <div className={`iotmate-workbench${clientSurface ? " has-native-chrome" : ""} theme-${theme.id}`} style={themeStyle(theme)}>
    {clientSurface && <NativeWindowChrome />}
    {aboutDialogOpen && <div className="workbench-about-dialog-backdrop" role="presentation" onMouseDown={() => setAboutDialogOpen(false)}>
      <section className="workbench-about-dialog" role="dialog" aria-modal="true" aria-labelledby="client-about-title" onMouseDown={event => event.stopPropagation()}>
        <header className="workbench-about-dialog-heading"><div><span className="workbench-kicker">IOTMATE CLIENT</span><h2 id="client-about-title">关于 IoTMate</h2></div><button type="button" onClick={() => setAboutDialogOpen(false)} aria-label="关闭关于 IoTMate"><X size={18} /></button></header>
        <div className="workbench-about-dialog-content"><SettingsAbout /></div>
      </section>
    </div>}
    {settingsSection ? <WorkbenchSettings section={settingsSection} onSection={openSettings} onClose={closeSettings} user={user} onUser={onUser} themeId={themeId} onTheme={selectTheme} chatModels={chatModels} imageModels={imageModels} chatModel={chatModel} imageModel={imageModel} onChatModel={setChatModel} onImageModel={setImageModel} archived={[...archivedProjects.map(item => ({ id: item.id, title: item.name, kind: "project" as const })), ...archivedConversations.map(item => ({ id: item.id, title: item.title, kind: "conversation" as const }))]} onRestore={item => { if (item.kind === "project") toggleProjectArchive(item.id); else toggleConversationArchive(item.id); }} /> : <>
    <aside className={`workbench-sidebar ${mobileOpen ? "is-open" : ""}`}>
      <div className="workbench-brand-row">
        <div className="workbench-brand"><img className="workbench-brand-symbol" src="/assets/brand/iotmate-mark.svg" alt="" /><span>IoT<span>Mate</span></span></div>
        <button className="workbench-mobile-close" onClick={() => setMobileOpen(false)} aria-label="关闭侧栏"><X size={17} /></button>
      </div>

      <button className="workbench-new-chat" onClick={() => startConversation()}><SquarePen size={19} />新建会话</button>
      <div className="workbench-nav">
        <button className={`workbench-nav-item ${libraryKind === "writing" ? "is-active" : ""}`} onClick={() => openLibrary("writing")}><FileText size={16} /><span>写作</span></button>
        <button className={`workbench-nav-item ${libraryKind === "image" ? "is-active" : ""}`} onClick={() => openLibrary("image")}><ImageIcon size={16} /><span>图片</span></button>
        <button className={`workbench-nav-item ${poseLibraryOpen ? "is-active" : ""}`} onClick={openPoseLibrary}><Accessibility size={16} /><span>姿势</span></button>
        <button className={`workbench-nav-item ${catalogOpen ? "is-active" : ""}`} onClick={openCatalog}><Store size={16} /><span>能力商店</span></button>
      </div>

      <div className="workbench-session-scroll">
        <section className="workbench-project-tree" aria-label="项目">
          <div className="workbench-tree-heading"><button className="workbench-section-toggle" aria-expanded={projectsOpen} aria-controls="workbench-project-list" onClick={() => setProjectsOpen(open => !open)}>项目<ChevronDown size={14} className={projectsOpen ? "" : "is-collapsed"} /></button><button className="workbench-row-menu" onClick={() => openSettings("archived")} aria-label="管理归档项目"><Archive size={15} /></button><button className="workbench-row-menu" onClick={() => openProjectEditor()} aria-label="新建项目"><Plus size={18} /></button></div>
          {projectsOpen && <div id="workbench-project-list">{visibleProjects.map(project => {
            const expanded = !collapsedProjects.includes(project.id);
            const projectConversations = visibleConversations.filter(item => item.projectId === project.id);
            const showAll = expandedProjectLists.includes(project.id);
            return <div className="workbench-project-group" key={project.id} onDragOver={event => { event.preventDefault(); event.dataTransfer.dropEffect = "move"; }} onDrop={event => { event.preventDefault(); const id = event.dataTransfer.getData("text/iotmate-conversation"); if (id) { moveConversationToProject(id, project.id); setCollapsedProjects(current => current.filter(item => item !== project.id)); } }}>
              <div className={`workbench-project-row ${projectFilter === project.id ? "is-active" : ""}`} onContextMenu={event => openContextMenu(event, "project", project.id)}><button className="workbench-project-toggle" aria-expanded={expanded} aria-controls={`project-chats-${project.id}`} title={project.workdir || project.name} onClick={() => { setProjectFilter(project.id); setCollapsedProjects(current => current.includes(project.id) ? current.filter(id => id !== project.id) : [...current, project.id]); }}>{expanded ? <FolderOpen size={18} /> : <Folder size={18} />}<span>{project.name}</span>{project.isPinned && <Pin size={12} />}</button><button className="workbench-row-menu" aria-label={`项目 ${project.name} 菜单`} onClick={event => openContextMenuAt(event, "project", project.id)}><MoreHorizontal size={16} /></button></div>
              {expanded && <div className="workbench-project-conversations" id={`project-chats-${project.id}`}>{projectConversations.slice(0, showAll ? undefined : 5).map(conversation => renderConversation(conversation, true))}{projectConversations.length > 5 && <button className="workbench-show-more" onClick={() => setExpandedProjectLists(current => showAll ? current.filter(id => id !== project.id) : [...current, project.id])}>{showAll ? "收起" : "显示更多"}</button>}{!projectConversations.length && <button className="workbench-project-empty" onClick={() => startConversation(project.id)}>新建会话，或拖动会话到这里</button>}</div>}
            </div>;
          })}{!visibleProjects.length && <button className="workbench-project-empty" onClick={() => openProjectEditor()}>创建项目，整理你的会话</button>}</div>}
        </section>
        <section className="workbench-recent-list" aria-label="最近会话" onDragOver={event => event.preventDefault()} onDrop={event => { event.preventDefault(); const id = event.dataTransfer.getData("text/iotmate-conversation"); if (id) moveConversationToProject(id); }}>
          <div className="workbench-tree-heading"><button className="workbench-section-toggle" aria-expanded={recentsOpen} aria-controls="workbench-recent-chats" onClick={() => setRecentsOpen(open => !open)}>最近会话<ChevronDown size={14} className={recentsOpen ? "" : "is-collapsed"} /></button><button className="workbench-row-menu" aria-label="管理归档会话" onClick={() => openSettings("archived")}><Archive size={15} /></button><button className="workbench-row-menu" onClick={() => startConversation()} aria-label="新建最近会话"><SquarePen size={17} /></button></div>
          {recentsOpen && <div id="workbench-recent-chats">{visibleConversations.map(conversation => renderConversation(conversation))}{!visibleConversations.length && <p className="workbench-project-empty">暂无会话，点击“新建会话”开始。</p>}</div>}
        </section>
      </div>

      {contextMenu && <div className="workbench-context-menu" style={{ left: contextMenu.x, top: contextMenu.y }} onClick={event => event.stopPropagation()}>
        {contextMenu.type === "project" ? (() => { const project = projects.find(item => item.id === contextMenu.id); if (!project) return null; return <>
          <button onClick={() => { setContextMenu(null); startConversation(project.id); }}><SquarePen size={14} />新建会话</button>
          <button onClick={() => openProjectEditor(project)}><Pencil size={14} />编辑项目</button>
          <button onClick={() => toggleProjectPin(project.id)}><Pin size={14} />{project.isPinned ? "取消置顶" : "置顶项目"}</button>
          <button onClick={() => toggleProjectArchive(project.id)}><Archive size={14} />{project.isArchived ? "取消归档" : "归档项目"}</button>
          <button className="is-danger" onClick={() => deleteProject(project.id)}><Trash2 size={14} />删除项目</button>
        </>; })() : (() => { const conversation = conversations.find(item => item.id === contextMenu.id); if (!conversation) return null; return <>
          <button onClick={() => editConversation(conversation)}><Pencil size={14} />编辑会话</button>
          <button onClick={() => toggleConversationPin(conversation.id)}><Pin size={14} />{conversation.isPinned ? "取消置顶" : "置顶会话"}</button>
          <button onClick={() => toggleConversationArchive(conversation.id)}><Archive size={14} />{conversation.isArchived ? "取消归档" : "归档会话"}</button>
          <button className="is-danger" onClick={() => void deleteConversation(conversation.id)}><Trash2 size={14} />删除会话</button>
        </>; })()}
      </div>}

      <div className="workbench-sidebar-bottom">
        <div ref={accountMenuRef} className={`workbench-account-menu ${myIoTMateOpen ? "is-open" : ""}`}>
          <button ref={accountTriggerRef} className="workbench-account-trigger" aria-haspopup="menu" aria-expanded={myIoTMateOpen} aria-controls={myIoTMateOpen ? "workbench-account-menu" : undefined} onClick={() => setMyIoTMateOpen(open => !open)} onKeyDown={event => { if (event.key === "ArrowUp" || event.key === "ArrowDown") { event.preventDefault(); setMyIoTMateOpen(true); } }}>
            <Settings size={20} />
            <span className="workbench-user-copy"><strong>我的 IoTMate</strong></span>
            <ChevronDown size={15} />
          </button>
          {myIoTMateOpen && <div className="workbench-account-submenu" id="workbench-account-menu">
            <div className="workbench-menu-identity"><strong>{user.username || user.email}</strong><span>{user.email}</span></div>
            <div className="workbench-account-links" role="menu" aria-label="我的 IoTMate 菜单" onKeyDown={event => {
              if (!["ArrowDown", "ArrowUp", "Home", "End", "Tab"].includes(event.key)) return;
              if (event.key === "Tab") { setMyIoTMateOpen(false); return; }
              event.preventDefault();
              const items = Array.from(event.currentTarget.querySelectorAll<HTMLButtonElement>('[role="menuitem"]'));
              const current = items.indexOf(document.activeElement as HTMLButtonElement);
              const next = event.key === "Home" ? 0 : event.key === "End" ? items.length - 1 : (current + (event.key === "ArrowUp" ? -1 : 1) + items.length) % items.length;
              items[next]?.focus();
            }}>
              <button role="menuitem" onClick={() => openSettings()}><Settings size={18} /><span>设置</span><kbd>Ctrl + ,</kbd></button>
              <button role="menuitem" onClick={() => openSettings("help")}><CircleHelp size={18} /><span>帮助</span><ChevronLeft size={16} className="workbench-help-arrow" /></button>
              <button role="menuitem" onClick={() => openSettings("about")}><Info size={18} /><span>关于</span><ChevronLeft size={16} className="workbench-help-arrow" /></button>
              {onSignOut && <button className="is-danger" role="menuitem" onClick={() => { setMyIoTMateOpen(false); onSignOut(); setMobileOpen(false); }}><LogOut size={18} /><span>退出登录</span></button>}
            </div>
          </div>}
        </div>
      </div>
    </aside>
    {mobileOpen && <button className="workbench-mobile-backdrop" aria-label="关闭侧栏遮罩" onClick={() => setMobileOpen(false)} />}

    {projectEditor && <div className="workbench-dialog-backdrop" role="presentation" onMouseDown={() => setProjectEditor(null)}><form className="workbench-dialog" onSubmit={saveProject} onMouseDown={event => event.stopPropagation()}><div className="workbench-dialog-heading"><div><span className="workbench-kicker">PROJECT</span><h2>{projectEditor.id ? "编辑项目" : "新建项目"}</h2></div><button type="button" onClick={() => setProjectEditor(null)} aria-label="关闭"><X size={17} /></button></div><label>项目名称<input autoFocus value={projectDraft.name} onChange={event => setProjectDraft(current => ({ ...current, name: event.target.value }))} placeholder="例如：Sonnet.VIP" /></label><label>工作目录 <span>可选</span><input value={projectDraft.workdir} onChange={event => setProjectDraft(current => ({ ...current, workdir: event.target.value }))} placeholder="D:\\source\\sonnet.vip" /></label><div className="workbench-dialog-actions"><button type="button" onClick={() => setProjectEditor(null)}>取消</button><button type="submit" className="is-primary">保存项目</button></div></form></div>}
    {conversationEditor && <div className="workbench-dialog-backdrop" role="presentation" onMouseDown={() => setConversationEditor(null)}><form className="workbench-dialog" onSubmit={saveConversation} onMouseDown={event => event.stopPropagation()}><div className="workbench-dialog-heading"><div><span className="workbench-kicker">CONVERSATION</span><h2>编辑会话</h2></div><button type="button" onClick={() => setConversationEditor(null)} aria-label="关闭"><X size={17} /></button></div><label>会话名称<input autoFocus value={conversationDraft} onChange={event => setConversationDraft(event.target.value)} /></label><div className="workbench-dialog-actions"><button type="button" onClick={() => setConversationEditor(null)}>取消</button><button type="submit" className="is-primary">保存名称</button></div></form></div>}

    <main className="workbench-main">
      <>
      <header className="workbench-topbar">
        <button className="workbench-menu-button" onClick={() => setMobileOpen(true)} aria-label="打开侧栏"><Menu size={18} /></button>
        <div className="workbench-title"><span className="workbench-title-dot" />{catalogOpen ? "能力商店" : poseLibraryOpen ? "中文姿势库" : libraryKind === "writing" ? "写作提示词库" : libraryKind === "image" ? "图片提示词库" : active?.title || "新会话"}</div>
      </header>

      <div className="workbench-scroll" ref={scrollRef}>
        {catalogOpen ? <CatalogPanel key={user.id} userId={user.id} onClose={() => setCatalogOpen(false)} actions={catalogActions} /> : poseLibraryOpen ? <PoseLibraryPanel model={selectedModelId} models={imageModels} onModel={setImageModel} onSelect={usePose} onClose={() => setPoseLibraryOpen(false)} /> : libraryKind ? <PromptLibraryPanel key={libraryKind} kind={libraryKind} onUse={useLibraryPrompt} onClose={() => setLibraryKind(null)} /> : <div className="workbench-content">
          {!active?.messages.length ? <div className="workbench-welcome">
            <div className="workbench-welcome-mark"><Sparkles size={23} /></div>
            <span className="workbench-kicker">IOTMATE WORKSPACE</span>
            <h1>今天想做什么？</h1>
            <p>从一句话开始。你可以在同一个会话里继续对话，也可以切换到图片生成。</p>
            <div className="workbench-starters">{starterPrompts.map(({ icon: Icon, title, prompt }) => <button key={title} onClick={() => { if (title === "生成一张图片") chooseMode("image"); setDraft(prompt); }}><span className="starter-icon"><Icon size={16} /></span><span><strong>{title}</strong><small>{prompt}</small></span><ChevronLeft size={15} /></button>)}</div>
          </div> : <div className="workbench-messages">{active.messages.map(message => { const content = visibleMessageContent(message.content); if (!content && !message.imageUrl) return null; return <article key={message.id} className={`workbench-message ${message.role === "user" ? "is-user" : "is-assistant"}`}><div className="workbench-message-avatar">{message.role === "user" ? initials(user) : <Sparkles size={15} />}</div><div className="workbench-message-body"><div className="workbench-message-meta"><strong>{message.role === "user" ? user.username || "你" : "IoTMate"}</strong><span>{formatDate(message.createdAt)}</span></div>{message.imageUrl && <img className="workbench-generated-image" src={message.imageUrl} alt={content || "生成的图片"} />}{content && <MarkdownContent content={content} />}</div></article>; })}</div>}
          {busy && <div className="workbench-thinking"><span /><span /><span />IoTMate 正在准备{busyMode === "image" ? "图片" : "回复"}…</div>}
        </div>}
      </div>

      {!catalogOpen && !poseLibraryOpen && !libraryKind && <footer className="workbench-composer-area">
        {notice && <div className="workbench-notice" role="status"><span>{notice}</span><button onClick={() => openSettings("profile")}>打开账户设置</button></div>}
        <form className="workbench-composer" onSubmit={submit}>
          {linkNeeded && <a className="workbench-domain" href="/account/" target="_blank" rel="noreferrer">登录 IoTMate 并绑定现有在线账户</a>}
          {account && <div className="workbench-domain">
            {mode === "chat" && <select aria-label="文字用途" disabled={busy} value={writing ? "write" : "chat"} onChange={e => setWriting(e.target.value === "write")}>
              <option value="chat">问答</option><option value="write">写作</option>
            </select>}
            <select aria-label="本次领域" disabled={busy} value={domain} onChange={e => setDomain(e.target.value)}>
              <option value="">默认 · {account.domains.find(item => item.id === account.user.domain)?.name}</option>
              {account.domains.map(item => <option key={item.id} value={item.id}>本次 · {item.name}</option>)}
            </select>
            {domain && <button type="button" disabled={busy} onClick={() => void saveDomain()}>设为默认</button>}
            {!busy && references !== null && <span role="status">上次参考 {references} 条资料</span>}
          </div>}
          {mode === "image" && selectedPose && <div className="workbench-pose-chip">
            <div className="workbench-pose-chip-copy"><Accessibility size={15} /><span><strong>{selectedPose.title}</strong><small>{selectedPose.includeReference ? "已附加姿势参考图" : "仅使用中文姿势描述"}</small></span></div>
            <div className="workbench-pose-chip-actions"><button type="button" onClick={() => setSelectedPose(current => current ? { ...current, includeReference: !current.includeReference } : current)}>{selectedPose.includeReference ? "改为只用描述" : "启用参考图"}</button><button type="button" onClick={() => setSelectedPose(null)} aria-label="移除姿势"><X size={14} /></button></div>
          </div>}
          <textarea value={draft} onChange={event => setDraft(event.target.value)} onKeyDown={handleComposerKeyDown} placeholder={mode === "image" ? "描述你想生成的图片…" : "给 IoTMate 发消息，模型会根据需要调用工具…"} rows={2} aria-label="消息输入框" />
          <div className="workbench-composer-footer"><span><Paperclip size={14} />{selectedModel.description}</span><div className="workbench-composer-actions"><div className="workbench-model-select"><span>{selectedModel.label}</span><ChevronDown size={14} /><select value={selectedModel.id} onChange={event => switchModel(event.target.value)} aria-label="选择模型">{visibleModels.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}</select></div>{selectedModel.reasoning.status === "supported" && mode === "chat" ? <div className="workbench-reasoning-select" title={selectedModel.reasoning.source ? `依据模型资料：${selectedModel.reasoning.source}` : "依据模型目录提供的推理能力"}><span>推理</span><select value={reasoningChoice} onChange={event => chooseReasoning(event.target.value as ReasoningChoice)} aria-label={`${selectedModel.label} 推理级别`}><option value="default">{reasoningChoiceLabel(selectedModel.reasoning)}</option>{selectedModel.reasoning.efforts.map(effort => <option key={effort} value={effort}>{reasoningEffortLabels[effort]}{effort === selectedModel.reasoning.defaultEffort ? "（默认）" : ""}</option>)}</select><ChevronDown size={13} /></div> : <div className={`workbench-reasoning-status is-${selectedModel.reasoning.status}`} title={selectedModel.reasoning.status === "unconfirmed" ? "没有找到该模型的推理档位说明；将省略 reasoning_effort 参数，使用服务默认设置。" : selectedModel.reasoning.status === "unsupported" ? "官方模型资料没有列出 reasoning_effort 参数。" : "该模型类型不使用聊天推理档位。"}><span>推理</span><small>{mode === "image" || selectedModel.reasoning.status === "not-applicable" ? "不适用" : selectedModel.reasoning.status === "unsupported" ? "不支持" : "未确认"}</small></div>}<button className="workbench-refresh-models" onClick={() => void refreshModelCatalog("server", true)} disabled={catalogBusy} aria-label="刷新模型目录" title="刷新模型目录"><RefreshCw size={14} className={catalogBusy ? "is-spinning" : ""} /></button><div className="workbench-key-status is-connected"><KeyRound size={14} /><span>服务器已连接</span></div><button type="submit" className="workbench-send" disabled={busy || !draft.trim()} aria-label="发送"><Send size={16} /></button></div></div>
        </form>
        <p className="workbench-disclaimer">IoTMate 可能会出错，请核对重要信息。按 Enter 发送，Shift + Enter 换行。</p>
      </footer>}
      </>
    </main>
    </>}
  </div>;
}
