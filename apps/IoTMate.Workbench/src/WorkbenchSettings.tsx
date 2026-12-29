import { useEffect, useRef, useState, type ReactNode } from "react";
import { Archive, ArrowLeft, Check, CircleHelp, CircleUserRound, CloudDownload, Image, Info, KeyRound, Palette, Search, Settings, TicketPercent, WalletCards, X } from "lucide-react";
import AccountPanel, { type AccountTab } from "./AccountPanel";
import { type SonnetUser } from "./lib/sonnetApi";
import { iotmateThemes, type IoTMateThemeId } from "./themes";
import SettingsHelp from "./SettingsHelp";
import SettingsAbout from "./SettingsAbout";

export type SettingsSection = AccountTab | "general" | "appearance" | "archived" | "help" | "about";

const groups = [
  { label: "个人", items: [
    { id: "general", label: "常规", icon: Settings },
    { id: "appearance", label: "外观", icon: Palette },
    { id: "archived", label: "已归档", icon: Archive },
  ] },
  { label: "账户与服务", items: [
    { id: "profile", label: "账户与会话", icon: CircleUserRound },
    { id: "payment", label: "充值与订单", icon: WalletCards },
    { id: "redeem", label: "兑换码", icon: TicketPercent },
    { id: "keys", label: "API Key", icon: KeyRound },
  ] },
  { label: "支持与信息", items: [{ id: "help", label: "帮助", icon: CircleHelp }, { id: "about", label: "关于", icon: Info }] },
] as const;

type ArchivedItem = { id: string; title: string; kind: "project" | "conversation" };
type Model = { id: string; label: string };
type Props = {
  section: SettingsSection;
  onSection: (section: SettingsSection) => void;
  onClose: () => void;
  user: SonnetUser;
  onUser: (user: SonnetUser | null) => void;
  themeId: IoTMateThemeId;
  onTheme: (theme: IoTMateThemeId) => void;
  chatModels: Model[];
  imageModels: Model[];
  chatModel: string;
  imageModel: string;
  onChatModel: (id: string) => void;
  onImageModel: (id: string) => void;
  archived: ArchivedItem[];
  onRestore: (item: ArchivedItem) => void;
};

function Row({ title, description, children }: { title: string; description: string; children: ReactNode }) {
  return <div className="settings-row"><div className="settings-row-copy"><strong>{title}</strong><p>{description}</p></div><div className="settings-row-control">{children}</div></div>;
}

export default function WorkbenchSettings(props: Props) {
  const { section, onSection, onClose, user } = props;
  const [query, setQuery] = useState("");
  const [archiveQuery, setArchiveQuery] = useState("");
  const contentRef = useRef<HTMLDivElement>(null);
  useEffect(() => { contentRef.current?.scrollTo({ top: 0 }); }, [section]);
  const matchingGroups = groups.map(group => ({ ...group, items: group.items.filter(item => item.label.toLowerCase().includes(query.trim().toLowerCase())) }));
  const title = groups.flatMap(group => [...group.items]).find(item => item.id === section)?.label || "设置";
  const accountSection = section === "profile" || section === "payment" || section === "redeem" || section === "keys";
  const archived = props.archived.filter(item => item.title.toLowerCase().includes(archiveQuery.trim().toLowerCase()));

  return <section className="workbench-settings-page" aria-label="IoTMate 设置">
    <aside className="settings-navigation">
      <button className="settings-back" onClick={onClose}><ArrowLeft size={17} />返回工作台</button>
      <label className="settings-search"><Search size={17} /><input type="search" value={query} onChange={event => setQuery(event.target.value)} placeholder="搜索设置" aria-label="搜索设置" />{query && <button aria-label="清除设置搜索" onClick={() => setQuery("")}><X size={14} /></button>}</label>
      <nav aria-label="设置分类">
        {matchingGroups.map(group => group.items.length > 0 && <div className="settings-navigation-group" key={group.label}><h2>{group.label}</h2>{group.items.map(({ id, label, icon: Icon }) => <button key={id} aria-current={section === id ? "page" : undefined} onClick={() => onSection(id)}><Icon size={18} /><span>{label}</span></button>)}</div>)}
        {matchingGroups.every(group => !group.items.length) && <p className="settings-search-empty" role="status">没有匹配的设置，试试“账户”或“外观”。</p>}
      </nav>
      <div className="settings-navigation-footer">IoTMate<span>{user.username || user.email}</span></div>
    </aside>

    <div className="settings-content-scroll" ref={contentRef}>
      <div className="settings-content">
        <header className="settings-content-heading"><h1>{title}</h1><button onClick={onClose} aria-label="关闭设置，返回工作台"><X size={20} /></button></header>
        {section === "general" && <>
          <section className="settings-section"><h2>工作台</h2><div className="settings-group">
            <Row title="文字对话模型" description="新会话使用的文字模型，也可在对话中随时切换。"><select aria-label="默认文字模型" value={props.chatModel} onChange={event => props.onChatModel(event.target.value)}>{props.chatModels.map(model => <option key={model.id} value={model.id}>{model.label}</option>)}</select></Row>
            <Row title="图片生成模型" description="切换到图片生成时使用的模型。"><select aria-label="默认图片模型" value={props.imageModel} onChange={event => props.onImageModel(event.target.value)}>{props.imageModels.map(model => <option key={model.id} value={model.id}>{model.label}</option>)}</select></Row>
            <Row title="界面主题" description="选择适合你的工作台配色。"><button onClick={() => onSection("appearance")}>{iotmateThemes.find(theme => theme.id === props.themeId)?.label}<Palette size={15} /></button></Row>
          </div></section>
          <section className="settings-section"><h2>会话管理</h2><div className="settings-group">
            <Row title="已归档项目与会话" description="查看已收起的内容，恢复后会重新显示在侧栏。"><button onClick={() => onSection("archived")}>管理归档<Archive size={15} /></button></Row>
            <Row title="项目与会话偏好" description="项目归类、置顶和归档状态保存在当前浏览器，切换浏览器不会自动同步。"><span>当前浏览器</span></Row>
            <Row title="同步到云端" description="云端资料可以取回到客户端；客户端新建或修改的会话、生成数据和项目暂不上传。"><button className="settings-disabled-control" type="button" disabled title="同步功能暂未开放"><CloudDownload size={15} />暂未开放</button></Row>
          </div></section>
          <section className="settings-section"><h2>账户</h2><div className="settings-group"><Row title={user.username || "IoTMate 账户"} description={user.email}><button onClick={() => onSection("profile")}>管理账户<CircleUserRound size={15} /></button></Row></div></section>
        </>}
        {section === "appearance" && <section className="settings-section"><h2>界面主题</h2><p className="settings-description">选择一种配色，立即应用到工作台。</p><div className="settings-theme-grid">{iotmateThemes.map(theme => <button className={`settings-theme ${props.themeId === theme.id ? "is-selected" : ""}`} key={theme.id} aria-pressed={props.themeId === theme.id} aria-label={`切换到${theme.label}主题`} onClick={() => props.onTheme(theme.id)}><span className="settings-theme-preview" style={{ background: `${theme.swatch}` }}><span style={{ background: theme.canvas, color: theme.ink }}><Image size={20} /><span style={{ background: theme.accent }} /></span></span><span className="settings-theme-name"><strong>{theme.label}</strong>{props.themeId === theme.id && <Check size={17} />}</span><small>{theme.detail}</small></button>)}</div></section>}
        {section === "archived" && <section className="settings-section"><h2>项目与会话</h2><p className="settings-description">归档会隐藏侧栏中的内容。恢复项目后，项目内未归档的会话也会重新显示。</p><label className="settings-search settings-archive-search"><Search size={16} /><input type="search" placeholder="搜索归档内容" aria-label="搜索归档内容" value={archiveQuery} onChange={event => setArchiveQuery(event.target.value)} /></label>{archived.length ? <div className="settings-group">{archived.map(item => <Row key={`${item.kind}-${item.id}`} title={item.title} description={item.kind === "project" ? "已归档项目" : "已归档会话"}><button onClick={() => props.onRestore(item)}>恢复</button></Row>)}</div> : <div className="settings-empty"><Archive size={28} /><h3>{archiveQuery ? "没有匹配的归档内容" : "暂无归档内容"}</h3><p>{archiveQuery ? "换个关键词再试试。" : "在侧栏的项目或会话菜单中选择“归档”，即可在这里管理。"}</p></div>}</section>}
        {accountSection && <AccountPanel open presentation="embedded" initialTab={section} user={user} onUser={props.onUser} onClose={onClose} />}
        {section === "help" && <SettingsHelp onKeys={() => onSection("keys")} />}
        {section === "about" && <SettingsAbout />}
      </div>
    </div>
  </section>;
}
