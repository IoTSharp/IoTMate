import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import { fileURLToPath } from 'node:url';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
const run = promisify(execFile);
const webRoot = fileURLToPath(new URL('../dist/', import.meta.url));
const output = path.resolve(process.argv[2] || fileURLToPath(new URL('../../../output/settings-help-about/', import.meta.url)));
fs.mkdirSync(output, { recursive: true });
const conversation = { id: 'b11f69e5-2508-410e-ac34-4ade3aa77df0', title: '设置验收', createdAt: '2026-10-29T00:00:00Z', updatedAt: '2026-10-29T00:00:00Z', messages: [] };
const user = { id: 93471, username: 'Tibo 验收', email: 'settings@example.test', role: 'user', balance: 0, status: 'active' };
const server = http.createServer((req, res) => {
  const url = new URL(req.url, 'http://localhost');
  const json = value => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(value)); };
  if (url.pathname === '/api/sonnet/user/profile') return json({ code: 0, data: user });
  if (url.pathname === '/api/sonnet/settings/public') return json({ code: 0, data: { site_name: 'Tibo' } });
  if (url.pathname === '/api/sonnet/groups/available') return json({ code: 0, data: [] });
  if (url.pathname === '/api/sonnet/keys') return json({ code: 0, data: { items: [], total: 0, page: 1, page_size: 10 } });
  if (url.pathname === '/api/tibo/conversations') return json([conversation]);
  if (url.pathname === '/api/tibo/conversations/' + conversation.id) return json(conversation);
  if (url.pathname === '/v1/models') return json({ data: [{ id: 'gpt-6.1-sol' }, { id: 'gpt-image-2' }, { id: 'gpt-image-2.5-flare' }] });
  if (url.pathname.startsWith('/api/') || url.pathname.startsWith('/v1/')) { res.writeHead(404); res.end(); return; }
  let target = path.resolve(webRoot, '.' + decodeURIComponent(url.pathname));
  if (target !== path.resolve(webRoot) && !target.startsWith(path.resolve(webRoot) + path.sep)) { res.writeHead(403); res.end(); return; }
  if (!fs.existsSync(target) || !fs.statSync(target).isFile()) target = path.join(webRoot, 'index.html');
  res.setHeader('Content-Type', { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.svg': 'image/svg+xml', '.json': 'application/json' }[path.extname(target)] || 'application/octet-stream');
  fs.createReadStream(target).pipe(res);
});
await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
const session = '-s=tibo-settings-' + Date.now();
const cli = async args => {
  const result = await run('C:/Program Files/PowerShell/7/pwsh.exe', ['-NoProfile', '-File', 'C:/Users/mysti/.codex/skills/playwright/scripts/playwright_cli.ps1', session, ...args], { cwd: output, timeout: 80000, maxBuffer: 1024 * 1024, windowsHide: true });
  if (/^### Error/m.test(result.stdout)) throw new Error(result.stdout);
  return result.stdout;
};
try {
  await cli(['open', `http://127.0.0.1:${server.address().port}/workbench`]);
  const result = await cli(['run-code', '--filename', fileURLToPath(new URL('./settings-help-about.browser.js', import.meta.url))]);
  fs.writeFileSync(path.join(output, 'browser-verification.log'), result);
  const line = result.split(/\r?\n/).find(line => line.startsWith('{"status":"PASS"'));
  if (!line) throw new Error('Browser receipt missing');
  fs.writeFileSync(path.join(output, 'browser-verification.json'), line + '\n');
  console.log(line);
} catch (error) {
  try { fs.writeFileSync(path.join(output, 'failure-snapshot.txt'), await cli(['snapshot'])); } catch {}
  throw error;
} finally {
  try { await cli(['close']); } finally { server.closeAllConnections(); await new Promise(resolve => server.close(resolve)); }
}
