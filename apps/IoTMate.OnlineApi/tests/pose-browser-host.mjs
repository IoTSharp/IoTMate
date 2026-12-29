import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import { fileURLToPath } from 'node:url';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';

const run = promisify(execFile);

export async function verifyPoseBrowser(apiOrigin, outputDirectory) {
  const webRoot = fileURLToPath(new URL('../../tibo-web/dist/', import.meta.url));
  const script = process.env.TIBO_POSE_BROWSER_SCRIPT || fileURLToPath(new URL('../../tibo-web/tests/pose-library.browser.js', import.meta.url));
  const wrapper = process.env.TIBO_PLAYWRIGHT_WRAPPER;
  if (!wrapper || !fs.existsSync(wrapper)) throw new Error('Set TIBO_PLAYWRIGHT_WRAPPER to the installed Playwright CLI PowerShell wrapper.');
  const server = http.createServer((req, res) => {
    if (req.url.startsWith('/api/') || req.url.startsWith('/v1/')) {
      const proxy = http.request(new URL(req.url, apiOrigin), { method: req.method, headers: { ...req.headers, host: new URL(apiOrigin).host }, timeout: 20000 }, upstream => {
        res.writeHead(upstream.statusCode, upstream.headers);
        upstream.pipe(res);
      });
      proxy.on('error', () => { res.writeHead(502); res.end(); });
      proxy.on('timeout', () => proxy.destroy());
      req.pipe(proxy);
      return;
    }
    const pathname = decodeURIComponent(new URL(req.url, 'http://localhost').pathname);
    let target = path.resolve(webRoot, '.' + pathname);
    if (target !== path.resolve(webRoot) && !target.startsWith(path.resolve(webRoot) + path.sep)) { res.writeHead(403); res.end(); return; }
    if (!fs.existsSync(target) || !fs.statSync(target).isFile()) target = path.join(webRoot, 'index.html');
    res.setHeader('Content-Type', { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.svg': 'image/svg+xml' }[path.extname(target)] || 'application/octet-stream');
    fs.createReadStream(target).pipe(res);
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const session = `-s=tibo-pose-ui-${Date.now()}`;
  const pwsh = 'C:/Program Files/PowerShell/7/pwsh.exe';
  const cli = async args => {
    const result = await run(pwsh, ['-NoProfile', '-File', wrapper, session, ...args], { cwd: outputDirectory, timeout: 80000, maxBuffer: 1024 * 1024, windowsHide: true });
    if (/^### Error/m.test(result.stdout)) throw new Error(result.stdout);
    return result.stdout;
  };
  try {
    await cli(['open', `http://127.0.0.1:${server.address().port}`]);
    const output = await cli(['run-code', '--filename', script]);
    fs.writeFileSync(path.join(outputDirectory, 'browser-integration.log'), output);
    if (!output.includes('"status": "PASS"') && !output.includes('"status":"PASS"')) throw new Error('Browser did not return a PASS receipt.');
    console.log('Browser pose workflow PASS, including the real Tibo API and isolated database.');
  } catch (error) {
    try { fs.writeFileSync(path.join(outputDirectory, 'browser-failure-snapshot.txt'), await cli(['snapshot'])); } catch {}
    throw error;
  } finally {
    try { await cli(['close']); } finally {
      server.closeAllConnections();
      await new Promise(resolve => server.close(resolve));
    }
  }
}
