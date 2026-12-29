import { useEffect, useState } from "react";
import { ExternalLink, Image as ImageIcon } from "lucide-react";
import LibraryBrowser from "./LibraryBrowser";

export type PromptLibraryKind = "writing" | "image";
type PromptLibraryItem = {
  id: string; kind: PromptLibraryKind; title: string; description: string; prompt: string;
  category: string; source: string; sourceUrl: string; previewImageUrl?: string | null;
};
type PromptLibraryResponse = { items: PromptLibraryItem[]; total: number; page: number; pages: number; categories: string[] };
type Props = { kind: PromptLibraryKind; onUse: (prompt: string) => void; onClose: () => void };

function Preview({ item }: { item: PromptLibraryItem }) {
  const [failed, setFailed] = useState(false);
  const [loaded, setLoaded] = useState(false);
  useEffect(() => {
    if (!item.previewImageUrl || loaded || failed) return;
    const timer = window.setTimeout(() => setFailed(true), 10000);
    return () => window.clearTimeout(timer);
  }, [item.previewImageUrl, loaded, failed]);
  return <div className="library-preview is-image">{item.previewImageUrl && !failed ? <><img src={item.previewImageUrl} alt={item.title} onLoad={() => setLoaded(true)} onError={() => setFailed(true)} />{!loaded && <span className="library-preview-loading">正在加载预览…</span>}</> : <div className="library-preview-unavailable"><ImageIcon size={28} /><span>暂无预览，仍可查看和使用提示词</span></div>}</div>;
}

export default function PromptLibraryPanel({ kind, onUse, onClose }: Props) {
  const title = kind === "writing" ? "写作提示词库" : "图片提示词库";
  const [search, setSearch] = useState("");
  const [category, setCategory] = useState("");
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(6);
  const [result, setResult] = useState<PromptLibraryResponse>({ items: [], total: 0, page: 1, pages: 1, categories: [] });
  const [busy, setBusy] = useState(true);
  const [error, setError] = useState("");
  const [reload, setReload] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    const load = async () => {
      setBusy(true); setError("");
      try {
        const params = new URLSearchParams({ kind, page: String(page), pageSize: String(pageSize) });
        if (search.trim()) params.set("search", search.trim());
        if (category) params.set("category", category);
        const response = await fetch(`/api/iotmate/prompt-library?${params}`, { credentials: "include", headers: { Accept: "application/json" }, signal: AbortSignal.any([controller.signal, AbortSignal.timeout(20000)]) });
        const body = await response.json().catch(() => null);
        if (!response.ok) throw new Error(body?.message || `提示词库请求失败（${response.status}）`);
        if (!controller.signal.aborted) setResult(body as PromptLibraryResponse);
      } catch (reason) {
        if (!controller.signal.aborted) setError(reason instanceof Error ? reason.message : "提示词库暂时无法加载。");
      } finally { if (!controller.signal.aborted) setBusy(false); }
    };
    const timer = window.setTimeout(() => void load(), search ? 250 : 0);
    return () => { window.clearTimeout(timer); controller.abort(); };
  }, [category, kind, page, pageSize, search, reload]);
  return <LibraryBrowser title={title} description={kind === "image" ? "从预览和分类中找灵感，再把提示词带入创作。" : "按写作任务找到模板，查看内容后直接使用。"} search={search} onSearch={value => { setSearch(value); setPage(1); }} categories={result.categories} category={category} onCategory={value => { setCategory(value); setPage(1); }} total={result.total} page={result.page} pages={result.pages} pageSize={pageSize} onPage={setPage} onPageSize={value => { setPageSize(value); setPage(1); }} busy={busy} error={error} onRetry={() => setReload(value => value + 1)} onClose={onClose}>
    <div className={`library-gallery is-${kind}`}>
      {result.items.map(item => <article className="library-item" key={item.id}>
        {kind === "image" && <Preview item={item} />}
        <div className="library-item-body"><span className="library-item-category">{item.category}</span><h2>{item.title}</h2><p>{item.description}</p>
          <details><summary>查看完整提示词</summary><p>{item.prompt}</p></details>
          <div className="library-item-actions"><button type="button" className="is-primary" onClick={() => onUse(item.prompt)}>使用提示词</button><a href={item.sourceUrl} target="_blank" rel="noreferrer" title={item.source}>原始来源<ExternalLink size={13} /></a></div>
        </div>
      </article>)}
    </div>
  </LibraryBrowser>;
}
