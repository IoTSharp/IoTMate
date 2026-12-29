import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import { spawn } from 'node:child_process';
import { verifyPoseImport } from './pose-import-check.mjs';
import { fileURLToPath } from 'node:url';
import { verifyPoseBrowser } from './pose-browser-host.mjs';
import { setTimeout as delay } from 'node:timers/promises';

const root = new URL('../', import.meta.url);
const token = fs.readFileSync(process.env.TIBO_TEST_TOKEN_FILE, 'utf8').trim();
const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6rtQAAAAASUVORK5CYII=', 'base64');
const selectedImageModel = 'gpt-image-2.5-flare';
const defaultImageModel = 'gpt-image-1.5';
const selectedModelPrompt = 'Please visualize the feeling we discussed';
const selectedModelToolPrompt = 'a quiet blue seascape';
let upstreamLogins = 0, imageCalls = 0, editCalls = 0, toolReplies = 0, refreshes = 0, gatewayKeyCreates = 0;
let rejectNextEdit = false;
let denyNextEdit = false;
const imageModels = ['gpt-image-1', 'gpt-image-1.5', 'gpt-image-2', 'gpt-image-2.5-flare', 'gpt-image-2.5-sunburst'];
const editedModels = [];
const generatedModels = [];
const errors = [];
const upstream = http.createServer(async (req, res) => {
  try {
    const chunks = [];
    for await (const chunk of req) chunks.push(chunk);
    const rawBody = Buffer.concat(chunks);
    const multipart = String(req.headers['content-type'] || '').startsWith('multipart/form-data');
    const body = chunks.length && !multipart ? JSON.parse(rawBody.toString()) : {};
    const account = data => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify({ code: 0, data })); };
    const gateway = data => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)); };
    const profile = { id: body.email === 'other@example.test' ? 2 : 1, email: body.email || 'owner@example.test', username: body.email || 'owner', balance: 10 };
    if (req.url === '/api/v1/auth/login') { upstreamLogins++; return account({ access_token: 'account-only', refresh_token: 'refresh-only', expires_in: 60, user: profile }); }
    if (req.url === '/api/v1/auth/refresh') { refreshes++; return account({ access_token: 'account-only', refresh_token: 'refresh-rotated', expires_in: 3600 }); }
    if (req.url === '/api/v1/auth/logout') return account({});
    if (req.url === '/api/v1/settings/public') return account({ site_name: 'Tibo', registration_enabled: true });
    if (req.url === '/api/v1/groups/available') { assert.equal(req.headers.authorization, 'Bearer account-only'); return account([{ id: 5, platform: 'openai', status: 'active' }]); }
    if (req.url === '/api/v1/keys') { assert.equal(req.method, 'POST'); assert.equal(req.headers.authorization, 'Bearer account-only'); gatewayKeyCreates++; return account({ id: 7, key: 'gateway-only' }); }
    if (req.url === '/v1/models') { assert.equal(req.headers.authorization, 'Bearer gateway-only'); return gateway({ data: [{ id: 'test-chat' }, ...imageModels.map(id => ({ id }))] }); }
    if (req.url === '/v1/images/generations') {
      assert.equal(req.headers.authorization, 'Bearer gateway-only');
      assert.equal(body.response_format, 'b64_json');
      generatedModels.push(body.model);
      imageCalls++;
      if (body.prompt === selectedModelToolPrompt && body.model === 'gpt-image-2') {
        res.statusCode = 400;
        return gateway({ error: { message: 'Model "gpt-image-2" is not available for this group' } });
      }
      return gateway({ data: [imageCalls === 1 ? { url: 'data:image/png;base64,' + png.toString('base64') } : { b64_json: png.toString('base64') }] });
    }
    if (req.url === '/v1/images/edits') {
      assert.equal(req.headers.authorization, 'Bearer gateway-only');
      assert.ok(multipart);
      const form = await new Response(rawBody, { headers: { 'Content-Type': req.headers['content-type'] } }).formData();
      assert.ok(imageModels.includes(form.get('model')));
      editedModels.push(form.get('model'));
      assert.equal(form.get('size'), '1024x1536');
      assert.equal(form.get('n'), '1');
      assert.equal(form.get('output_format'), 'png');
      assert.equal(form.get('input_fidelity'), null);
      assert.match(form.get('prompt'), /姿势：/);
      const reference = form.get('image[]');
      assert.equal(reference.type, 'image/png');
      assert.equal(form.getAll('image[]').length, 1);
      const referencePath = process.env.TIBO_TEST_POSE_BUNDLE && /^full_sexy_P001_/.test(reference.name)
        ? `${process.env.TIBO_TEST_POSE_BUNDLE}/references/${reference.name}`
        : new URL(`../SeedData/PoseLibrary/${reference.name}`, import.meta.url);
      assert.deepEqual(Buffer.from(await reference.arrayBuffer()), fs.readFileSync(referencePath));
      editCalls++;
      if (rejectNextEdit) { rejectNextEdit = false; res.statusCode = 503; return gateway({ message: 'Temporary upstream failure' }); }
      if (denyNextEdit) { denyNextEdit = false; res.statusCode = 400; return gateway({ error: { message: 'Selected model does not support edits for this account.' } }); }
      return gateway({ data: [{ b64_json: png.toString('base64') }] });
    }
    if (req.url === '/v1/chat/completions') {
      assert.equal(req.headers.authorization, 'Bearer gateway-only');
      if (body.messages.some(item => item.content?.includes('会话标题助手'))) return gateway({ choices: [{ message: { role: 'assistant', content: '静谧海景图片创作' } }] });
      assert.equal(body.model, 'test-chat');
      if (body.messages.some(item => item.role === 'tool')) { toolReplies++; return gateway({ choices: [{ message: { role: 'assistant', content: 'Saved image is ready.' } }] }); }
      assert.equal(body.tools[0].function.name, 'generate_image');
      assert.equal(body.tool_choice, 'auto');
      if (body.messages.at(-1).content === 'Explain the phrase generate image without making one') return gateway({ choices: [{ message: { content: 'An explanation only.' } }] });
      const args = body.messages.at(-1).content === selectedModelPrompt
        ? { prompt: selectedModelToolPrompt, size: '1024x1024', model: 'gpt-image-2' }
        : { prompt: 'a geometric landscape', size: '1024x1024' };
      return gateway({ choices: [{ message: { role: 'assistant', content: null, tool_calls: [{ id: 'call-1', type: 'function', function: { name: 'generate_image', arguments: JSON.stringify(args) } }] } }] });
    }
    throw new Error('unexpected upstream route: ' + req.url);
  } catch (error) { errors.push(error.message); res.statusCode = 500; res.end(JSON.stringify({ message: 'fixture failed' })); }
});
await new Promise(resolve => upstream.listen(0, '127.0.0.1', resolve));
const fixturePort = upstream.address().port;
let app;
const logs = [];
const base = `http://127.0.0.1:${process.env.TIBO_TEST_PORT || 28090}`;
async function start() {
  app = spawn('C:/Program Files/dotnet/dotnet.exe', ['bin/Release/net10.0/IoTMate.OnlineApi.dll'], { cwd: root, windowsHide: true, env: { ...process.env,
    ASPNETCORE_URLS: base,
    ASPNETCORE_ENVIRONMENT: 'Development',
    ConnectionStrings__SonnetDB: `Data Source=sonnetdb+http://127.0.0.1:25081/tibo_release;Token=${token};Timeout=15;Protocol=frame-http2`,
    Sub2Api__BaseUrl: `http://127.0.0.1:${fixturePort}/api/v1`,
    TiboGeneration__DefaultImageModel: defaultImageModel,
    DataProtection__KeyPath: process.env.TIBO_TEST_KEY_PATH || fileURLToPath(new URL('../../.codex-output/tibo-release-keys', root)),
    Logging__LogLevel__Default: 'Warning',
  } });
  app.stdout.on('data', data => logs.push(data.toString())); app.stderr.on('data', data => logs.push(data.toString()));
  for (let i = 0; i < 70; i++) {
    if (app.exitCode !== null) throw new Error('API exited: ' + logs.join('').slice(-6000));
    try { if ((await fetch(base + '/health', { signal: AbortSignal.timeout(1000) })).ok) return; } catch {}
    await delay(300);
  }
  throw new Error('API startup timed out: ' + logs.join('').slice(-6000));
}
async function stop() {
  if (app && app.exitCode === null && app.signalCode === null) {
    app.kill();
    await Promise.race([new Promise(resolve => app.once('exit', resolve)), delay(3000)]);
    if (app.exitCode === null && app.signalCode === null) throw new Error('owned API process did not terminate');
  }
}
async function call(path, cookie, body, method) {
  const response = await fetch(base + path, { method: method || (body ? 'POST' : 'GET'), headers: { 'Content-Type': 'application/json', 'X-Tibo-Request': '1', ...(cookie ? { Cookie: cookie } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}), signal: AbortSignal.timeout(20000) });
  if (!response.ok) throw new Error(`${response.status}: ${await response.text()} ${logs.join('').slice(-4000)}`);
  return response;
}
async function login(email) {
  const response = await call('/api/sonnet/auth/login', null, { email, password: 'local-test-password' });
  const content = await response.json();
  assert.equal(content.data.authenticated, true);
  assert.equal(content.data.gateway_key_ready, true);
  assert.equal(content.data.access_token, undefined);
  assert.ok(response.headers.get('set-cookie').includes('httponly'));
  return response.headers.get('set-cookie').split(';')[0];
}
try {
  await start();
  const cookie = await login('owner@example.test');
  assert.equal(gatewayKeyCreates, 1);
  await call('/v1/models', cookie);
  const conversation = await (await call('/api/tibo/conversations', cookie, {})).json();
  const generatePath = `/api/tibo/conversations/${conversation.id}/generate`;
  const result = await (await call(generatePath, cookie, { prompt: selectedModelPrompt, mode: 'chat', model: 'test-chat', imageModel: selectedImageModel })).json();
  assert.equal(result.messages.filter(item => item.imageUrl).length, 1);
  const imageMessage = result.messages.find(item => item.imageUrl);
  assert.equal(imageMessage.model, selectedImageModel);
  assert.deepEqual(generatedModels, [selectedImageModel]);
  const url = imageMessage.imageUrl;
  assert.deepEqual(Buffer.from(await (await call(url, cookie)).arrayBuffer()), png);
  const onlyText = await (await call(`/api/tibo/conversations/${conversation.id}/generate`, cookie, { prompt: 'Explain the phrase generate image without making one', mode: 'chat', model: 'test-chat' })).json();
  assert.equal(onlyText.messages.length, 1); assert.equal(onlyText.messages[0].mode, 'chat'); assert.equal(imageCalls, 1);
  assert.equal((await fetch(base + '/api/tibo/pose-library')).status, 401);
  const poseLibrary = await (await call('/api/tibo/pose-library', cookie)).json();
  assert.equal(poseLibrary.items.length, 4);
  assert.equal(poseLibrary.referenceInput, 'selected-image-model');
  assert.equal(new Set(poseLibrary.items.map(item => item.category)).size, 4);
  for (const pose of poseLibrary.items) {
    const reference = await call(pose.referenceImageUrl, cookie);
    assert.equal(reference.headers.get('content-type'), 'image/png');
    assert.deepEqual(Buffer.from(await reference.arrayBuffer()), fs.readFileSync(new URL(`../SeedData/PoseLibrary/${pose.id}.png`, import.meta.url)));
  }
  const poseRequest = { prompt: '保留蓝色上衣与白色背景', mode: 'image', model: 'gpt-image-2', poseId: 'raised', includePoseReference: true, size: '1024x1536' };
  const poseResult = await (await call(generatePath, cookie, poseRequest)).json();
  assert.equal(editCalls, 1);
  assert.equal(imageCalls, 1);
  assert.deepEqual(Buffer.from(await (await call(poseResult.imageUrl, cookie)).arrayBuffer()), png);
  await call(generatePath, cookie, { ...poseRequest, includePoseReference: false });
  assert.equal(editCalls, 1); assert.equal(imageCalls, 2);
  for (const invalid of [{ poseId: '../raised' }, { poseId: null }, { mode: 'chat' }, { model: 'test-chat' }, { size: 'unsupported' }]) {
    const response = await fetch(base + generatePath, { method: 'POST', headers: { Cookie: cookie, 'Content-Type': 'application/json', 'X-Tibo-Request': '1' }, body: JSON.stringify({ ...poseRequest, ...invalid }), signal: AbortSignal.timeout(5000) });
    assert.equal(response.status, 400);
  }
  assert.equal(editCalls, 1); assert.equal(imageCalls, 2);
  rejectNextEdit = true;
  const unknown = await fetch(base + generatePath, { method: 'POST', headers: { Cookie: cookie, 'Content-Type': 'application/json', 'X-Tibo-Request': '1' }, body: JSON.stringify(poseRequest), signal: AbortSignal.timeout(10000) });
  assert.equal(unknown.status, 502);
  assert.equal((await unknown.json()).code, 'image_generation_unknown');
  assert.equal(editCalls, 2); assert.equal(imageCalls, 2);
  const matrixStarted = Date.now();
  for (const model of imageModels) {
    if (Date.now() - matrixStarted > 60000) throw new Error('Model matrix time limit');
    const generated = await (await call(generatePath, cookie, { ...poseRequest, model })).json();
    assert.equal(editedModels.at(-1), model);
    assert.equal(generated.messages[0].model, model);
    await call(generatePath, cookie, { ...poseRequest, model, includePoseReference: false });
    assert.equal(generatedModels.at(-1), model);
  }
  const editsBeforeRejection = editCalls;
  denyNextEdit = true;
  const denied = await fetch(base + generatePath, { method: 'POST', headers: { Cookie: cookie, 'Content-Type': 'application/json', 'X-Tibo-Request': '1' }, body: JSON.stringify({ ...poseRequest, model: 'gpt-image-2.5-flare' }), signal: AbortSignal.timeout(10000) });
  assert.equal(denied.status, 400);
  assert.equal((await denied.json()).message, 'Selected model does not support edits for this account.');
  assert.equal(editCalls, editsBeforeRejection + 1);
  const legacy = await (await call(generatePath, cookie, { prompt: 'Please create a geometric landscape', mode: 'chat', model: 'test-chat' })).json();
  assert.equal(generatedModels.at(-1), defaultImageModel);
  assert.equal(legacy.messages.find(item => item.imageUrl)?.model, defaultImageModel);
  for (const kind of ['writing', 'image']) {
    const first = await (await call(`/api/tibo/prompt-library?kind=${kind}&page=1&pageSize=3`, cookie)).json();
    const next = await (await call(`/api/tibo/prompt-library?kind=${kind}&page=2&pageSize=3`, cookie)).json();
    assert.equal(first.items.length, 3); assert.ok(first.pages > 1); assert.ok(first.categories.length > 1);
    assert.ok(next.items.every(item => !first.items.some(old => old.id === item.id)));
    const filtered = await (await call(`/api/tibo/prompt-library?kind=${kind}&category=${encodeURIComponent(first.items[0].category)}`, cookie)).json();
    assert.ok(filtered.items.every(item => item.category === first.items[0].category));
  }
  const other = await login('other@example.test');
  assert.equal((await fetch(base + url, { headers: { Cookie: other } })).status, 404);
  assert.equal((await fetch(base + poseResult.imageUrl, { headers: { Cookie: other } })).status, 404);
  assert.equal((await fetch(base + `/api/tibo/conversations/${conversation.id}`, { headers: { Cookie: other } })).status, 404);
  assert.equal((await fetch(base + '/api/tibo/conversations', { method: 'POST', headers: { Cookie: cookie } })).status, 403);
  await stop(); await start();
  const restored = await (await call(`/api/tibo/conversations/${conversation.id}`, cookie)).json();
  assert.ok(restored.messages.some(item => item.imageUrl === url));
  assert.ok(restored.messages.some(item => item.role === 'user' && item.content.includes('举臂') && item.content.includes('含参考图') && item.content.includes(poseRequest.prompt)));
  assert.ok(restored.messages.some(item => item.role === 'user' && item.content.includes('仅描述')));
  assert.ok(restored.messages.some(item => item.imageUrl === poseResult.imageUrl));
  assert.deepEqual(Buffer.from(await (await call(url, cookie)).arrayBuffer()), png);
  const newCookie = await login('owner@example.test');
  await call('/api/sonnet/auth/refresh', newCookie, {});
  await call(url, newCookie);
   assert.equal(upstreamLogins, 3); assert.equal(gatewayKeyCreates, 2); assert.equal(toolReplies, 2); assert.ok(refreshes >= 1); assert.deepEqual(errors, []);
   if (process.env.TIBO_POSE_BROWSER_OUTPUT) await verifyPoseBrowser(base, process.env.TIBO_POSE_BROWSER_OUTPUT);
   if (process.env.TIBO_TEST_POSE_BUNDLE) await verifyPoseImport({ base, call, cookie, generatePath, start, stop, token });
   assert.deepEqual(errors, []);
   console.log(JSON.stringify({ status: 'PASS', transport: 'SonnetDB HTTP/2 Frame', selectedImageModelsPreserved: imageModels, categoryAndPagination: true, upstreamRejectionPreserved: true, loginEnsuresGatewayKey: true, modelSelectedTool: true, noKeywordRouting: true, imageBytesRoundTrip: true, restartPersistence: true, ownerIsolation: true, csrfGuard: true, poseCatalogAndPackagedBytes: true, poseMultipart: true, poseHistory: true, rejectedInvalidPoseRequests: true, upstream503NoRetry: true, upstreamLogins, gatewayKeyCreates, imageCalls, editCalls, toolReplies, refreshes }));
} finally {
  await stop();
  upstream.closeAllConnections();
  await new Promise(resolve => upstream.close(resolve));
}
