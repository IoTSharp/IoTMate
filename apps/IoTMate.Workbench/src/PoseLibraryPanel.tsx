import { useEffect, useState } from "react";
import LibraryBrowser from "./LibraryBrowser";

export type PoseSelection = {
  id: string; title: string; category: string; description: string; prompt: string;
  referenceImageUrl: string; includeReference: boolean;
  groupId?: string; angle?: string; series?: string; sourceUrl?: string; originalUrl?: string;
};
type PoseItem = Omit<PoseSelection, "includeReference">;
type Props = {
  onSelect: (pose: PoseSelection) => void; onClose: () => void;
  model: string; models: Array<{ id: string; label: string }>; onModel: (model: string) => void;
};

export default function PoseLibraryPanel({ onSelect, onClose, model, models, onModel }: Props) {
  const [search, setSearch] = useState("");
  const [category, setCategory] = useState("");
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(3);
  const [items, setItems] = useState<PoseItem[]>([]);
  const [busy, setBusy] = useState(true);
  const [error, setError] = useState("");
  const [reload, setReload] = useState(0);
  const [angles, setAngles] = useState<Record<string, string>>({});
  useEffect(() => {
    const controller = new AbortController();
    const load = async () => {
      setBusy(true); setError("");
      try {
        const response = await fetch("/api/iotmate/pose-library", { credentials: "include", headers: { Accept: "application/json" }, signal: AbortSignal.any([controller.signal, AbortSignal.timeout(20000)]) });
        const body = await response.json().catch(() => null);
        if (!response.ok) throw new Error(body?.message || `姿势库请求失败（${response.status}）`);
        if (!controller.signal.aborted) setItems(body.items as PoseItem[]);
      } catch (reason) {
        if (!controller.signal.aborted) setError(reason instanceof Error ? reason.message : "姿势库暂时无法加载。");
      } finally { if (!controller.signal.aborted) setBusy(false); }
    };
    void load();
    return () => controller.abort();
  }, [reload]);
  const categories = [...new Set(items.map(item => item.category))];
  const query = search.trim().toLowerCase();
  const matched = items.filter(item => (!category || item.category === category) && (!query || `${item.title} ${item.category} ${item.description} ${item.series || ""}`.toLowerCase().includes(query)));
  const grouped = new Map<string, PoseItem[]>();
  matched.forEach(item => { const key = item.groupId || item.id; grouped.set(key, [...(grouped.get(key) || []), item]); });
  const filtered = [...grouped.entries()].map(([key, variants]) => ({ key, variants, item: variants.find(item => item.id === angles[key]) || variants.find(item => item.angle === "正面") || variants[0] }));
  const pages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const currentPage = Math.min(page, pages);
  const visible = filtered.slice((currentPage - 1) * pageSize, currentPage * pageSize);
  return <LibraryBrowser title="中文姿势库" description="按动作浏览参考图，选一个姿势继续创作。" search={search} onSearch={value => { setSearch(value); setPage(1); }} categories={categories} category={category} onCategory={value => { setCategory(value); setPage(1); }} total={filtered.length} page={currentPage} pages={pages} pageSize={pageSize} onPage={setPage} onPageSize={value => { setPageSize(value); setPage(1); }} busy={busy} error={error} onRetry={() => setReload(value => value + 1)} onClose={onClose}
    toolbar={<div className="library-model"><label>图片模型<select aria-label="姿势图片模型" value={model} onChange={event => onModel(event.target.value)}>{models.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label><span>参考图将随所选模型提交，选择姿势会保留已有描述。</span></div>}>
    <div className="library-gallery is-pose">
      {visible.map(({ key, variants, item }) => <article className="library-item" key={key}>
        <div className="library-preview is-pose"><img src={item.referenceImageUrl} alt={item.title} loading="lazy" referrerPolicy="no-referrer" /></div>
        <div className="library-item-body"><span className="library-item-category">{item.category}</span><h2>{item.title}</h2><p>{item.description}</p>
          {variants.length > 1 && <label>视角 <select aria-label={`${item.title}的视角`} value={item.id} onChange={event => setAngles(previous => ({ ...previous, [key]: event.target.value }))}>{variants.map(variant => <option key={variant.id} value={variant.id}>{variant.angle}</option>)}</select></label>}
          {item.sourceUrl && <p><a href={item.originalUrl || item.sourceUrl} target="_blank" rel="noopener noreferrer">在来源站查看参考图</a> · POSE-DB-01</p>}
          <details><summary>查看动作描述</summary><p>{item.prompt}</p></details>
          <div className="library-item-actions"><button type="button" className="is-primary" onClick={() => onSelect({ ...item, includeReference: true })}>使用姿势＋参考图</button><button type="button" onClick={() => onSelect({ ...item, includeReference: false })}>只使用姿势描述</button></div>
        </div>
      </article>)}
    </div>
  </LibraryBrowser>;
}
