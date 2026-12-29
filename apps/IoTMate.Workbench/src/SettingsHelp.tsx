import { KeyRound } from "lucide-react";
import { gatewayBaseUrl } from "./lib/sonnetApi";

const topics = [
  ["start", "快速开始"], ["chat", "文字对话"], ["images", "图片与姿势"], ["libraries", "浏览提示词库"],
  ["history", "项目与会话"], ["account", "账户与接口"], ["shortcuts", "快捷键"], ["troubleshooting", "常见问题"],
] as const;

export default function SettingsHelp({ onKeys }: { onKeys: () => void }) {
  const jump = (id: string) => {
    const target = document.getElementById(`manual-${id}`);
    target?.scrollIntoView({ block: "start", behavior: "instant" });
    target?.focus({ preventScroll: true });
  };
  return <article className="settings-manual" aria-label="IoTMate 使用手册">
    <p className="settings-description">从第一次对话到图片创作，按下面的步骤开始使用 IoTMate。</p>
    <nav className="settings-manual-toc" aria-label="使用手册目录">{topics.map(([id, title]) => <button type="button" key={id} onClick={() => jump(id)}>{title}</button>)}</nav>

    <section aria-labelledby="manual-start"><h2 id="manual-start" tabIndex={-1}>快速开始</h2>
      <ol><li>使用 Sonnet 账户登录，进入工作台。</li><li>点击侧栏“新建会话”，在输入框写下问题或创作需求。</li><li>在输入框下方选择模型，再点击发送。</li><li>回答和生成图片会保存在当前会话中，之后可从“最近会话”继续。</li></ol>
      <p>也可以先打开“写作”“图片”或“姿势”，浏览分类、选择内容，再回到会话补充需求。</p>
    </section>

    <section aria-labelledby="manual-chat"><h2 id="manual-chat" tabIndex={-1}>文字对话</h2>
      <p>把目标、背景和期望格式一起写清楚，例如“把这段产品说明改成三条简短卖点”。需要修改回答时，在同一会话中补充要求。</p>
      <p>下方模型选择器决定下一次请求使用的模型。只有目录确认支持推理档位时才显示对应选项；“默认”会使用服务端默认设置。模型列表不完整时，可以点击模型旁的刷新按钮。</p>
    </section>

    <section aria-labelledby="manual-images"><h2 id="manual-images" tabIndex={-1}>图片与姿势</h2>
      <ol><li>打开“图片”，选择一个提示词；或打开“姿势”，按动作分类选择参考。</li><li>“使用姿势＋参考图”会同时附加动作描述和姿势图；“只使用姿势描述”只添加文字。</li><li>在会话中补充人物、服装、背景、构图等要求，选择图片模型后发送。</li></ol>
      <p>选择姿势会保留已有草稿。输入框上方可以启用或关闭参考图、移除姿势；重新选择会替换当前姿势。参考图请求保留你选择的图片模型，实际模型权限由当前账户的服务决定。</p>
      <p>姿势图片目前按 1024×1536 竖图生成。姿势提供动作参考，不保证人物身份、服装细节或关节位置完全一致。人物/商品图片上传、局部修改和版本恢复尚未开放。</p>
    </section>

    <section aria-labelledby="manual-libraries"><h2 id="manual-libraries" tabIndex={-1}>浏览提示词库</h2>
      <p>写作、图片和姿势库都可以先按分类浏览，再搜索当前分类。每页可选 3、6 或 12 项，使用页码或“上一页／下一页”翻页。切换分类、搜索条件或每页数量会回到第一页。</p>
      <p>展开“查看完整提示词”可阅读全文，点击“使用提示词”会将内容填入会话输入框。请把模板里的占位内容改成自己的需求后再发送。“原始来源”可查看模板出处。预览图暂时无法加载时，提示词仍可使用。</p>
    </section>

    <section aria-labelledby="manual-history"><h2 id="manual-history" tabIndex={-1}>项目与会话</h2>
      <p>使用会话右侧菜单或鼠标右键重命名、置顶、归档或删除会话。创建项目后，可以将会话拖入项目归类。归档内容可在“设置 → 已归档”中恢复。</p>
      <p>会话正文和生成图片保存在服务器；项目归类、置顶和归档偏好保存在当前浏览器。更换浏览器或清除站点数据后，这些本地整理状态不会自动同步。请使用 IoTMate Client 打开本地项目，网页无法直接读写本地文件。</p>
    </section>

    <section aria-labelledby="manual-account"><h2 id="manual-account" tabIndex={-1}>账户与接口</h2>
      <p>“账户与会话”用于查看账户信息和会话状态。“充值与订单”用于查看支付方式及订单，“兑换码”用于提交兑换码；操作前请核对账户与金额。</p>
      <p>在 IoTMate 页面中对话和生图无需手动粘贴 API Key。外部应用接入时，在“API Key”页面创建或管理密钥，并使用该页显示的接口地址。</p>
      <p className="settings-manual-endpoint">当前接口地址：<code>{gatewayBaseUrl()}</code></p>
      <button type="button" className="settings-manual-action" onClick={onKeys}><KeyRound size={15} />管理 API Key</button>
    </section>

    <section aria-labelledby="manual-shortcuts"><h2 id="manual-shortcuts" tabIndex={-1}>快捷键</h2>
      <dl className="settings-shortcuts"><div><dt><kbd>Enter</kbd></dt><dd>发送消息</dd></div><div><dt><kbd>Shift + Enter</kbd></dt><dd>在输入框内换行</dd></div><div><dt><kbd>Ctrl / ⌘ + ,</kbd></dt><dd>打开设置</dd></div></dl>
      <p>在“设置 → 常规”调整默认模型，在“外观”切换主题。设置中修改的模型偏好会用于后续请求。</p>
    </section>

    <section aria-labelledby="manual-troubleshooting"><h2 id="manual-troubleshooting" tabIndex={-1}>常见问题</h2>
      <h3>发送按钮不可用</h3><p>先输入内容，并等待当前生成完成。使用姿势参考图时，回到会话后还需要写明人物、服装或场景需求。</p>
      <h3>提示“生成结果暂未确认”</h3><p>先刷新并查看会话里是否已有图片，再决定是否重新发送，避免重复生成。服务不会自动重试这类不确定请求。</p>
      <h3>模型拒绝请求或额度不足</h3><p>核对当前模型、账户额度和服务权限，按页面提示处理。更换模型不会自动保证权限或额度可用。</p>
      <h3>更新后页面看起来没有变化</h3><p>刷新页面后，在“关于”查看工作台版本和发布标识；需要反馈问题时，可附上版本信息和页面提示，方便定位。</p>
    </section>
  </article>;
}
