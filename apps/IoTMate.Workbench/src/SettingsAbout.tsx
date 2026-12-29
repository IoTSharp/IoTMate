import { useState } from "react";
import { ArrowUpRight, Copy } from "lucide-react";
import { buildInfo } from "./buildInfo";
import { isClientSurface } from "./lib/nativeBridge";

export default function SettingsAbout() {
  const [copyStatus, setCopyStatus] = useState("");
  const clientMode = isClientSurface();
  const runtime = clientMode ? "桌面客户端工作台" : "网页工作台";
  const builtAt = new Intl.DateTimeFormat("zh-CN", { timeZone: "Asia/Shanghai", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", second: "2-digit", hour12: false }).format(new Date(buildInfo.builtAt));
  const copyVersion = async () => {
    try {
      await navigator.clipboard.writeText(`IoTMate ${runtime}\n工作台版本：${buildInfo.version}\n发布标识：${buildInfo.release}\n基线提交：${buildInfo.commit || "未提供"}\n构建时间：${builtAt}（北京时间）`);
      setCopyStatus("版本信息已复制。");
    } catch { setCopyStatus("无法自动复制，请直接选择下方版本信息复制。"); }
  };
  return <div className="settings-about">
    <section className="settings-about-product" aria-label="程序介绍"><img src="/assets/brand/iotmate-mark.svg" alt="" /><div><h2>IoTMate</h2><p>面向日常工作与内容创作的 AI 工作台，在同一会话中完成文字对话、图片生成、提示词使用与姿势参考创作。</p></div></section>
    <section className="settings-section" aria-labelledby="about-version"><h2 id="about-version">程序与版本</h2>
      <dl className="settings-build-details">
        <div><dt>程序名称</dt><dd>IoTMate</dd></div>
        <div><dt>运行环境</dt><dd>{runtime}</dd></div>
        <div><dt>工作台版本</dt><dd data-testid="app-version">{buildInfo.version}</dd></div>
        <div><dt>发布标识</dt><dd data-testid="app-release">{buildInfo.release}</dd></div>
        <div><dt>构建时间</dt><dd><time dateTime={buildInfo.builtAt}>{builtAt}（北京时间）</time></dd></div>
        <div><dt>基线提交</dt><dd data-testid="app-commit">{buildInfo.commit ? <code>{buildInfo.commit.slice(0, 12)}</code> : "未提供"}</dd></div>
      </dl>
      <button type="button" className="settings-manual-action" onClick={() => void copyVersion()}><Copy size={15} />复制版本信息</button><p className="settings-copy-status" role="status">{copyStatus}</p>
      <p className="settings-description">以上为当前工作台界面的构建信息。网页发布和桌面安装包可能使用不同版本。</p>
    </section>
    {!clientMode && <section className="settings-section"><h2>了解 IoTMate</h2><div className="settings-about-links"><a href="/about" target="_blank" rel="noreferrer">产品介绍<ArrowUpRight size={15} /></a><a href="/download" target="_blank" rel="noreferrer">客户端与下载<ArrowUpRight size={15} /></a><a href="/docs/" target="_blank" rel="noreferrer">使用文档<ArrowUpRight size={15} /></a></div></section>}
  </div>;
}
