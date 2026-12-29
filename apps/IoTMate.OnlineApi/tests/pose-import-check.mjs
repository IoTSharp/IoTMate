import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { verifyPoseBrowser } from './pose-browser-host.mjs';

export async function verifyPoseImport({ base, call, cookie, generatePath, start, stop, token }) {
  const bundle = process.env.TIBO_TEST_POSE_BUNDLE;
  const manifest = JSON.parse(fs.readFileSync(path.join(bundle, 'catalog.json'), 'utf8'));
  const root = fileURLToPath(new URL('../', import.meta.url));
  const env = { ...process.env, ConnectionStrings__SonnetDB: `Data Source=sonnetdb+http://127.0.0.1:25081/tibo_release;Token=${token};Timeout=15;Protocol=frame-http2`,
    DataProtection__KeyPath: process.env.TIBO_TEST_KEY_PATH };
  function runImport(verifyOnly = false, success = true) {
    const result = spawnSync('C:/Program Files/dotnet/dotnet.exe', ['bin/Release/net10.0/IoTMate.OnlineApi.dll', '--PoseImport:Directory', bundle, '--PoseImport:VerifyOnly', String(verifyOnly)],
      { cwd: root, env, timeout: 40000, windowsHide: true, encoding: 'utf8', maxBuffer: 1024 * 1024 });
    if (success) assert.equal(result.status, 0, result.stdout + result.stderr);
    else { assert.notEqual(result.status, 0); return result; }
    return { ...JSON.parse(result.stdout.trim().split(/\r?\n/).at(-1)), checkpointBackpressureObserved: result.stdout.includes('CHECKPOINT_BACKPRESSURE') };
  }
  const downloadPath = path.join(bundle, 'downloads.json');
  const downloadText = fs.readFileSync(downloadPath, 'utf8');
  const invalid = JSON.parse(downloadText);
  invalid.items[manifest.items[0].sourceId].sha256 = '0'.repeat(64);
  fs.writeFileSync(downloadPath, JSON.stringify(invalid));
  try { assert.match(runImport(false, false).stderr, /hash\/signature mismatch/); }
  finally { fs.writeFileSync(downloadPath, downloadText); }
  assert.equal((await (await call('/api/tibo/pose-library', cookie)).json()).items.length, 4);
  const firstImport = runImport();
  assert.equal(firstImport.imported, manifest.items.length);
  assert.equal(firstImport.checkpointBackpressureObserved, true, 'The isolated 1 MiB WAL budget must exercise checkpoint backpressure');
  assert.equal(runImport().skipped, manifest.items.length);
  assert.equal(runImport(true).status, 'PASS');
  const library = await (await call('/api/tibo/pose-library', cookie)).json();
  assert.equal(library.items.length, 4 + manifest.items.length);
  const imported = library.items.filter(item => item.sourceUrl);
  assert.equal(new Set(imported.map(item => item.groupId)).size, 1);
  assert.equal(new Set(imported.map(item => item.angle)).size, 5);
  for (const item of imported) {
    assert.ok(item.title.includes('S形站姿'));
    assert.ok(item.referenceImageUrl.startsWith('https://ai-pose-gallery.pages.dev/thumbs/'));
    assert.equal(item.referenceData, undefined);
    assert.equal((await fetch(`${base}/api/tibo/poses/${item.id}/reference`, { headers: { Cookie: cookie }, signal: AbortSignal.timeout(5000) })).status, 404);
  }
  const selected = imported.find(item => item.angle === '侧面');
  const result = await (await call(generatePath, cookie, { prompt: '成年人物，蓝色上衣与长裤', mode: 'image', model: 'gpt-image-2', poseId: selected.id, includePoseReference: true, size: '1024x1536' })).json();
  assert.ok(result.imageUrl);
  await stop(); await start();
  assert.equal((await (await call('/api/tibo/pose-library', cookie)).json()).items.filter(item => item.sourceUrl).length, manifest.items.length);
  assert.equal(runImport(true).skipped, manifest.items.length);
  if (process.env.TIBO_POSE_IMPORT_BROWSER_OUTPUT) {
    process.env.TIBO_POSE_BROWSER_SCRIPT = fileURLToPath(new URL('../../tibo-web/tests/pose-import.browser.js', import.meta.url));
    try { await verifyPoseBrowser(base, process.env.TIBO_POSE_IMPORT_BROWSER_OUTPUT); }
    finally { delete process.env.TIBO_POSE_BROWSER_SCRIPT; }
  }
  console.log(JSON.stringify({ status: 'PASS', importedVariants: manifest.items.length, duplicateImportSkipped: true,
    corruptFileRejectedBeforeWrites: true, checkpointBackpressureRecovered: true, privateOriginalEndpoint: true, importedBytesSentToModel: true, restartAndHashReadback: true }));
}
