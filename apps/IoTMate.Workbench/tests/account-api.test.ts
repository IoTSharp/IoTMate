import test, { beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { AccountError, gatewayBaseUrl, openAiGroups, rechargeBounds, safeHttpUrl, sonnetApi } from '../src/lib/sonnetApi.ts';

const storage = new Map<string, string>();
Object.assign(globalThis, {
  sessionStorage: { getItem: (key: string) => storage.get(key) ?? null, setItem: (key: string, value: string) => storage.set(key, String(value)), removeItem: (key: string) => storage.delete(key) },
  window: Object.assign(new EventTarget(), { location: { hostname: '127.0.0.1', origin: 'http://127.0.0.1:5174' } }),
});
const json = (data: unknown, status = 200) => new Response(JSON.stringify(status === 200 ? { code: 0, data } : { message: 'denied' }), { status, headers: { 'Content-Type': 'application/json' } });
const seed = () => storage.set('iotmate.signed_in', '1');
beforeEach(() => { sonnetApi.signOut(); storage.clear(); });
const options = { timeout: 5000 };

test('login uses the server cookie and never sends a bearer token', options, async () => {
  globalThis.fetch = async (_url, init) => { const headers = new Headers(init?.headers); assert.equal(headers.has('Authorization'), false); assert.equal(init?.credentials, 'include'); return json({ authenticated: true, gateway_key_ready: true, user: { id: 'u1' } }); };
  const result = await sonnetApi.login('a@example.test', 'password');
  assert.equal(result.gateway_key_ready, true);
  assert.equal(storage.get('iotmate.signed_in'), '1');
});

test('embedded login exchanges the launch token for the server cookie without persisting it', options, async () => {
  globalThis.fetch = async (url, init) => {
    assert.equal(String(url), '/api/sonnet/auth/embedded');
    const headers = new Headers(init?.headers);
    assert.equal(headers.has('Authorization'), false);
    assert.deepEqual(JSON.parse(String(init?.body)), { access_token: 'synthetic-sub2api-token', user_id: 7, expires_in: 3600 });
    return json({ authenticated: true, user: { id: 'u7' } });
  };
  await sonnetApi.embeddedLogin('synthetic-sub2api-token', 7, 3600);
  assert.equal(storage.get('iotmate.signed_in'), '1');
  assert.equal(storage.get('iotmate.sub2api_token'), undefined);
});

test('login rejects an unconfirmed authentication response and preserves 2FA as unsigned', options, async () => {
  globalThis.fetch = async () => json({ user: { id: 'u1' } });
  await assert.rejects(sonnetApi.login('a@example.test', 'password'), /确认登录状态/);
  assert.equal(sonnetApi.isSignedIn(), false);
  globalThis.fetch = async () => json({ requires_2fa: true, temp_token: 'challenge' });
  assert.equal((await sonnetApi.login('a@example.test', 'password')).requires_2fa, true);
  assert.equal(sonnetApi.isSignedIn(), false);
});

test('401 refreshes the HttpOnly cookie session once and replays the request', options, async () => {
  seed(); let refreshes = 0; let requests = 0;
  globalThis.fetch = async (url) => {
    if (String(url).endsWith('auth/refresh')) { refreshes++; return json({ authenticated: true }); }
    requests++;
    return requests === 1 ? json(null, 401) : json({ id: 'u1' });
  };
  await sonnetApi.profile();
  assert.equal(refreshes, 1); assert.equal(requests, 2); assert.equal(sonnetApi.isSignedIn(), true);
});

test('server logout clears the local session before the remote call', options, async () => {
  seed(); let observed = false;
  globalThis.fetch = async (_url, init) => { observed = init?.credentials === 'include'; return json(null); };
  await sonnetApi.logout();
  assert.equal(observed, true); assert.equal(sonnetApi.isSignedIn(), false);
});

test('mutations keep UNKNOWN semantics when the response is lost', options, async () => {
  seed();
  globalThis.fetch = async () => { throw new Error('connection lost after commit'); };
  await assert.rejects(sonnetApi.redeem('code'), (error: AccountError) => error.uncertain && /结果未知/.test(error.message));
});

test('only active openai groups qualify and payment limits intersect', options, () => {
  const groups = [{ id: 1, name: 'chat', platform: 'anthropic', status: 'active' }, { id: 2, name: 'inactive', platform: 'openai', status: 'inactive' }, { id: 3, name: 'valid', platform: 'openai', status: 'active' }];
  assert.deepEqual(openAiGroups(groups).map(group => group.id), [3]);
  const checkout = { global_min: 10, global_max: 100, methods: {}, balance_disabled: false, balance_recharge_multiplier: 1, recharge_fee_rate: 0 };
  assert.deepEqual(rechargeBounds(checkout, { single_min: 20, single_max: 200, fee_rate: 0, available: true }), { min: 20, max: 100 });
  assert.equal(gatewayBaseUrl(), 'https://iotmate.net/v1');
  assert.equal(safeHttpUrl('javascript:alert(1)'), undefined);
});

test('checkout catalog without available exposes Alipay and WeChat and preserves the selected order type', options, async () => {
  seed();
  const checkoutResponse = { global_min: 1, global_max: 200, balance_disabled: false, balance_recharge_multiplier: 1, recharge_fee_rate: 0, methods: {
    alipay: { payment_type: 'alipay', currency: 'CNY', fee_rate: 0, daily_limit: 1000, single_min: 1, single_max: 200 },
    wxpay: { payment_type: 'wxpay', currency: 'CNY', fee_rate: 0, daily_limit: 1000, single_min: 1, single_max: 200 },
    disabled: { currency: 'CNY', fee_rate: 0, single_min: 1, single_max: 200, available: false },
  } };
  globalThis.fetch = async (url, init) => {
    if (String(url).endsWith('checkout-info')) return json(checkoutResponse);
    assert.equal(String(url), '/api/sonnet/payment/orders');
    assert.equal(JSON.parse(String(init?.body)).payment_type, 'wxpay');
    return json({ order_id: 1 });
  };
  const checkout = await sonnetApi.checkoutInfo();
  assert.deepEqual(Object.keys(checkout.methods).filter(name => checkout.methods[name].available), ['alipay', 'wxpay']);
  assert.deepEqual(rechargeBounds(checkout, checkout.methods.alipay), { min: 1, max: 200 });
  assert.deepEqual(rechargeBounds(checkout, checkout.methods.wxpay), { min: 1, max: 200 });
  await sonnetApi.createRechargeOrder(20, 'wxpay');
});

test('daily recharge allowance distinguishes missing data from an explicit exhausted balance', options, () => {
  const checkout = { global_min: 1, global_max: 200, methods: {}, balance_disabled: false, balance_recharge_multiplier: 1, recharge_fee_rate: 0 };
  const method = { single_min: 1, single_max: 200, fee_rate: 0, available: true, daily_limit: 1000 };
  assert.deepEqual(rechargeBounds(checkout, method), { min: 1, max: 200 });
  assert.deepEqual(rechargeBounds(checkout, { ...method, daily_remaining: 25 }), { min: 1, max: 25 });
  assert.deepEqual(rechargeBounds(checkout, { ...method, daily_remaining: 0 }), { min: 1, max: 0 });
});

test('key usage combines the upstream daily batch with current calendar month totals', options, async () => {
  seed();
  const calls: string[] = [];
  globalThis.fetch = async (url) => {
    calls.push(String(url));
    if (String(url).includes('usage/dashboard/api-keys-usage')) return json({ stats: { '7': { api_key_id: 7, today_actual_cost: 1.25, total_actual_cost: 9.5 } } });
    if (String(url).includes('usage/stats')) return json({ total_actual_cost: 4.75 });
    throw new Error(`unexpected request ${String(url)}`);
  };

  const usage = await sonnetApi.listKeyUsage([7, 7]);
  assert.deepEqual(usage['7'], { today_actual_cost: 1.25, total_actual_cost: 9.5, month_actual_cost: 4.75 });
  assert.equal(calls.filter(url => url.includes('usage/stats')).length, 1);
  assert.match(calls.find(url => url.includes('usage/stats'))!, /start_date=\d{4}-\d{2}-01/);
});
