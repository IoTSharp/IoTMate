export type SonnetUser = { id: number | string; username: string; email: string; avatar_url?: string | null; role: string; balance: number; status: string };
export type SonnetAuthResponse = { authenticated?: boolean; gateway_key_ready?: boolean; user?: SonnetUser; requires_2fa?: boolean; temp_token?: string };
export type SonnetApiKey = {
  id: number;
  key?: string;
  name: string;
  group_id?: number;
  status: string;
  quota?: number;
  quota_used?: number;
  rate_limit_5h?: number;
  rate_limit_1d?: number;
  rate_limit_7d?: number;
  usage_5h?: number;
  usage_1d?: number;
  usage_7d?: number;
  last_used_at?: string;
  expires_at?: string;
  created_at?: string;
  group?: { id: number; name: string };
};
export type SonnetApiKeyUsage = { today_actual_cost?: number; month_actual_cost?: number; total_actual_cost?: number };
export type SonnetGroup = { id: number; name: string; description?: string; platform: string; status: string };
export type CheckoutMethod = { currency?: string; single_min: number; single_max: number; fee_rate: number; available: boolean; daily_remaining?: number; daily_limit?: number };
export type CheckoutInfo = { methods: Record<string, CheckoutMethod>; global_min: number; global_max: number; balance_disabled: boolean; balance_recharge_multiplier: number; recharge_fee_rate: number };
type CheckoutInfoResponse = Omit<CheckoutInfo, "methods"> & { methods: Record<string, Omit<CheckoutMethod, "available"> & { available?: boolean }> };
export type RechargeOrder = { order_id: number; amount: number; pay_amount: number; fee_rate: number; status: string; payment_type: string; out_trade_no?: string; pay_url?: string; qr_code?: string; expires_at: string; result_type?: string; client_secret?: string; payment_mode?: string };
export type PaymentOrder = Omit<RechargeOrder, "order_id"> & { id: number; currency?: string; created_at?: string; paid_at?: string };
export type Page<T> = { items: T[]; total: number; page: number; page_size: number; pages?: number };
export type RedeemResult = { code: string; message?: string; value: number; status: string; type?: string; new_balance?: number };
export type PublicSettings = { registration_enabled?: boolean; email_verify_enabled?: boolean; invitation_code_enabled?: boolean; turnstile_enabled?: boolean; turnstile_site_key?: string; password_reset_enabled?: boolean };

type UsageStats = { total_actual_cost?: number };
type BatchApiKeyUsage = { stats?: Record<string, { api_key_id?: number; today_actual_cost?: number; total_actual_cost?: number }> };

const SESSION_KEY = "iotmate.signed_in";
const OPENAI_KEY = "iotmate.openai_key";
export const SESSION_EVENT = "iotmate:session";
let generation = 0;
let refreshInFlight: Promise<string> | null = null;

export class AccountError extends Error {
  status: number;
  uncertain: boolean;
  constructor(message: string, status = 0, uncertain = false) { super(message); this.status = status; this.uncertain = uncertain; }
}

function changed() { window.dispatchEvent(new Event(SESSION_EVENT)); }
function clearSession() {
  generation++;
  refreshInFlight = null;
  sessionStorage.removeItem(SESSION_KEY);
  sessionStorage.removeItem(OPENAI_KEY);
  changed();
}
function storeAuth(result: SonnetAuthResponse, expected: number) {
  if (generation !== expected) throw new AccountError("会话已改变，请重新登录");
  if (!result || result.authenticated !== true) throw new AccountError("账户服务没有确认登录状态");
  sessionStorage.setItem(SESSION_KEY, "1");
  changed();
}
function unwrap<T>(value: unknown, allowEmpty = false): T {
  if (value && typeof value === "object" && "code" in value) {
    const wrapped = value as { code: number; message?: string; data?: T };
    if (wrapped.code !== 0) throw new AccountError(wrapped.message || "请求失败", wrapped.code);
    if (wrapped.data === undefined && !allowEmpty) throw new AccountError("账户服务没有返回数据");
    return wrapped.data as T;
  }
  if (value == null && !allowEmpty) throw new AccountError("账户服务没有返回数据");
  return value as T;
}

// Only an explicit 401 can replay a request. A lost mutation response may have committed.
async function send(path: string, init: RequestInit = {}, authenticated = true, allowEmpty = false): Promise<unknown> {
  const headers = new Headers(init.headers);
  headers.set("Accept", "application/json");
  headers.set("Accept-Language", "zh-CN");
  headers.set("X-IoTMate-Request", "1");
  if (init.body) headers.set("Content-Type", "application/json");
  const mutation = init.method && init.method !== "GET";
  let response: Response;
  try {
    response = await fetch(`/api/sonnet/${path}`, { ...init, headers, credentials: "include", cache: "no-store", signal: AbortSignal.timeout(20000) });
  } catch {
    throw new AccountError(mutation ? "请求未确认，操作结果未知。请先刷新相关列表或账户核对，避免重复提交。" : "连接账户服务失败，请稍后重试。", 0, Boolean(mutation));
  }
  const body = await response.json().catch(() => null);
  if (!response.ok) {
    const message = body?.message || body?.error?.message || response.statusText || "账户服务请求失败";
    const unsupported = response.status === 404 || response.status === 405 || response.status === 501;
    const uncertain = Boolean(mutation && response.status >= 500);
    throw new AccountError(unsupported ? `当前服务不支持此操作（${response.status}）` : `${message}${uncertain ? "；操作结果未知，请刷新核对。" : ""}`, response.status, uncertain);
  }
  if (response.status === 204 && allowEmpty) return undefined;
  if (body === null) throw new AccountError(mutation ? "服务返回无效响应，操作结果未知，请刷新核对。" : "账户服务返回无效响应。", 0, Boolean(mutation));
  return unwrap(body, allowEmpty);
}

async function refreshAccessToken(): Promise<string> {
  if (refreshInFlight) return refreshInFlight;
  if (!sessionStorage.getItem(SESSION_KEY)) { clearSession(); throw new AccountError("登录已失效，请重新登录。", 401); }
  const expected = generation;
  const flight = (async () => {
    try {
      const result = await send("auth/refresh", { method: "POST", body: JSON.stringify({}) }, true) as SonnetAuthResponse;
      storeAuth(result, expected);
      return "cookie";
    } catch (error) {
      if (generation === expected && error instanceof AccountError && (error.status === 401 || error.status === 403)) clearSession();
      throw error;
    }
  })();
  refreshInFlight = flight;
  try { return await flight; } finally { if (refreshInFlight === flight) refreshInFlight = null; }
}
async function request<T>(path: string, init: RequestInit = {}, allowEmpty = false): Promise<T> {
  const expected = generation;
  const signedInAtSend = sessionStorage.getItem(SESSION_KEY);
  try {
    const result = await send(path, init, true, allowEmpty) as T;
    if (generation !== expected) throw new AccountError("会话已改变，请重新登录。", 401);
    return result;
  } catch (error) {
    if (!(error instanceof AccountError) || error.status !== 401) throw error;
    if (generation !== expected) throw new AccountError("会话已改变，请重新登录。", 401);
    if (signedInAtSend === sessionStorage.getItem(SESSION_KEY)) await refreshAccessToken();
    try {
      const result = await send(path, init, true, allowEmpty) as T;
      if (generation !== expected) throw new AccountError("会话已改变，请重新登录。", 401);
      return result;
    }
    catch (retryError) {
      if (generation === expected && retryError instanceof AccountError && retryError.status === 401) clearSession();
      throw retryError;
    }
  }
}
const post = (body: unknown): RequestInit => ({ method: "POST", body: JSON.stringify(body) });
async function authenticate(path: string, body: unknown) {
  clearSession();
  const expected = generation;
  const result = await send(path, post(body), false) as SonnetAuthResponse;
  if (!result.requires_2fa) storeAuth(result, expected);
  return result;
}
export function openAiGroups(groups: SonnetGroup[]) { return groups.filter(group => group.platform === "openai" && group.status === "active"); }
export function rechargeBounds(checkout: CheckoutInfo, method: CheckoutMethod) {
  const minima = [checkout.global_min, method.single_min].filter(value => Number.isFinite(value) && value > 0);
  const maxima = [checkout.global_max, method.single_max].filter(value => Number.isFinite(value) && value > 0);
  if ((method.daily_limit ?? 0) > 0 && Number.isFinite(method.daily_remaining)) maxima.push(method.daily_remaining!);
  return { min: Math.max(0.01, ...minima), max: Math.min(Infinity, ...maxima) };
}
export function safeHttpUrl(value?: string | null) {
  try { const url = new URL(value || ""); return url.protocol === "https:" || url.protocol === "http:" ? url.href : undefined; } catch { return undefined; }
}
export function gatewayBaseUrl(location: Pick<Location, "hostname" | "origin"> = window.location) {
  return ["localhost", "127.0.0.1", "[::1]", "::1"].includes(location.hostname) ? "https://iotmate.net/v1" : `${location.origin}/v1`;
}

function localDate(value: Date) {
  return `${value.getFullYear()}-${String(value.getMonth() + 1).padStart(2, "0")}-${String(value.getDate()).padStart(2, "0")}`;
}

function browserTimezone() {
  try { return Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC"; }
  catch { return "UTC"; }
}

export const sonnetApi = {
  isSignedIn: () => Boolean(sessionStorage.getItem(SESSION_KEY)),
  adoptSession: () => sessionStorage.setItem(SESSION_KEY, "1"),
  signOut: clearSession,
  refreshSession: refreshAccessToken,
  async logout() {
    clearSession();
    await send("auth/logout", post({}), true, true);
  },
  login: (email: string, password: string) => authenticate("auth/login", { email: email.trim(), password }),
  embeddedLogin: (access_token: string, user_id?: number, expires_in?: number) => authenticate("auth/embedded", { access_token, user_id, expires_in }),
  login2fa: (temp_token: string, totp_code: string) => authenticate("auth/login/2fa", { temp_token, totp_code }),
  register: (email: string, password: string, invitation_code?: string, verify_code?: string) => authenticate("auth/register", { email: email.trim(), password, invitation_code: invitation_code?.trim() || undefined, verify_code: verify_code?.trim() || undefined }),
  publicSettings: () => send("settings/public", {}, false) as Promise<PublicSettings>,
  sendVerifyCode: (email: string) => send("auth/send-verify-code", post({ email: email.trim() }), false, true),
  forgotPassword: (email: string) => send("auth/forgot-password", post({ email: email.trim() }), false, true),
  resetPassword: (email: string, token: string, new_password: string) => send("auth/reset-password", post({ email: email.trim(), token, new_password }), false, true),
  profile: () => request<SonnetUser>("user/profile"),
  updateProfile: (username: string, avatar_url: string | null) => request<SonnetUser>("user", { method: "PUT", body: JSON.stringify({ username: username.trim(), avatar_url }) }),
  changePassword: (old_password: string, new_password: string) => request("user/password", { method: "PUT", body: JSON.stringify({ old_password, new_password }) }, true),
  availableGroups: () => request<SonnetGroup[]>("groups/available"),
  checkoutInfo: async (): Promise<CheckoutInfo> => {
    const checkout = await request<CheckoutInfoResponse>("payment/checkout-info");
    // The checkout catalog already lists enabled methods. Some upstream versions
    // omit available; only an explicit false marks a listed method unavailable.
    return { ...checkout, methods: Object.fromEntries(Object.entries(checkout.methods).map(([name, method]) => [name, { ...method, available: method.available !== false }])) };
  },
  createRechargeOrder: (amount: number, payment_type: string) => request<RechargeOrder>("payment/orders", post({ amount, payment_type, order_type: "balance", return_url: `${gatewayBaseUrl().replace(/\/v1$/, "")}/payment/result`, is_mobile: false })),
  listOrders: (page = 1) => request<Page<PaymentOrder>>(`payment/orders/my?page=${page}&page_size=10`),
  order: (id: number) => request<PaymentOrder>(`payment/orders/${id}`),
  redeem: (code: string) => request<RedeemResult>("redeem", post({ code: code.trim() })),
  listKeys: (page = 1) => request<Page<SonnetApiKey>>(`keys?page=${page}&page_size=10&sort_by=created_at&sort_order=desc`),
  createKey: (name: string, group_id: number) => request<SonnetApiKey>("keys", post({ name: name.trim(), group_id })),
  getKey: (id: number) => request<SonnetApiKey>(`keys/${id}`),
  listKeyUsage: async (keyIds: number[]): Promise<Record<string, SonnetApiKeyUsage>> => {
    const ids = [...new Set(keyIds.filter(id => Number.isInteger(id) && id > 0))].slice(0, 100);
    if (ids.length === 0) return {};

    const batch = await request<BatchApiKeyUsage>("usage/dashboard/api-keys-usage", post({ api_key_ids: ids }));
    const usage: Record<string, SonnetApiKeyUsage> = {};
    for (const id of ids) {
      const item = batch.stats?.[String(id)];
      if (item) usage[String(id)] = { today_actual_cost: item.today_actual_cost, total_actual_cost: item.total_actual_cost };
    }

    const now = new Date();
    const monthStart = new Date(now.getFullYear(), now.getMonth(), 1);
    const monthEnd = localDate(now);
    const monthQuery = `start_date=${encodeURIComponent(localDate(monthStart))}&end_date=${encodeURIComponent(monthEnd)}&timezone=${encodeURIComponent(browserTimezone())}`;
    const monthly = await Promise.all(ids.map(async id => {
      try {
        const stats = await request<UsageStats>(`usage/stats?api_key_id=${id}&${monthQuery}`);
        return [String(id), stats.total_actual_cost] as const;
      } catch {
        return [String(id), undefined] as const;
      }
    }));
    for (const [id, monthActualCost] of monthly) {
      if (monthActualCost !== undefined) usage[id] = { ...usage[id], month_actual_cost: monthActualCost };
    }
    return usage;
  },
  setKeyStatus: (id: number, status: "active" | "inactive") => request<SonnetApiKey>(`keys/${id}`, { method: "PUT", body: JSON.stringify({ status }) }),
  deleteKey: (id: number) => request(`keys/${id}`, { method: "DELETE" }, true),
};
