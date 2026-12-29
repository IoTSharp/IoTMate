import { FormEvent, useEffect, useMemo, useState } from "react";
import { ArrowRight, ChevronRight, ShieldCheck, Sparkles } from "lucide-react";
import AccountPanel, { type AccountTab } from "./AccountPanel";
import NativeWindowChrome from "./NativeWindowChrome";
import { AccountError, PublicSettings, SonnetUser, sonnetApi } from "./lib/sonnetApi";
import { isClientSurface } from "./lib/nativeBridge";
import Workbench from "./Workbench";

type AuthMode = "login" | "register";

type EmbeddedLaunchContext = {
  accessToken: string;
  userId?: number;
  expiresIn?: number;
  uiMode: string;
};

const readEmbeddedLaunchContext = (): EmbeddedLaunchContext | null => {
  const query = new URLSearchParams(window.location.search);
  const rawToken = ["token", "access_token", "auth_token", "jwt", "bearer_token"]
    .map(key => query.get(key)?.trim())
    .find(value => Boolean(value));
  if (!rawToken) return null;
  const rawUserId = Number(query.get("user_id"));
  const rawExpiresIn = Number(query.get("expires_in"));
  return {
    accessToken: rawToken.replace(/^Bearer\s+/i, "").trim(),
    userId: Number.isSafeInteger(rawUserId) && rawUserId > 0 ? rawUserId : undefined,
    expiresIn: Number.isFinite(rawExpiresIn) && rawExpiresIn > 0 ? rawExpiresIn : undefined,
    uiMode: query.get("ui_mode")?.trim().toLowerCase() || "",
  };
};

const clearEmbeddedLaunchCredentials = () => {
  const url = new URL(window.location.href);
  let changed = false;
  for (const key of ["token", "access_token", "auth_token", "jwt", "bearer_token", "refresh_token", "expires_in", "user_id"]) {
    if (url.searchParams.has(key)) {
      url.searchParams.delete(key);
      changed = true;
    }
  }
  if (changed) window.history.replaceState(window.history.state, document.title, `${url.pathname}${url.search}${url.hash}` || "/");
};

type AuthPageProps = {
  initialMode?: AuthMode;
  onSuccess: (user: SonnetUser) => void;
  onBack: () => void;
  hideProductBack?: boolean;
  clientMode?: boolean;
};

function AuthPage({ initialMode = "login", onSuccess, onBack, hideProductBack = false, clientMode = false }: AuthPageProps) {
  const [mode, setMode] = useState<AuthMode>(initialMode);
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [invite, setInvite] = useState("");
  const [verifyCode, setVerifyCode] = useState("");
  const [totp, setTotp] = useState("");
  const [tempToken, setTempToken] = useState("");
  const [settings, setSettings] = useState<PublicSettings | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ text: string; error?: boolean } | null>(null);

  useEffect(() => {
    sonnetApi.publicSettings().then(setSettings).catch(() => setSettings(null));
  }, []);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setNotice(null);
    const operation = tempToken
      ? sonnetApi.login2fa(tempToken, totp)
      : mode === "login"
        ? sonnetApi.login(email, password)
        : sonnetApi.register(email, password, invite, verifyCode);
    void operation
      .then(async result => {
        if (result.requires_2fa) {
          if (!result.temp_token) throw new Error("服务未返回双因素登录凭据");
          setTempToken(result.temp_token);
          setNotice({ text: "请输入动态验证码完成登录。" });
          return;
        }
        const profile = await sonnetApi.profile();
        onSuccess(profile);
      })
      .catch(error => setNotice({ text: error instanceof AccountError || error instanceof Error ? error.message : "登录失败，请稍后重试。", error: true }))
      .finally(() => setBusy(false));
  };

  const sendVerifyCode = () => {
    if (!email || busy) return;
    setBusy(true);
    void sonnetApi.sendVerifyCode(email)
      .then(() => setNotice({ text: "验证码请求已提交，请查看邮箱。" }))
      .catch(error => setNotice({ text: error instanceof Error ? error.message : "验证码发送失败。", error: true }))
      .finally(() => setBusy(false));
  };

  const registrationBlocked = settings?.registration_enabled === false || settings?.turnstile_enabled === true;

  return <main className="auth-page">
    <div className="auth-glow auth-glow-one" />
    <div className="auth-glow auth-glow-two" />
    <section className="auth-intro">
      {!hideProductBack && <button className="auth-back" onClick={onBack}><ChevronRight size={15} className="auth-back-icon" />返回产品首页</button>}
      <span className="section-kicker">{clientMode ? "IOTMATE / CLIENT" : "IOTMATE / ONLINE"}</span>
      <h1>先登录，<br /><em>再开始。</em></h1>
      <p>{clientMode ? "桌面客户端只保留工作台。登录后继续文字对话、图片生成和本地项目工作。" : "在线版会保留你的对话和创作入口。登录后即可使用文字对话和图片生成。"}</p>
      <div className="auth-benefits"><span><ShieldCheck size={15} /> 会话安全</span><span><Sparkles size={15} /> 轻量在线</span></div>
    </section>
    <section className="auth-card">
      <div className="auth-card-heading"><div className="auth-card-logo"><Sparkles size={17} /></div><div><span className="section-kicker">{clientMode ? "IOTMATE CLIENT" : "SONNET ACCOUNT"}</span><h2>{mode === "login" ? "欢迎回来" : "创建账户"}</h2></div></div>
      <div className="auth-switch"><button className={mode === "login" ? "is-active" : ""} onClick={() => { setMode("login"); setNotice(null); }}>登录</button><button className={mode === "register" ? "is-active" : ""} onClick={() => { setMode("register"); setNotice(null); }}>注册</button></div>
      {notice && <p className={"auth-notice " + (notice.error ? "is-error" : "")} role={notice.error ? "alert" : "status"}>{notice.text}</p>}
      <form className="auth-page-form" onSubmit={submit}>
        <label>邮箱<input type="email" autoComplete="email" value={email} onChange={event => setEmail(event.target.value)} required /></label>
        {!tempToken && <label>密码<input type="password" autoComplete={mode === "login" ? "current-password" : "new-password"} value={password} onChange={event => setPassword(event.target.value)} required minLength={mode === "login" ? 1 : 8} maxLength={128} /></label>}
        {mode === "register" && !tempToken && <>
          <label>邀请码 <span className="auth-optional">{settings?.invitation_code_enabled ? "必填" : "可选"}</span><input value={invite} onChange={event => setInvite(event.target.value)} required={settings?.invitation_code_enabled} /></label>
          {settings?.email_verify_enabled && <label>邮箱验证码<input value={verifyCode} onChange={event => setVerifyCode(event.target.value)} required autoComplete="one-time-code" /></label>}
        </>}
        {tempToken && <label>双因素动态验证码<input value={totp} onChange={event => setTotp(event.target.value)} required inputMode="numeric" autoComplete="one-time-code" /></label>}
        {mode === "register" && settings?.email_verify_enabled && !tempToken && <button type="button" className="auth-code-button" onClick={sendVerifyCode} disabled={busy || !email}>发送邮箱验证码</button>}
        {registrationBlocked && mode === "register" && <p className="auth-help">服务当前需要在账户服务页完成注册。</p>}
        <button className="auth-submit" disabled={busy || (mode === "register" && registrationBlocked)}>{busy ? "处理中…" : tempToken ? "验证并登录" : mode === "login" ? (clientMode ? "进入工作台" : "登录 IoTMate") : "创建 IoTMate 账户"}<ArrowRight size={15} /></button>
      </form>
      {mode === "login" && <p className="auth-footer-copy">还没有账户？<button onClick={() => { setMode("register"); setNotice(null); }}>立即注册</button></p>}
      {mode === "register" && <p className="auth-footer-copy">已经有账户？<button onClick={() => { setMode("login"); setNotice(null); }}>返回登录</button></p>}
    </section>
  </main>;
}

function App() {
  const [clientMode] = useState(() => isClientSurface());
  const [user, setUser] = useState<SonnetUser | null>(null);
  const [accountTab, setAccountTab] = useState<AccountTab | null>(null);
  const [reset] = useState(() => window.location.pathname === "/reset-password");
  const [embedded] = useState(() => new URLSearchParams(window.location.search).get("ui_mode") === "embedded");
  const launchContext = useMemo(() => reset ? null : readEmbeddedLaunchContext(), [reset]);

  useEffect(() => {
    if (reset) return;
    const restore = async () => {
      try {
        if (launchContext) await sonnetApi.embeddedLogin(launchContext.accessToken, launchContext.userId, launchContext.expiresIn);
        const profile = await sonnetApi.profile();
        sonnetApi.adoptSession();
        setUser(profile);
        if (embedded || clientMode) window.history.replaceState({}, "", "/workbench");
      } catch {
        if (sonnetApi.isSignedIn()) sonnetApi.signOut();
      } finally {
        if (launchContext) clearEmbeddedLaunchCredentials();
      }
    };
    void restore();
    const handleSession = () => {
      if (sonnetApi.isSignedIn()) return;
      setAccountTab(null);
      setUser(null);
    };
    window.addEventListener("iotmate:session", handleSession);
    return () => window.removeEventListener("iotmate:session", handleSession);
  }, [clientMode, embedded, launchContext, reset]);

  useEffect(() => {
    document.title = reset ? "重置密码 · IoTMate" : user ? "IoTMate 工作台" : "登录 IoTMate";
  }, [reset, user]);

  // Marketing, downloads and documentation are static pages on the same origin.
  const home = () => window.location.assign("/");
  const signedIn = (profile: SonnetUser) => {
    setUser(profile);
    if (window.location.pathname !== "/workbench") window.history.replaceState({}, "", "/workbench");
  };
  return <div className={"iotmate-site " + (embedded ? "is-embedded " : "") + (clientMode ? "is-client" : "")}>
    {clientMode && !user && <NativeWindowChrome />}
    {reset
      ? <AccountPanel open onClose={home} user={user} onUser={setUser} />
      : user
        ? <Workbench user={user} onUser={setUser} accountTab={accountTab} onSettings={(tab = "profile") => setAccountTab(tab)} onCloseSettings={() => setAccountTab(null)} onSignOut={() => { void sonnetApi.logout().catch(() => undefined); }} />
        : <AuthPage clientMode={clientMode} hideProductBack={clientMode || embedded} initialMode={window.location.pathname.startsWith("/register") ? "register" : "login"} onSuccess={signedIn} onBack={home} />}
  </div>;
}

export default App;
