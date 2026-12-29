import { Bookmark, ExternalLink, RefreshCw } from "lucide-react";
import { useEffect, useMemo, useState } from "react";

type StudioCatalogItem = {
  id: string;
  kind: "capability" | "agent" | "model" | "research" | string;
  integration: "embedded" | "marketplace" | "research" | string;
  name: string;
  provider: string;
  summary: string;
  capabilities: string[];
  availability: "built_in" | "online" | "local" | "preview" | "research_only" | string;
  evidenceLevel: "built_in" | "published_api" | "product_available" | "configured" | "open_source" | "open_weight" | "author_eval" | "preview" | "research_only" | string;
  license: string;
  sourceUrl?: string | null;
  enabledByDefault: boolean;
  runtime?: string | null;
};

type Props = {
  userId: number | string;
  onClose: () => void;
  actions: Partial<Record<string, { label: string; run: () => void }>>;
};

const savedKey = (userId: number | string) => `iotmate.studio.catalog.saved.${userId}`;
const statusLabel: Record<string, string> = {
  built_in: "已内置",
  online: "上游在线服务",
  local: "可自行部署",
  preview: "预览",
  research_only: "研究记录",
};
const evidenceLabel: Record<string, string> = {
  built_in: "产品已实现",
  published_api: "已发布 API",
  open_source: "开源项目",
  open_weight: "开放权重",
  author_eval: "作者评测",
  preview: "预览状态",
  research_only: "研究资料",
  configured: "扩展可配置",
  product_available: "产品可用",
};
const kindLabel: Record<string, string> = { capability: "能力", model: "模型", agent: "Agent", research: "研究", provider: "供应商", tool: "工具" };
const filters = [["all", "全部"], ["embedded", "已内置"], ["marketplace", "商店条目"], ["research", "研究记录"], ["saved", "我的收藏"]] as const;

const readSaved = (userId: number | string) => {
  try {
    const raw = JSON.parse(localStorage.getItem(savedKey(userId)) || "[]");
    return Array.isArray(raw) ? raw.filter((item): item is string => typeof item === "string") : [];
  } catch {
    return [];
  }
};

export default function CatalogPanel({ userId, onClose, actions }: Props) {
  const [items, setItems] = useState<StudioCatalogItem[]>([]);
  const [saved, setSaved] = useState<string[]>(() => readSaved(userId));
  const [filter, setFilter] = useState<(typeof filters)[number][0]>("all");
  const [search, setSearch] = useState("");
  const [busy, setBusy] = useState(true);
  const [error, setError] = useState("");

  const load = async () => {
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/iotmate/catalog", { credentials: "include", headers: { Accept: "application/json", "X-IoTMate-Request": "1" }, signal: AbortSignal.timeout(20000) });
      if (!response.ok) throw new Error(`目录读取失败（${response.status}）`);
      const body = await response.json() as { items?: StudioCatalogItem[] };
      setItems(Array.isArray(body.items) ? body.items : []);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "目录读取失败，请稍后重试。");
    } finally {
      setBusy(false);
    }
  };

  useEffect(() => { void load(); }, [userId]);

  const visibleItems = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    return items.filter(item => {
      const inFilter = filter === "all" || (filter === "saved" ? saved.includes(item.id) : item.integration === filter);
      return inFilter && (!query || [item.name, item.provider, item.summary, ...item.capabilities].join(" ").toLocaleLowerCase().includes(query));
    });
  }, [filter, items, saved, search]);

  const toggleSaved = (id: string) => {
    const next = saved.includes(id) ? saved.filter(value => value !== id) : [...saved, id];
    try {
      localStorage.setItem(savedKey(userId), JSON.stringify(next));
      setSaved(next);
    } catch {
      setError("无法在当前设备保存收藏。");
    }
  };

  return <section className="studio-catalog" aria-labelledby="studio-catalog-title">
    <header className="studio-catalog-heading">
      <div><h1 id="studio-catalog-title">能力商店</h1><p>查找 IoTMate 内置能力，以及每日简报中的模型、Agent 和工具。</p></div>
      <div className="studio-catalog-heading-actions"><button type="button" onClick={() => void load()} disabled={busy} aria-label="刷新能力目录" title="刷新能力目录"><RefreshCw size={16} className={busy ? "is-spinning" : ""} /></button><button type="button" onClick={onClose}>返回工作台</button></div>
    </header>
    <input className="studio-catalog-search" type="search" aria-label="搜索能力目录" placeholder="搜索名称、供应商或能力" value={search} onChange={event => setSearch(event.target.value)} />
    <div className="studio-catalog-filters" role="group" aria-label="能力目录筛选">
      {filters.map(([value, label]) => <button key={value} type="button" aria-pressed={filter === value} className={filter === value ? "is-active" : ""} onClick={() => setFilter(value)}>{label}</button>)}
    </div>
    {error && <div className="studio-catalog-error" role="status">{error}</div>}
    {!busy && !visibleItems.length && !error && <div className="studio-catalog-empty">没有符合条件的条目。</div>}
    {busy && !items.length && <p role="status">正在读取能力目录…</p>}
    <div className="studio-catalog-grid" aria-busy={busy}>{visibleItems.map(item => {
      const action = item.integration === "embedded" || (item.integration === "marketplace" && item.kind === "model")
        ? actions[item.id]
        : undefined;
      const isSaved = saved.includes(item.id);
      return <article className={`studio-catalog-card ${item.integration}`} key={item.id}>
        <div className="studio-catalog-card-top"><span className={`studio-catalog-status is-${item.availability}`}>{statusLabel[item.availability] || item.availability}</span><span className="studio-catalog-kind">{kindLabel[item.kind] || item.kind}</span></div>
        <h2>{item.name}</h2><p className="studio-catalog-provider">{item.provider}</p><p className="studio-catalog-summary">{item.summary}</p>
        <div className="studio-catalog-tags">{item.capabilities.slice(0, 5).map(capability => <span key={capability}>{capability}</span>)}</div>
        <div className="studio-catalog-evidence"><span>{evidenceLabel[item.evidenceLevel] || item.evidenceLevel}</span><span>{item.license}</span></div>
        <footer>
          {action && <button type="button" onClick={action.run}>{action.label}</button>}
          {item.sourceUrl?.startsWith("https://") && <a href={item.sourceUrl} target="_blank" rel="noreferrer">查看来源 <ExternalLink size={13} /></a>}
          <button type="button" className="studio-catalog-save" aria-pressed={isSaved} onClick={() => toggleSaved(item.id)}><Bookmark size={14} />收藏</button>
        </footer>
      </article>;
    })}</div>
  </section>;
}
