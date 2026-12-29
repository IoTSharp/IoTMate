import { type ReactNode, useRef } from "react";
import { ArrowLeft, ChevronLeft, ChevronRight, Search, X } from "lucide-react";
import "./library.css";

type Props = {
  title: string; description: string;
  search: string; onSearch: (value: string) => void;
  categories: string[]; category: string; onCategory: (value: string) => void;
  total: number; page: number; pages: number; pageSize: number;
  onPage: (value: number) => void; onPageSize: (value: number) => void;
  busy: boolean; error: string; onRetry: () => void; onClose: () => void;
  toolbar?: ReactNode; children: ReactNode;
};

export default function LibraryBrowser(props: Props) {
  const root = useRef<HTMLElement>(null);
  const goToPage = (page: number) => {
    props.onPage(page);
    root.current?.closest(".workbench-scroll")?.scrollTo({ top: 0, behavior: "instant" });
  };
  const firstPage = Math.max(1, Math.min(props.page - 2, props.pages - 4));
  const pageNumbers = Array.from({ length: Math.min(5, props.pages) }, (_, index) => firstPage + index);
  return <section className="library-browser" aria-label={props.title} ref={root}>
    <button type="button" className="library-back" onClick={props.onClose}><ArrowLeft size={15} />返回会话</button>
    <header className="library-heading">
      <div><h1>{props.title}</h1><p>{props.description}</p></div>
      <div className="library-search"><Search size={17} /><input aria-label={`搜索${props.title}`} placeholder="在当前分类中搜索" value={props.search} onChange={event => props.onSearch(event.target.value)} />{props.search && <button type="button" onClick={() => props.onSearch("")} aria-label="清除搜索"><X size={16} /></button>}</div>
    </header>
    <div className="library-layout">
      <nav className="library-categories" aria-label={`${props.title}分类`}>
        <h2>浏览分类</h2>
        {["", ...props.categories].map(category => <button type="button" key={category} aria-pressed={category === props.category} className={category === props.category ? "is-active" : ""} onClick={() => props.onCategory(category)}>{category || "全部"}<ChevronRight size={14} /></button>)}
      </nav>
      <div className="library-results">
        <div className="library-toolbar">
          <p role="status">{props.category || "全部内容"}<span>共 {props.total} 项</span></p>
          <label>每页<select aria-label="每页数量" value={props.pageSize} onChange={event => props.onPageSize(Number(event.target.value))}>{[3, 6, 12].map(size => <option key={size} value={size}>{size} 项</option>)}</select></label>
        </div>
        {props.toolbar}
        <div aria-busy={props.busy} className="library-content">
          {props.error ? <div className="library-empty" role="alert"><p>{props.error}</p><button type="button" onClick={props.onRetry}>重新加载</button></div>
            : props.busy ? <div className="library-empty" role="status">正在加载内容…</div>
              : props.total === 0 ? <div className="library-empty"><h2>没有匹配的内容</h2><p>换一个分类，或清除搜索后继续浏览。</p><button type="button" onClick={() => { props.onSearch(""); props.onCategory(""); }}>查看全部</button></div> : props.children}
        </div>
        <nav className="library-pagination" aria-label={`${props.title}分页`}>
          <span>第 {props.page} / {props.pages} 页</span>
          <div><button type="button" aria-label="上一页" disabled={props.busy || props.page <= 1} onClick={() => goToPage(props.page - 1)}><ChevronLeft size={16} />上一页</button>
            {pageNumbers.map(page => <button type="button" key={page} aria-label={`第 ${page} 页`} aria-current={props.page === page ? "page" : undefined} disabled={props.busy} onClick={() => goToPage(page)}>{page}</button>)}
            <button type="button" aria-label="下一页" disabled={props.busy || props.page >= props.pages} onClick={() => goToPage(props.page + 1)}>下一页<ChevronRight size={16} /></button></div>
        </nav>
      </div>
    </div>
  </section>;
}
