import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';
import { setTimeout as delay } from 'node:timers/promises';

const repo = path.resolve(fileURLToPath(new URL('../../', import.meta.url)));
const output = path.resolve(process.argv[2]);
const sample = path.join(output, 'test-sample');
const docker = 'C:/Program Files/Docker/Docker/resources/bin/docker.exe';
const name = 'tibo-pose-import-check-20261029';
const label = 'pose-import-20261029';
const tokenFile = path.join(output, 'test-token.txt');
const keyPath = path.join(output, 'test-keys');
const token = 'isolated-pose-import-test-only';
const started = Date.now();
let created = false;
function command(program, args, timeout = 20000, env) {
  const result = spawnSync(program, args, { cwd: repo, timeout, windowsHide: true, encoding: 'utf8', maxBuffer: 4 * 1024 * 1024, env: env || process.env });
  if (result.error || result.status !== 0) throw new Error(`${path.basename(program)}: ${result.error?.message || result.stdout + result.stderr}`);
  return result.stdout;
}
if (!output.startsWith(path.join(repo, 'output') + path.sep)) throw new Error('Test output must be within repository output');
if (fs.existsSync(keyPath) || fs.existsSync(tokenFile)) throw new Error('Prior test resources require inspection');
fs.mkdirSync(path.join(sample, 'references'), { recursive: true });
const catalogue = JSON.parse(fs.readFileSync(path.join(output, 'catalog.json'), 'utf8'));
const downloads = JSON.parse(fs.readFileSync(path.join(output, 'downloads.json'), 'utf8'));
const selected = catalogue.items.filter(item => item.groupId === 'full_sexy_P001');
if (selected.length !== 5) throw new Error('Expected complete five-angle fixture');
fs.copyFileSync(path.join(output, 'source.html'), path.join(sample, 'source.html'));
fs.copyFileSync(path.join(output, 'titles.zh-CN.json'), path.join(sample, 'titles.zh-CN.json'));
fs.writeFileSync(path.join(sample, 'catalog.json'), JSON.stringify({ ...catalogue, items: selected, poseCount: 1, variantCount: 5 }));
fs.writeFileSync(path.join(sample, 'downloads.json'), JSON.stringify({ complete: true, items: Object.fromEntries(selected.map(item => [item.sourceId, downloads.items[item.sourceId]])) }));
for (const row of selected) fs.copyFileSync(path.join(output, 'references', row.referenceFile), path.join(sample, 'references', row.referenceFile));
fs.writeFileSync(tokenFile, token, { flag: 'wx' });
const receipt = { ownerLabel: label, container: name, created: false, removed: false };
try {
  const id = command(docker, ['run', '--detach', '--rm', '--pull=never', '--name', name, '--label', `codex.task=${label}`, '--cpus', '1', '--memory', '768m',
    '-p', '127.0.0.1:25080:5080', '-p', '127.0.0.1:25081:5081', '-e', 'SONNETDB_SonnetDBServer__DataRoot=/data',
    '-e', 'SONNETDB_SonnetDBServer__Kv__MaxWalBytes=1048576',
    '-e', 'SONNETDB_SonnetDBServer__AllowAnonymousProbes=true', '-e', `SONNETDB_SonnetDBServer__Tokens__${token}=admin`, 'tibo-sonnetdb:backend-20261024-01'], 30000).trim();
  created = true; Object.assign(receipt, { created, id });
  let ready = false;
  for (let attempt = 0; attempt < 50 && Date.now() - started < 50000; attempt++) {
    try { if ((await fetch('http://127.0.0.1:25080/healthz', { signal: AbortSignal.timeout(1000) })).ok) { ready = true; break; } } catch {}
    await delay(400);
  }
  if (!ready) throw new Error('Task database startup timed out');
  const outputText = command(process.execPath, ['apps/tibo-api/tests/release-integration.mjs'], 220000,
    { ...process.env, TIBO_TEST_TOKEN_FILE: tokenFile, TIBO_TEST_KEY_PATH: keyPath, TIBO_TEST_PORT: '28090', TIBO_TEST_POSE_BUNDLE: sample,
      TIBO_POSE_IMPORT_BROWSER_OUTPUT: output, TIBO_PLAYWRIGHT_WRAPPER: 'C:/Users/mysti/.codex/skills/playwright/scripts/playwright_cli.ps1' });
  fs.writeFileSync(path.join(output, 'integration.log'), outputText);
  console.log(outputText);
} finally {
  if (created) {
    const owner = command(docker, ['inspect', '--format', '{{index .Config.Labels "codex.task"}}', name]).trim();
    if (owner !== label) throw new Error('Container ownership mismatch');
    command(docker, ['rm', '--force', '--volumes', name]); receipt.removed = true;
  }
  fs.writeFileSync(path.join(output, 'test-cleanup.json'), JSON.stringify(receipt, null, 2));
  fs.unlinkSync(tokenFile);
  if (fs.existsSync(keyPath)) {
    const keys = fs.readdirSync(keyPath);
    if (keys.length > 10 || keys.some(key => !/^key-[a-f0-9-]+\.xml$/.test(key))) throw new Error('Unexpected test key files');
    for (const key of keys) fs.unlinkSync(path.join(keyPath, key));
    fs.rmdirSync(keyPath);
  }
}
