async (page) => {
  page.setDefaultTimeout(15000);
  const origin = await page.evaluate(() => location.origin);
  const login = await page.request.post(`${origin}/api/sonnet/auth/login`, { headers: { 'X-IoTMate-Request': '1' }, data: { email: 'owner@example.test', password: 'local-test-password' } });
  if (!login.ok()) throw new Error('Fixture login failed');
  await page.goto(`${origin}/workbench`);
  await page.setViewportSize({ width: 1440, height: 1000 });
  await page.getByRole('textbox', { name: '消息输入框' }).fill('保留这条草稿');
  await page.locator('.workbench-nav').getByRole('button', { name: '姿势', exact: true }).click();
  await page.getByRole('textbox', { name: '搜索中文姿势库' }).fill('S形站姿');
  await page.locator('.library-content[aria-busy="false"] .library-item').first().waitFor();
  if (await page.locator('.library-item').count() !== 1) throw new Error('Five angles must be grouped into one pose');
  const card = page.locator('.library-item');
  const angle = card.getByRole('combobox');
  if (await angle.locator('option').count() !== 5) throw new Error('Missing angles');
  await angle.selectOption({ label: '侧面' });
  const preview = card.locator('img');
  if (!((await preview.getAttribute('src')) || '').endsWith('/thumbs/full_sexy_P001_side.jpg')) throw new Error('Wrong preview angle');
  if (await preview.getAttribute('referrerpolicy') !== 'no-referrer') throw new Error('Preview leaks referrer');
  const source = card.getByRole('link', { name: '在来源站查看参考图' });
  if (!((await source.getAttribute('href')) || '').endsWith('/img/full_sexy_P001_side.png')) throw new Error('Wrong original source');
  // Exercise the public origin image. Preserve failures as a distinct source availability gate.
  let previewLoaded = false;
  try { await page.waitForFunction(() => document.querySelector('.library-item img')?.naturalWidth > 0, undefined, { timeout: 20000 }); previewLoaded = true; } catch {}
  await page.screenshot({ path: 'pose-import-desktop.png', fullPage: false });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForFunction(() => document.querySelector('.workbench-sidebar')?.getBoundingClientRect().right <= 1);
  if (await page.evaluate(() => document.documentElement.scrollWidth > innerWidth)) throw new Error('Mobile horizontal overflow');
  await page.screenshot({ path: 'pose-import-mobile.png', fullPage: false });
  await card.getByRole('button', { name: '使用姿势＋参考图', exact: true }).click();
  if (await page.getByRole('textbox', { name: '消息输入框' }).inputValue() !== '保留这条草稿') throw new Error('Draft overwritten');
  const sent = page.waitForRequest(request => request.url().endsWith('/generate') && request.method() === 'POST');
  const returned = page.waitForResponse(response => response.url().endsWith('/generate') && response.request().method() === 'POST');
  await page.getByRole('button', { name: '发送', exact: true }).click();
  const payload = (await sent).postDataJSON();
  if (payload.poseId !== 'pose-db-01-full_sexy_P001_side' || !payload.includePoseReference) throw new Error('Wrong generation reference');
  if (!(await returned).ok()) throw new Error('Imported reference generation fixture failed');
  return { status: 'PASS', groupedAngles: true, chineseSearch: true, originalSourceLink: true, draftPreserved: true, selectedAngleSent: true, mobileLayout: true, sourcePreview: previewLoaded ? 'PASS' : 'UNAVAILABLE' };
}
