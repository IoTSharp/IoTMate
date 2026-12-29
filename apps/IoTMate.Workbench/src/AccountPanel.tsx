import { FormEvent, useEffect, useRef, useState } from "react";
import { Copy, LogOut, Menu, RefreshCw, X } from "lucide-react";
import { AccountError, CheckoutInfo, gatewayBaseUrl, openAiGroups, Page, PaymentOrder, PublicSettings, rechargeBounds, RechargeOrder, safeHttpUrl, SESSION_EVENT, SonnetApiKey, SonnetApiKeyUsage, SonnetGroup, SonnetUser, sonnetApi } from "./lib/sonnetApi";

export type AccountTab = "profile" | "payment" | "redeem" | "keys";
type Props = { open: boolean; onClose: () => void; user: SonnetUser | null; onUser: (user: SonnetUser | null) => void; initialTab?: AccountTab; presentation?: "dialog" | "page" | "embedded"; onOpenNavigation?: () => void };
type Tab = AccountTab;
const tabs: Array<[Tab, string]> = [["profile", "账户与会话"], ["payment", "充值与订单"], ["redeem", "兑换码"], ["keys", "API Key"]];
const errorText = (error: unknown) => error instanceof Error ? error.message : "账户操作失败";
const date = (value?: string) => value && Number.isFinite(Date.parse(value)) ? new Date(value).toLocaleString("zh-CN") : "未提供";
const keyExpiration = (value?: string) => value && Number.isFinite(Date.parse(value)) ? new Date(value).toLocaleString("zh-CN") : "永不过期";
const money = (value: number) => Number.isFinite(value) ? value.toFixed(2) : "未知";
const usageMoney = (value?: number) => value === undefined || !Number.isFinite(value) ? "—" : `$${value.toFixed(4)}`;
const canCopyKey = (value?: string) => Boolean(value && value.length >= 20 && !/[•*…]/.test(value) && !value.includes("..."));
const maskedKey = (value?: string) => !value ? "••••••••" : canCopyKey(value) ? `${value.slice(0, 7)}…${value.slice(-4)}` : value;
const quickRechargeAmounts = [10, 20, 50, 100, 200];
const paymentMethodKey = (name: string) => name.toLowerCase().replace(/[\s_-]/g, "");
const paymentMethodLabel = (name: string) => {
  const key = paymentMethodKey(name);
  if (key.includes("alipay")) return "支付宝";
  if (key.includes("wechat") || key === "wxpay") return "微信支付";
  if (key.includes("paypal")) return "PayPal";
  return name;
};
const paymentMethodMark = (name: string) => {
  const key = paymentMethodKey(name);
  if (key.includes("alipay")) return "支";
  if (key.includes("wechat") || key === "wxpay") return "微";
  return "¥";
};
const paymentMethodTone = (name: string) => {
  const key = paymentMethodKey(name);
  if (key.includes("alipay")) return "alipay";
  if (key.includes("wechat") || key === "wxpay") return "wechat";
  return "default";
};
function Pager({ page, total, busy, onPage }: { page: number; total: number; busy: boolean; onPage: (page: number) => void }) {
  return <div className="account-pager"><button disabled={busy || page <= 1} onClick={() => onPage(page - 1)}>上一页</button><span>第 {page} 页 · 共 {total} 条</span><button disabled={busy || page * 10 >= total} onClick={() => onPage(page + 1)}>下一页</button></div>;
}

export default function AccountPanel({ open, onClose, user, onUser, initialTab = "profile", presentation = "dialog", onOpenNavigation }: Props) {
  const [tab, setTab] = useState<Tab>(initialTab);
  const [mode, setMode] = useState<"login" | "register" | "forgot" | "reset">("login");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [invite, setInvite] = useState("");
  const [verify, setVerify] = useState("");
  const [resetToken, setResetToken] = useState("");
  const [tempToken, setTempToken] = useState("");
  const [totp, setTotp] = useState("");
  const [settings, setSettings] = useState<PublicSettings | null>(null);
  const [settingsError, setSettingsError] = useState("");
  const [busy, setBusy] = useState(false);
  const busyRef = useRef(false);
  const [notice, setNotice] = useState<{ text: string; error?: boolean } | null>(null);
  const [refreshedAt, setRefreshedAt] = useState("");
  const [username, setUsername] = useState("");
  const [avatar, setAvatar] = useState("");
  const [oldPassword, setOldPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [checkout, setCheckout] = useState<CheckoutInfo | null>(null);
  const [checkoutError, setCheckoutError] = useState("");
  const [paymentType, setPaymentType] = useState("");
  const [amount, setAmount] = useState("20");
  const [createdOrder, setCreatedOrder] = useState<RechargeOrder | null>(null);
  const [orders, setOrders] = useState<Page<PaymentOrder> | null>(null);
  const [ordersError, setOrdersError] = useState("");
  const [keys, setKeys] = useState<Page<SonnetApiKey> | null>(null);
  const [keyUsage, setKeyUsage] = useState<Record<string, SonnetApiKeyUsage>>({});
  const [keysError, setKeysError] = useState("");
  const [groups, setGroups] = useState<SonnetGroup[]>([]);
  const [groupsError, setGroupsError] = useState("");
  const [groupId, setGroupId] = useState("");
  const [keyName, setKeyName] = useState("IoTMate OpenAI");
  const [secret, setSecret] = useState<SonnetApiKey | null>(null);
  const [saved, setSaved] = useState(false);
  const [redeemCode, setRedeemCode] = useState("");
  const [redeemResult, setRedeemResult] = useState("");
  const [confirm, setConfirm] = useState<{ key: SonnetApiKey; action: "disable" | "delete" } | null>(null);
  const [uncertain, setUncertain] = useState(false);
  const dialog = useRef<HTMLDialogElement>(null);

  const clearPrivate = () => {
    onUser(null); setKeys(null); setKeyUsage({}); setOrders(null); setCheckout(null); setGroups([]);
    setSecret(null); setSaved(false); setConfirm(null); setCreatedOrder(null);
    setPassword(""); setOldPassword(""); setNewPassword(""); setResetToken(""); setTempToken(""); setTotp("");
    setRedeemCode(""); setRedeemResult(""); setUsername(""); setAvatar(""); setRefreshedAt(""); setUncertain(false);
    setKeysError(""); setOrdersError(""); setGroupsError(""); setCheckoutError("");
  };
  const loadProfile = async () => {
    const profile = await sonnetApi.profile();
    onUser(profile); setRefreshedAt(new Date().toISOString());
    return profile;
  };
  const run = async (operation: () => Promise<void>) => {
    if (busyRef.current) return;
    busyRef.current = true; setBusy(true); setNotice(null);
    try { await operation(); }
    catch (error) { setNotice({ text: errorText(error), error: true }); if (error instanceof AccountError && error.uncertain) setUncertain(true); }
    finally { busyRef.current = false; setBusy(false); }
  };

  useEffect(() => {
    const handleSession = () => {
      if (!sonnetApi.isSignedIn()) {
        clearPrivate();
        setMode("login");
        setNotice({ text: "当前会话已结束，请重新登录。", error: true });
      }
    };
    window.addEventListener(SESSION_EVENT, handleSession);
    if (sonnetApi.isSignedIn() && !user) void run(async () => { await loadProfile(); });
    const params = new URLSearchParams(window.location.search);
    if (window.location.pathname === "/reset-password" && params.has("token")) {
      setMode("reset"); setEmail(params.get("email") || ""); setResetToken(params.get("token") || "");
      history.replaceState(null, "", window.location.pathname);
    }
    return () => window.removeEventListener(SESSION_EVENT, handleSession);
  }, []);
  useEffect(() => { if (user) { setUsername(user.username || ""); setAvatar(user.avatar_url || ""); } }, [user]);
  useEffect(() => { setTab(initialTab); setNotice(null); setConfirm(null); }, [initialTab]);
  useEffect(() => {
    if (presentation !== "dialog") return;
    if (open && !dialog.current?.open) dialog.current?.showModal();
    else if (!open) { dialog.current?.close(); setSecret(null); setPassword(""); }
  }, [open, presentation]);
  useEffect(() => {
    if (!open || user) return;
    let active = true;
    sonnetApi.publicSettings().then(result => { if (active) { setSettings(result); setSettingsError(""); } }).catch(error => { if (active) setSettingsError(errorText(error)); });
    return () => { active = false; };
  }, [open, user?.id]);

  const loadKeys = async (page = 1) => {
    try {
      const result = await sonnetApi.listKeys(page);
      setKeys(result); setKeyUsage({});
      try { setKeyUsage(await sonnetApi.listKeyUsage(result.items.map(item => item.id))); } catch { /* Key lists remain usable when usage is temporarily unavailable. */ }
      setKeysError("");
    } catch (error) { setKeysError(errorText(error)); throw error; }
  };
  const loadOrders = async (page = 1) => {
    try { setOrders(await sonnetApi.listOrders(page)); setOrdersError(""); }
    catch (error) { setOrdersError(errorText(error)); throw error; }
  };
  const loadCheckout = async () => {
    try { const result = await sonnetApi.checkoutInfo(); setCheckout(result); setCheckoutError(""); setPaymentType(current => result.methods[current]?.available ? current : Object.keys(result.methods).find(name => result.methods[name].available) || ""); }
    catch (error) { setCheckout(null); setCheckoutError(errorText(error)); throw error; }
  };
  const loadGroups = async () => {
    try { const available = openAiGroups(await sonnetApi.availableGroups()); setGroups(available); setGroupId(current => available.some(item => String(item.id) === current) ? current : String(available[0]?.id || "")); setGroupsError(""); }
    catch (error) { setGroups([]); setGroupsError(errorText(error)); throw error; }
  };
  const reloadSection = async () => {
    const work = tab === "payment" ? [loadCheckout(), loadOrders()] : tab === "keys" ? [loadGroups(), loadKeys()] : [];
    const results = await Promise.allSettled(work);
    const failed = results.find(result => result.status === "rejected");
    if (failed?.status === "rejected") throw failed.reason;
  };
  useEffect(() => { if (open && user && (tab === "payment" || tab === "keys")) void run(reloadSection); }, [open, tab, user?.id]);

  const authenticate = (event: FormEvent) => {
    event.preventDefault();
    void run(async () => {
      if (mode === "forgot") { await sonnetApi.forgotPassword(email); setNotice({ text: "重置请求已提交。如邮箱符合条件，服务将发送重置链接。" }); return; }
      if (mode === "reset") { await sonnetApi.resetPassword(email, resetToken.trim(), password); sonnetApi.signOut(); setMode("login"); setNotice({ text: "密码已重置，请重新登录。" }); return; }
      const result = tempToken ? await sonnetApi.login2fa(tempToken, totp) : mode === "login" ? await sonnetApi.login(email, password) : await sonnetApi.register(email, password, invite, verify);
      setPassword("");
      if (result.requires_2fa) { if (!result.temp_token) throw new Error("服务未返回双因素登录凭据"); setTempToken(result.temp_token); setNotice({ text: "请输入动态验证码完成登录。" }); return; }
      await loadProfile(); setTempToken(""); setTab("profile"); setNotice({ text: result.gateway_key_ready === false ? "账户已连接，但作图和对话服务 Key 尚未准备好；首次使用时会自动重试。" : "账户已连接，资料和余额已从服务读取。" });
    });
  };
  const copy = async (value: string) => {
    try { if (!navigator.clipboard) throw new Error(); await navigator.clipboard.writeText(value); setNotice({ text: "已复制。" }); }
    catch { setNotice({ text: "复制失败，请选中内容手动复制。", error: true }); }
  };
  const createKey = async () => {
    const group = groups.find(item => item.id === Number(groupId));
    if (!group || !keyName.trim()) throw new Error("请选择可用 OpenAI 分组并填写 Key 名称。");
    let result = await sonnetApi.createKey(keyName, group.id);
    if (!canCopyKey(result.key) && result.id) result = await sonnetApi.getKey(result.id);
    if (!canCopyKey(result.key)) throw new AccountError("Key 可能已创建，但服务未返回完整 Key。请刷新列表核对。", 0, true);
    sessionStorage.setItem("iotmate.openai_key", result.key!);
    window.dispatchEvent(new Event("iotmate:key"));
    setSecret(result); setSaved(false); setConfirm(null);
    setNotice({ text: "新 Key 仅本次展示，请安全保存。" });
    try { await loadKeys(); } catch (error) { setNotice({ text: `新 Key 已创建，请先保存。列表刷新失败：${errorText(error)}`, error: true }); }
  };
  const performKeyAction = async () => {
    if (!confirm) return;
    if (confirm.action === "delete") await sonnetApi.deleteKey(confirm.key.id);
    else await sonnetApi.setKeyStatus(confirm.key.id, "inactive");
    setConfirm(null); setNotice({ text: "Key 操作已由服务确认。" });
    await loadKeys(keys?.page || 1);
  };
  const method = checkout?.methods[paymentType];
  const bounds = checkout && method ? rechargeBounds(checkout, method) : { min: 0.01, max: Infinity };
  const amountValid = Number.isFinite(Number(amount)) && Number(amount) >= bounds.min && Number(amount) <= bounds.max;
  const availablePaymentMethods = checkout ? Object.entries(checkout.methods).filter(([, value]) => value.available) : [];
  const displayAmount = Number.isFinite(Number(amount)) ? money(Number(amount)) : "0.00";
  const registrationBlocked = mode === "register" && (!settings || settings.registration_enabled === false || settings.turnstile_enabled === true);
  const resetBlocked = (mode === "forgot" || mode === "reset") && (!settings || settings.password_reset_enabled === false);

  const panelContent = <>
    {presentation !== "embedded" && <header>{presentation === "page" && onOpenNavigation && <button className="account-mobile-menu" aria-label="打开账户菜单" onClick={onOpenNavigation}><Menu size={18} /></button>}<div><span className="panel-kicker">{presentation === "page" ? `MY IOTMATE / ${tabs.find(([value]) => value === tab)?.[1] || "账户"}` : "SONNET ACCOUNT"}</span><h2 id="account-title">{presentation === "page" ? tabs.find(([value]) => value === tab)?.[1] || "账户与 API" : "账户与 API"}</h2><p>{presentation === "page" ? "从左侧菜单管理账户资料、余额、兑换与 API Key。" : "连接 Sonnet 账户，管理余额、支付订单与应用密钥。"}</p></div><button aria-label={presentation === "page" ? "返回工作台" : "关闭账户面板"} className="modal-close" onClick={onClose}><X size={18} /></button></header>}
    {notice && <p className={`account-notice ${notice.error ? "error" : ""}`} role={notice.error ? "alert" : "status"}>{notice.text}</p>}
    {!user ? <form className="auth-form" onSubmit={authenticate}>
      <div className="auth-tabs">{(["login", "register", "forgot", "reset"] as const).map(value => <button key={value} type="button" disabled={busy} className={mode === value ? "active" : ""} onClick={() => { setMode(value); setPassword(""); setTempToken(""); setNotice(null); }}>{({ login: "登录", register: "注册", forgot: "忘记密码", reset: "重置密码" })[value]}</button>)}</div>
      <label>邮箱<input type="email" autoComplete="email" value={email} onChange={event => setEmail(event.target.value)} required /></label>
      {mode !== "forgot" && !tempToken && <label>{mode === "reset" ? "新密码" : "密码"}<input type="password" autoComplete={mode === "login" ? "current-password" : "new-password"} value={password} onChange={event => setPassword(event.target.value)} required minLength={mode === "login" ? 1 : 8} maxLength={128} /></label>}
      {mode === "register" && <><label>邀请码{settings?.invitation_code_enabled ? "（必填）" : "（可选）"}<input value={invite} onChange={event => setInvite(event.target.value)} required={settings?.invitation_code_enabled} /></label>{settings?.email_verify_enabled && <><label>邮箱验证码<input value={verify} onChange={event => setVerify(event.target.value)} required autoComplete="one-time-code" /></label><button type="button" className="secondary-button" disabled={busy || !email || registrationBlocked} onClick={() => void run(async () => { await sonnetApi.sendVerifyCode(email); setNotice({ text: "验证码请求已提交，请查看邮箱。" }); })}>发送邮箱验证码</button></>}</>}
      {mode === "reset" && <label>邮件中的重置令牌<input value={resetToken} onChange={event => setResetToken(event.target.value)} required autoComplete="off" /></label>}
      {tempToken && <label>双因素动态验证码<input value={totp} onChange={event => setTotp(event.target.value)} required inputMode="numeric" autoComplete="one-time-code" /></label>}
      {settingsError && <p className="section-error" role="alert">账户配置读取失败：{settingsError}<button type="button" onClick={() => void run(async () => { setSettings(await sonnetApi.publicSettings()); setSettingsError(""); })}>重试</button></p>}
      {registrationBlocked && <p className="action-copy">{settings?.turnstile_enabled ? "服务启用了网页验证码，请在服务账户页面完成注册。" : settings?.registration_enabled === false ? "服务当前未开放注册。" : "正在读取注册配置，暂不能提交。"}<a href="https://sonnet.vip/register" target="_blank" rel="noreferrer">打开服务注册页</a></p>}
      {resetBlocked && <p className="action-copy">{settings ? "服务当前未开放邮件重置密码。已知原密码时，可登录后在账户与会话中修改。" : "正在读取密码重置配置。"}</p>}
      <button className="primary-button full" disabled={busy || registrationBlocked || resetBlocked || uncertain}>{busy ? "处理中…" : tempToken ? "验证并登录" : ({ login: "登录 Sonnet 账户", register: "创建 Sonnet 账户", forgot: "发送重置邮件", reset: "确认重置密码" })[mode]}</button>
      {sonnetApi.isSignedIn() && <><button type="button" className="secondary-button" disabled={busy} onClick={() => void run(async () => { await loadProfile(); setNotice({ text: "账户资料已恢复。" }); })}>重试读取已登录账户</button><button type="button" className="small-ghost" disabled={busy} onClick={() => sonnetApi.signOut()}>清除本地会话</button></>}
      {uncertain && <button type="button" className="small-ghost" onClick={() => { setUncertain(false); setMode("login"); }}>已核对结果，返回登录</button>}
    </form> : <div className="account-content">
      <div className="account-summary"><div className="account-avatar">{safeHttpUrl(user.avatar_url) ? <img src={safeHttpUrl(user.avatar_url)} alt="账户头像" referrerPolicy="no-referrer" /> : user.email[0]?.toUpperCase()}</div><div><strong>{user.username || user.email}</strong><span>{user.email} · {user.status}</span></div><button disabled={busy} className="small-ghost" onClick={() => void run(async () => { try { await sonnetApi.logout(); setNotice({ text: "已退出当前会话。" }); } catch (error) { throw new Error(`本地已退出，服务端令牌撤销未确认：${errorText(error)}`); } })}><LogOut size={14} />退出</button></div>
      <div className="balance-card"><div><span>当前余额（服务计价单位）</span><strong>{money(user.balance)}</strong><small>账户刷新于 {date(refreshedAt)}</small></div><button className="secondary-button" disabled={busy} onClick={() => void run(async () => { await loadProfile(); setNotice({ text: "余额与账户状态已刷新。" }); })}><RefreshCw size={14} />刷新余额</button></div>
      {presentation === "dialog" && <nav className="account-tabs" aria-label="账户功能">{tabs.map(([value, label]) => <button key={value} aria-current={tab === value ? "page" : undefined} disabled={busy} onClick={() => { setTab(value); setNotice(null); setConfirm(null); }}>{label}</button>)}</nav>}
      {tab === "profile" && <div className="account-actions">
        <form className="account-action-block account-form" onSubmit={event => { event.preventDefault(); void run(async () => { if (avatar.trim() && !safeHttpUrl(avatar.trim())) throw new Error("头像必须使用完整的 HTTP 或 HTTPS 图片地址。"); await sonnetApi.updateProfile(username, avatar.trim() || null); await loadProfile(); setNotice({ text: "资料已保存并重新读取。" }); }); }}>
          <h3>账户资料</h3><label>用户名<input value={username} onChange={event => setUsername(event.target.value)} required maxLength={100} /></label><label>头像图片地址（留空移除）<input type="url" value={avatar} onChange={event => setAvatar(event.target.value)} placeholder="https://…" /></label><button className="secondary-button" disabled={busy || uncertain}>保存资料</button>
        </form>
        <form className="account-action-block account-form" onSubmit={event => { event.preventDefault(); void run(async () => { await sonnetApi.changePassword(oldPassword, newPassword); await sonnetApi.logout().catch(() => undefined); setNotice({ text: "密码已修改，请使用新密码登录。" }); }); }}><h3>修改密码</h3><label>当前密码<input type="password" autoComplete="current-password" value={oldPassword} onChange={event => setOldPassword(event.target.value)} required /></label><label>新密码<input type="password" autoComplete="new-password" value={newPassword} onChange={event => setNewPassword(event.target.value)} required minLength={8} maxLength={128} /></label><button className="secondary-button" disabled={busy || uncertain}>修改并重新登录</button></form>
        <button className="refresh-profile" disabled={busy} onClick={() => void run(async () => { await sonnetApi.refreshSession(); await loadProfile(); setNotice({ text: "登录令牌与资料已刷新。" }); })}>刷新登录会话 <RefreshCw size={14} /></button>
      </div>}
      {tab === "payment" && <div className="account-actions payment-actions">
        <div className="account-section-heading"><h3>充值与本人订单</h3><button disabled={busy} onClick={() => void run(reloadSection)}>刷新支付方式与订单</button></div>
        {checkoutError && <p className="section-error" role="alert">支付方式读取失败：{checkoutError}</p>}
        {checkout && <form className="account-action-block account-form recharge-card" onSubmit={event => { event.preventDefault(); void run(async () => { if (!amountValid || !method?.available || checkout.balance_disabled) throw new Error("当前金额或支付方式不可用。"); const result = await sonnetApi.createRechargeOrder(Number(amount), paymentType); setCreatedOrder(result); setNotice({ text: "订单已创建，支付结果待后端确认。支付后请主动刷新订单和余额。" }); try { await loadOrders(); } catch (error) { setOrdersError(errorText(error)); } }); }}>
          <div className="recharge-card-heading"><div><span className="account-card-kicker">BALANCE TOP-UP</span><h3>充值金额</h3><p>选择快捷金额，或输入自定义金额。</p></div><span className="recharge-currency">{method?.currency || "CNY"}</span></div>
          {checkout.balance_disabled && <p className="section-error">服务当前关闭余额充值。</p>}
          <fieldset className="recharge-section"><legend>快捷金额</legend><div className="quick-amount-grid">{quickRechargeAmounts.map(value => { const inBounds = value >= bounds.min && value <= bounds.max; return <button type="button" key={value} className={`quick-amount ${Number(amount) === value ? "is-selected" : ""}`} disabled={busy || checkout.balance_disabled || !inBounds} onClick={() => setAmount(String(value))}>¥{value}</button>; })}</div></fieldset>
          <label className="custom-amount-field"><span className="custom-amount-label"><strong>自定义金额</strong><small>充值金额</small></span><span className="amount-input-wrap"><span aria-hidden="true">¥</span><input aria-label="充值金额" type="number" step="0.01" min={bounds.min} max={Number.isFinite(bounds.max) ? bounds.max : undefined} value={amount} onChange={event => setAmount(event.target.value)} required /></span></label>
          <p className="action-copy recharge-bound-copy">单笔范围 {bounds.min} – {Number.isFinite(bounds.max) ? bounds.max : "服务未提供上限"}；手续费率 {method?.fee_rate ?? checkout.recharge_fee_rate}%；到账倍率 {checkout.balance_recharge_multiplier}。实际金额以订单为准。</p>
          <fieldset className="recharge-section"><legend>支付方式</legend>{availablePaymentMethods.length > 0 ? <div className="payment-method-grid" role="radiogroup" aria-label="支付方式">{availablePaymentMethods.map(([name, value]) => <button type="button" role="radio" aria-checked={paymentType === name} key={name} className={`payment-method-option ${paymentType === name ? "is-selected" : ""}`} disabled={busy || checkout.balance_disabled} onClick={() => setPaymentType(name)}><span className={`payment-method-mark ${paymentMethodTone(name)}`} aria-hidden="true">{paymentMethodMark(name)}</span><span className="payment-method-copy"><strong>{paymentMethodLabel(name)}</strong><small>{value.currency || "服务默认币种"} · 手续费 {value.fee_rate}%</small>{value.daily_remaining !== undefined && <small>今日剩余 {money(value.daily_remaining)}</small>}</span><span className="payment-method-check" aria-hidden="true">{paymentType === name ? "✓" : ""}</span></button>)}</div> : <p className="action-copy">当前没有可用的支付方式，请稍后刷新。</p>}</fieldset>
          <div className="recharge-summary"><div><span>本次充值</span><strong>¥{displayAmount}</strong></div><span>支付方式：{method ? paymentMethodLabel(paymentType) : "请选择"} · 以订单实付为准</span></div>
          <button className="primary-button full recharge-submit" disabled={busy || uncertain || !amountValid || !method?.available || checkout.balance_disabled}>创建支付订单</button>
        </form>}
        {createdOrder && <div className="order-result"><strong>新建订单 #{createdOrder.order_id}</strong><span>{createdOrder.status || "UNKNOWN"} · 应付 {money(createdOrder.pay_amount)} · 支付方式：{paymentMethodLabel(createdOrder.payment_type)}</span><span>过期于 {date(createdOrder.expires_at)}</span>{safeHttpUrl(createdOrder.pay_url) ? <a href={safeHttpUrl(createdOrder.pay_url)} target="_blank" rel="noreferrer">打开支付入口</a> : <span>服务未返回可打开的支付链接，请在服务账户中继续付款。</span>}{createdOrder.qr_code && <><span>服务返回的支付码内容</span><code className="payment-code">{createdOrder.qr_code}</code><button onClick={() => void copy(createdOrder.qr_code!)}>复制支付码内容</button></>}<button disabled={busy} onClick={() => void run(async () => { const result = await sonnetApi.order(createdOrder.order_id); setCreatedOrder({ ...createdOrder, ...result }); await loadProfile(); await loadOrders(); setNotice({ text: `订单状态：${result.status}。账户余额已重新读取。` }); })}>刷新此订单与余额</button></div>}
        {ordersError && <p className="section-error" role="alert">订单读取失败：{ordersError}</p>}
        {orders && <><div className="account-list">{orders.items.length === 0 && <p className="action-copy">暂无支付订单。</p>}{orders.items.map(order => <div className="account-list-row" key={order.id}><div><strong>订单 #{order.id} · {order.status || "UNKNOWN"}</strong><span>{order.out_trade_no || "无商户订单号"} · 支付方式：{paymentMethodLabel(order.payment_type)}</span><span>应付 {order.currency || ""} {money(order.pay_amount)} · 过期 {date(order.expires_at)}</span>{safeHttpUrl(order.pay_url) && <a href={safeHttpUrl(order.pay_url)} target="_blank" rel="noreferrer">继续支付</a>}</div><button disabled={busy} onClick={() => void run(async () => { const fresh = await sonnetApi.order(order.id); setOrders(current => current && { ...current, items: current.items.map(item => item.id === fresh.id ? fresh : item) }); setNotice({ text: `订单 #${fresh.id}：${fresh.status || "UNKNOWN"}` }); })}>查看最新状态</button></div>)}</div><Pager page={orders.page} total={orders.total} busy={busy} onPage={page => void run(() => loadOrders(page))} /></>}
      </div>}
      {tab === "redeem" && <form className="account-action-block account-form" onSubmit={event => { event.preventDefault(); void run(async () => { const result = await sonnetApi.redeem(redeemCode); setRedeemCode(""); setRedeemResult(`兑换结果：${result.status || "UNKNOWN"} · ${result.type || "类型未提供"} · ${result.message || `兑换值 ${result.value}`}`); try { await loadProfile(); setNotice({ text: "兑换已由服务确认，账户余额已刷新。" }); } catch (error) { throw new Error(`兑换已提交，余额刷新失败，请主动刷新核对：${errorText(error)}`); } }); }}><h3>兑换码</h3><label>兑换码<input value={redeemCode} onChange={event => setRedeemCode(event.target.value)} required autoComplete="off" /></label><button className="primary-button" disabled={busy || uncertain || !redeemCode.trim()}>提交兑换</button>{redeemResult && <p className="action-copy" role="status">{redeemResult}</p>}</form>}
      {tab === "keys" && <div className="account-actions">
        <div className="account-section-heading"><h3>OpenAI 兼容 API Key</h3><button disabled={busy} onClick={() => void run(reloadSection)}>刷新分组与 Key 列表</button></div>
        <div className="endpoint-box"><span>{gatewayBaseUrl()}</span><button aria-label="复制 Base URL" onClick={() => void copy(gatewayBaseUrl())}><Copy size={16} /></button></div>
        {groupsError && <p className="section-error" role="alert">分组读取失败：{groupsError}</p>}
        {!groupsError && groups.length === 0 && <p className="action-copy">暂无可用 OpenAI 分组，暂不能创建兼容 Key。</p>}
        <form className="account-form" onSubmit={event => { event.preventDefault(); void run(() => createKey()); }}><label>Key 名称<input value={keyName} onChange={event => setKeyName(event.target.value)} required maxLength={100} /></label><label>OpenAI 分组<select value={groupId} onChange={event => setGroupId(event.target.value)} required>{groups.map(group => <option key={group.id} value={group.id}>{group.name}</option>)}</select></label><button className="secondary-button" disabled={busy || uncertain || !groupId || Boolean(secret)}>创建兼容 Key</button></form>
        {secret?.key && <div className="account-secret"><strong>仅本次展示 · {secret.name}</strong><code>{secret.key}</code><div className="account-row-actions"><button onClick={() => void copy(secret.key!)}>复制新 Key</button><button disabled={busy} onClick={() => void run(async () => { const response = await fetch("/v1/models", { headers: { Authorization: `Bearer ${secret.key}` }, credentials: "omit", signal: AbortSignal.timeout(20000) }); const body = await response.json().catch(() => null); if (!response.ok || !Array.isArray(body?.data)) throw new Error(`Key 验证失败（${response.status}），尚未确认可用。`); setNotice({ text: `模型列表鉴权通过，返回 ${body.data.length} 个模型；推理调用尚未验证。` }); })}>验证新 Key</button></div><label className="saved-check"><input type="checkbox" checked={saved} onChange={event => setSaved(event.target.checked)} />我已安全保存新 Key</label><button disabled={!saved || busy} onClick={() => { setSecret(null); setSaved(false); }}>隐藏完整 Key</button></div>}
        {keysError && <p className="section-error" role="alert">Key 列表读取失败：{keysError}</p>}
        {keys && <><div className="account-list">{keys.items.length === 0 && <p className="action-copy">暂无 API Key。</p>}{keys.items.map(key => { const usage = keyUsage[String(key.id)]; const copyable = canCopyKey(key.key); return <div className="account-list-row" key={key.id}><div><strong>{key.name}</strong><span>#{key.id} · {key.group?.name || `分组 ${key.group_id ?? "未绑定"}`} · {key.status}</span><div className="account-key-line"><code>{maskedKey(key.key)}</code><button type="button" className="account-key-copy" aria-label={`复制 ${key.name} 的 Key`} title={copyable ? "复制完整 Key" : "完整 Key 只在创建时返回"} disabled={!copyable || busy} onClick={() => void copy(key.key!)}><Copy size={14} /></button><span>过期 {keyExpiration(key.expires_at)}</span></div><div className="account-key-usage" aria-label={`${key.name} 用量`}><span><small>近 5 小时</small><strong>{usageMoney(key.usage_5h)}</strong></span><span><small>近 24 小时</small><strong>{usageMoney(key.usage_1d)}</strong></span><span><small>今日</small><strong>{usageMoney(usage?.today_actual_cost)}</strong></span><span><small>本月</small><strong>{usageMoney(usage?.month_actual_cost)}</strong></span></div></div><div className="account-row-actions"><button disabled={busy || uncertain} onClick={() => key.status === "active" ? setConfirm({ key, action: "disable" }) : void run(async () => { await sonnetApi.setKeyStatus(key.id, "active"); await loadKeys(keys.page); })}>{key.status === "active" ? "禁用" : "启用"}</button><button disabled={busy || uncertain} onClick={() => setConfirm({ key, action: "delete" })}>删除</button></div></div>; })}</div><Pager page={keys.page} total={keys.total} busy={busy} onPage={page => void run(() => loadKeys(page))} /></>}
        {confirm && <div className="account-confirm" role="alert"><strong>确认{({ disable: "禁用", delete: "永久删除" })[confirm.action]}「{confirm.key.name}」？</strong><p>{confirm.action === "disable" ? "禁用后，使用此 Key 的应用将无法继续调用；之后仍可重新启用。" : "永久删除后，此 Key 将无法恢复，依赖它的应用也会立即失效。"}</p><button disabled={busy} onClick={() => void run(performKeyAction)}>确认操作</button><button disabled={busy} onClick={() => setConfirm(null)}>取消</button></div>}
      </div>}
      {uncertain && <p className="section-error" role="alert">有一项操作结果尚未确认，相关提交已暂停。请刷新账户及对应列表核对结果。<button disabled={busy} onClick={() => { setUncertain(false); setConfirm(null); }}>我已核对结果，解除提交暂停</button></p>}
    </div>}
    {busy && <p className="account-working" role="status">正在连接账户服务…</p>}
  </>;

  if (presentation === "embedded") return <div className="account-settings-content">{panelContent}</div>;
  if (presentation === "page") return <section className="account-page-shell" aria-labelledby="account-title">{panelContent}</section>;
  return <dialog ref={dialog} className="account-modal account-dialog" aria-labelledby="account-title" onCancel={event => { event.preventDefault(); onClose(); }} onClick={event => { if (event.target === dialog.current) onClose(); }}>{panelContent}</dialog>;
}
