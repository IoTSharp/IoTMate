import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import net from 'node:net';
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

// Uses the existing host Playwright/Chrome installation; no install/download step.
const require = createRequire(import.meta.url);
const { chromium } = require(require.resolve('playwright', { paths: [path.join(process.env.APPDATA, 'npm/node_modules/@playwright/cli')] }));
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
const output = path.join(root, 'output/playwright/phase1');
fs.mkdirSync(output, { recursive: true });
const executable = process.env.TIBO_TEST_EXE || path.join(root, 'apps/tibo-client/bin/Release/net10.0-windows/win-x64/Tibo.exe');
let browser, client;
const processRecords = [];
const checks = [];
const errors = [];
const requests = [];
let orderId = 1, keyId = 2, lostRedeem = false, expired = false, rejectRefresh = false;
const user = { id: 1, username: '真实资料', email: 'phase1@example.test', role: 'user', status: 'active', balance: 20, avatar_url: null };
let keys = [{ id: 1, name: '原有应用', key: 'sk-list-secret-must-not-render', status: 'active', group_id: 3, group: { id: 3, name: 'OpenAI 账户组' } }];
const orders = [];
const json = (response, data, status = 200) => { response.writeHead(status, { 'Content-Type': 'application/json' }); response.end(JSON.stringify(status < 400 ? { code: 0, data } : { code: status, message: String(data) })); };
const pageOf = (items, page) => ({ items: items.slice((page - 1) * 10, page * 10), total: items.length, page, page_size: 10 });
const fixture = http.createServer(async (request, response) => {
  const deadline = setTimeout(() => { request.destroy(); response.destroy(); }, 5000);
  try {
    const url = new URL(request.url, 'http://fixture');
    if (url.pathname === '/avatar.png') { response.writeHead(200, { 'Content-Type': 'image/png' }); response.end(Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6rtQAAAAASUVORK5CYII=', 'base64')); return; }
    let raw = '', chunks = 0;
    for await (const chunk of request) { if (++chunks > 64 || raw.length + chunk.length > 65536) throw new Error('request exceeded fixture bound'); raw += chunk; }
    const body = raw ? JSON.parse(raw) : {};
    requests.push({ path: url.pathname, method: request.method });
    assert.ok(requests.length <= 300, 'fixture maximum 300 requests');
    const route = url.pathname.replace(/^\/api\/v1\//, '');
    if (route === 'settings/public') return json(response, { registration_enabled: true, email_verify_enabled: true, invitation_code_enabled: false, turnstile_enabled: false, password_reset_enabled: true });
    if (route === 'auth/refresh') { if (rejectRefresh) return json(response, 'refresh expired', 401); expired = false; return json(response, { access_token: 'fresh-token', refresh_token: 'fresh-refresh' }); }
    if (route === 'auth/logout') { response.writeHead(204); response.end(); return; }
    if (route === 'auth/register') { assert.equal(body.verify_code, '123456'); assert.equal(body.invitation_code, 'invite'); return json(response, { access_token: 'test-token', refresh_token: 'test-refresh', user: { username: '不能信任登录返回资料' } }); }
    if (route === 'auth/login') return json(response, { access_token: 'test-token', refresh_token: 'test-refresh' });
    if (['auth/send-verify-code', 'auth/forgot-password', 'auth/reset-password'].includes(route)) return json(response, { message: 'accepted' });
    if (!request.headers.authorization || expired) return json(response, 'expired token', 401);
    if (url.pathname === '/v1/models') { response.writeHead(200, { 'Content-Type': 'application/json' }); response.end(JSON.stringify({ data: [{ id: 'model-fixture' }] })); return; }
    if (route === 'user/profile') return json(response, user);
    if (route === 'user') { Object.assign(user, body); return json(response, user); }
    if (route === 'user/password') { assert.equal(body.old_password, 'original-password'); assert.equal(body.new_password, 'new-password'); return json(response, { message: 'changed' }); }
    if (route === 'groups/available') return json(response, [{ id: 2, name: 'OpenAI chat 名称不能误判', platform: 'anthropic', status: 'active' }, { id: 3, name: 'OpenAI 账户组', platform: 'openai', status: 'active' }]);
    if (route === 'payment/checkout-info') return json(response, { methods: { alipay: { available: true, single_min: 10, single_max: 100, currency: 'CNY', fee_rate: 1 }, unavailable: { available: false } }, global_min: 5, global_max: 200, balance_disabled: false, balance_recharge_multiplier: 1, recharge_fee_rate: 1 });
    if (route === 'payment/orders/my') return json(response, pageOf(orders, Number(url.searchParams.get('page') || 1)));
    if (route === 'payment/orders' && request.method === 'POST') {
      assert.equal(body.return_url, 'https://tibo.pw/payment/result');
      const order = { id: orderId++, amount: body.amount, pay_amount: body.amount * 1.01, payment_type: body.payment_type, status: 'PENDING', out_trade_no: 'fixture-order', expires_at: '2030-01-01T00:00:00Z', pay_url: 'https://pay.example.test/order' };
      orders.unshift(order); return json(response, { ...order, order_id: order.id });
    }
    if (/^payment\/orders\/\d+$/.test(route)) return json(response, orders.find(order => order.id === Number(route.split('/')[2])));
    if (route === 'redeem') { user.balance += 5; return lostRedeem ? json(response, 'reply lost after commit', 502) : json(response, { code: body.code, value: 5, status: 'used', type: 'balance', new_balance: user.balance }); }
    if (route === 'keys' && request.method === 'GET') return json(response, pageOf(keys, Number(url.searchParams.get('page') || 1)));
    if (route === 'keys' && request.method === 'POST') { assert.equal(body.group_id, 3); const key = { id: keyId++, key: 'sk-generated-test-only-' + keyId, name: body.name, status: 'active', group_id: 3, group: { id: 3, name: 'OpenAI 账户组' } }; keys.unshift(key); return json(response, key); }
    if (/^keys\/\d+$/.test(route)) { const id = Number(route.split('/')[1]); if (request.method === 'DELETE') keys = keys.filter(key => key.id !== id); else Object.assign(keys.find(key => key.id === id), body); return json(response, keys.find(key => key.id === id) || { message: 'deleted' }); }
    return json(response, 'fixture endpoint missing', 404);
  } catch (error) { errors.push(error.message); if (!response.headersSent) json(response, error.message, 500); }
  finally { clearTimeout(deadline); }
});
const listen = server => new Promise(resolve => server.listen(0, '127.0.0.1', () => resolve(server.address().port)));
const reserve = net.createServer();
const nativePort = await listen(reserve); await new Promise(resolve => reserve.close(resolve));
const fixturePort = await listen(fixture);
const base = `http://127.0.0.1:${nativePort}`;
const watchdog = setTimeout(() => { errors.push('180 second wall-clock limit'); void cleanup().finally(() => process.exit(124)); }, 180000);
async function cleanup() {
  clearTimeout(watchdog);
  if (browser) { await browser.close(); browser = null; }
  if (client && client.exitCode === null) {
    // This live ChildProcess handle and recorded command establish task ownership.
    execFileSync('C:/Windows/System32/taskkill.exe', ['/PID', String(client.pid), '/T', '/F'], { windowsHide: true, stdio: 'ignore', timeout: 5000 });
    await Promise.race([new Promise(resolve => client.once('exit', resolve)), new Promise(resolve => setTimeout(resolve, 2000))]);
  }
  fixture.closeAllConnections(); await new Promise(resolve => fixture.close(resolve));
}
try {
  client = spawn(executable, ['--headless', `--urls=${base}`], { cwd: root, windowsHide: true, env: { ...process.env, TIBO_ACCOUNT_ORIGIN: `http://127.0.0.1:${fixturePort}` }, stdio: ['ignore', 'pipe', 'pipe'] });
  processRecords.push({ pid: client.pid, parentPid: process.pid, started: new Date().toISOString(), command: executable, args: ['--headless', `--urls=${base}`] });
  let logs = ''; const capture = chunk => { if (logs.length < 32000) logs += chunk; };
  client.stdout.on('data', capture); client.stderr.on('data', capture);
  client.on('error', error => errors.push(error.message));
  let ready = false;
  for (let attempt = 0; attempt < 40; attempt++) { if (client.exitCode !== null) throw new Error(`client exited: ${logs}`); try { const r = await fetch(base + '/index.html', { signal: AbortSignal.timeout(500) }); if (r.ok) { ready = true; break; } } catch {} await new Promise(resolve => setTimeout(resolve, 100)); }
  assert.ok(ready, `native host readiness failed: ${logs}`);
  const request = async (route, init = {}) => fetch(base + route, { ...init, signal: AbortSignal.timeout(3000) });
  assert.equal((await request('/api/sonnet/admin/users')).status, 404);
  assert.equal((await request('/api/sonnet/user/profile', { headers: { Origin: 'https://foreign.example.test' } })).status, 403);
  assert.equal((await request('/api/sonnet/user', { method: 'PUT', body: 'x'.repeat(65537) })).status, 413);
  checks.push('native embedded assets, allowlist, cross-site rejection and body cap');
  browser = await chromium.launch({ executablePath: path.join(process.env.LOCALAPPDATA, 'Google/Chrome/Application/chrome.exe'), headless: true, timeout: 15000 });
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 }, permissions: ['clipboard-read', 'clipboard-write'] });
  const page = await context.newPage(); page.setDefaultTimeout(5000); page.setDefaultNavigationTimeout(10000); page.on('pageerror', error => errors.push(error.message));
  await page.goto(base);
  fs.writeFileSync(path.join(output, 'initial-snapshot.txt'), await page.locator('body').ariaSnapshot());
  await page.getByRole('button', { name: /访客工作区/ }).click();
  const panel = page.getByRole('dialog');
  await panel.getByRole('button', { name: '注册', exact: true }).click();
  await panel.getByLabel('邮箱', { exact: true }).fill(user.email);
  await panel.getByLabel('密码', { exact: true }).fill('original-password');
  await panel.getByLabel('邀请码', { exact: false }).fill('invite');
  await panel.getByLabel('邮箱验证码', { exact: true }).fill('123456');
  await panel.getByRole('button', { name: '发送邮箱验证码' }).click();
  await panel.getByRole('button', { name: '创建 Sonnet 账户' }).click();
  await panel.getByText('真实资料', { exact: true }).waitFor();
  assert.equal(await page.getByText('不能信任登录返回资料').count(), 0);
  checks.push('email verification registration, invitation payload and fresh profile read');
  await panel.getByLabel('用户名', { exact: true }).fill('测试账户');
  await panel.getByLabel('头像图片地址（留空移除）').fill(`http://127.0.0.1:${fixturePort}/avatar.png`);
  await panel.getByRole('button', { name: '保存资料' }).click(); await panel.getByText('资料已保存并重新读取。').waitFor();
  assert.equal(user.username, '测试账户');
  await page.screenshot({ path: path.join(output, 'desktop-account.png'), fullPage: true });
  expired = true; await panel.getByRole('button', { name: '刷新余额', exact: true }).click(); await panel.getByText('余额与账户状态已刷新。').waitFor();
  assert.ok(requests.some(item => item.path.endsWith('/auth/refresh'))); checks.push('profile/avatar writes and 401 token refresh through native proxy');
  await panel.getByRole('button', { name: '充值与订单' }).click();
  await panel.getByLabel('充值金额').fill('5'); assert.equal(await panel.getByRole('button', { name: '创建支付订单' }).isDisabled(), true);
  await panel.getByLabel('充值金额').fill('20'); await panel.getByRole('button', { name: '创建支付订单' }).click(); await panel.getByText('新建订单 #1').waitFor();
  assert.equal(await panel.getByRole('link', { name: '打开支付入口' }).getAttribute('href'), 'https://pay.example.test/order');
  orders[0].status = 'COMPLETED'; user.balance += 20;
  await panel.getByRole('button', { name: '刷新此订单与余额' }).click(); await panel.getByText('订单状态：COMPLETED。账户余额已重新读取。').waitFor(); checks.push('checkout bounds, order creation, payment entry, status and balance reconciliation');
  await panel.getByRole('button', { name: '兑换码', exact: true }).click(); await panel.getByLabel('兑换码', { exact: true }).fill('GOOD'); await panel.getByRole('button', { name: '提交兑换' }).click(); await panel.getByText('兑换已由服务确认，账户余额已刷新。').waitFor();
  assert.equal(user.balance, 45); checks.push('redemption result and authoritative balance refresh');
  lostRedeem = true; await panel.getByLabel('兑换码', { exact: true }).fill('UNKNOWN'); await panel.getByRole('button', { name: '提交兑换' }).click(); await panel.getByText(/有一项操作结果尚未确认/).waitFor(); assert.equal(await panel.getByRole('button', { name: '提交兑换' }).isDisabled(), true);
  await panel.getByRole('button', { name: '刷新余额', exact: true }).click(); await panel.getByText('余额与账户状态已刷新。').waitFor(); assert.equal(await panel.getByRole('button', { name: '提交兑换' }).isDisabled(), true);
  assert.equal(requests.filter(item => item.path.endsWith('/redeem')).length, 2); await panel.getByRole('button', { name: '我已核对结果，解除提交暂停' }).click(); lostRedeem = false; checks.push('unknown mutation remains blocked after balance refresh; no duplicate submission');
  await panel.getByRole('button', { name: 'API Key', exact: true }).click(); await panel.getByText('原有应用', { exact: true }).waitFor();
  assert.equal(await panel.getByText('sk-list-secret-must-not-render').count(), 0); assert.equal(await panel.getByLabel('OpenAI 分组').locator('option').count(), 1);
  await panel.getByLabel('Key 名称').fill('新应用'); await panel.getByRole('button', { name: '创建兼容 Key' }).click(); await panel.getByText('仅本次展示 · 新应用').waitFor();
  await panel.getByRole('button', { name: '复制新 Key' }).click(); await panel.getByText('已复制。', { exact: true }).waitFor();
  await panel.getByRole('button', { name: '验证新 Key' }).click(); await panel.getByText(/模型列表鉴权通过/).waitFor(); await panel.getByLabel('我已安全保存新 Key').check(); await panel.getByRole('button', { name: '隐藏完整 Key' }).click();
  assert.equal(await panel.getByText(/sk-generated-test-only/).count(), 0); checks.push('strict OpenAI group, masked list, create/copy/hide and models authentication');
  let original = panel.locator('.account-list-row').filter({ hasText: '原有应用' }); await original.getByRole('button', { name: '禁用', exact: true }).click(); await panel.getByRole('button', { name: '确认操作' }).click(); await original.getByRole('button', { name: '启用', exact: true }).click();
  original = panel.locator('.account-list-row').filter({ hasText: '#1 ·' }); await original.getByRole('button', { name: '删除', exact: true }).click(); await panel.getByRole('button', { name: '确认操作' }).click(); await panel.getByText('Key 操作已由服务确认。').waitFor(); assert.equal(keys.some(key => key.id === 1), false);
  checks.push('disable/enable and confirmation-protected deletion');
  await page.setViewportSize({ width: 390, height: 844 }); await page.screenshot({ path: path.join(output, 'mobile-keys.png'), fullPage: true });
  assert.equal(await panel.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true); checks.push('mobile account dialog without horizontal overflow');
  await panel.getByRole('button', { name: '退出', exact: true }).click(); await panel.getByRole('button', { name: '登录 Sonnet 账户' }).waitFor(); assert.equal(await page.evaluate(() => sessionStorage.getItem('tibo.access_token')), null); checks.push('remote logout and local credential/private state cleanup');
  await panel.getByRole('button', { name: '忘记密码', exact: true }).click(); await panel.getByRole('button', { name: '发送重置邮件' }).click(); await panel.getByText(/重置请求已提交/).waitFor();
  await panel.getByRole('button', { name: '重置密码', exact: true }).click(); await panel.getByLabel('新密码', { exact: true }).fill('new-password'); await panel.getByLabel('邮件中的重置令牌').fill('test-reset-token'); await panel.getByRole('button', { name: '确认重置密码' }).click(); await panel.getByText('密码已重置，请重新登录。').waitFor(); checks.push('forgot/reset password and return to login');
  const login = async () => { await panel.getByLabel('邮箱', { exact: true }).fill(user.email); await panel.getByLabel('密码', { exact: true }).fill('original-password'); await panel.getByRole('button', { name: '登录 Sonnet 账户' }).click(); await panel.getByText('账户已连接，资料和余额已从服务读取。').waitFor(); };
  await login(); await panel.getByRole('button', { name: '账户与会话' }).click(); await panel.getByLabel('当前密码').fill('original-password'); await panel.getByLabel('新密码', { exact: true }).fill('new-password'); await panel.getByRole('button', { name: '修改并重新登录' }).click(); await panel.getByText('密码已修改，请使用新密码登录。').waitFor(); checks.push('authenticated password change clears session');
  await login(); expired = true; rejectRefresh = true; await panel.getByRole('button', { name: '刷新余额', exact: true }).click(); await panel.getByRole('button', { name: '登录 Sonnet 账户' }).waitFor(); assert.equal(await page.evaluate(() => sessionStorage.getItem('tibo.access_token')), null); checks.push('expired refresh returns to login and removes private account content');
  assert.deepEqual(errors, []);
  console.log(JSON.stringify({ status: 'PASS', checks, requestCount: requests.length }, null, 2));
} catch (error) { errors.push(error.stack || error.message); console.error(error); process.exitCode = 1; }
finally {
  await cleanup();
  fs.writeFileSync(path.join(output, 'receipt.json'), JSON.stringify({ at: new Date().toISOString(), executable, checks, errors, processes: processRecords, clientExited: client?.exitCode !== null, fixtureClosed: !fixture.listening }, null, 2));
}
