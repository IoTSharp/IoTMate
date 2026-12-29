async (page) => {
  page.setDefaultTimeout(10000);
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  const origin = await page.evaluate(() => location.origin);
  const expected = await (await page.request.get(origin + '/build-info.json')).json();
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.goto(origin + '/workbench');
  await page.getByRole('textbox', { name: '消息输入框' }).fill('保留帮助页面打开前的草稿');
  await page.keyboard.press('Control+,');
  const nav = page.getByRole('navigation', { name: '设置分类' });
  if (await nav.getByRole('button', { name: '帮助', exact: true }).count() !== 1 || await nav.getByRole('button', { name: '关于', exact: true }).count() !== 1 || await page.getByText('帮助与关于', { exact: true }).count()) throw new Error('Help and About must be separate');
  await page.getByRole('searchbox', { name: '搜索设置' }).fill('帮助');
  if (await nav.getByRole('button', { name: '关于', exact: true }).count()) throw new Error('Settings search did not filter About');
  await nav.getByRole('button', { name: '帮助', exact: true }).click();
  await page.getByRole('heading', { name: '帮助', exact: true }).waitFor();
  await page.getByRole('button', { name: '清除设置搜索' }).click();
  const manual = page.getByRole('article', { name: 'IoTMate 使用手册' });
  if (await manual.locator('section').count() !== 8) throw new Error('Manual topics incomplete');
  await page.setViewportSize({ width: 1440, height: 1000 });
  await page.screenshot({ path: 'help-desktop.png' });
  await page.getByRole('navigation', { name: '使用手册目录' }).getByRole('button', { name: '图片与姿势' }).click();
  if (await page.evaluate(() => document.activeElement?.id) !== 'manual-images') throw new Error('Manual table of contents did not focus target');
  if (await page.locator('.settings-content-scroll').evaluate(node => node.scrollTop) <= 0) throw new Error('Manual navigation did not scroll');
  await page.getByRole('button', { name: '管理 API Key', exact: true }).click();
  await page.getByRole('heading', { name: 'API Key', exact: true, level: 1 }).waitFor();
  await nav.getByRole('button', { name: '关于', exact: true }).click();
  await page.getByRole('heading', { name: '关于', exact: true }).waitFor();
  if (await page.locator('.settings-content-scroll').evaluate(node => node.scrollTop) !== 0) throw new Error('Switching settings kept old scroll');
  if (await page.getByTestId('app-version').innerText() !== expected.version || await page.getByTestId('app-release').innerText() !== expected.release) throw new Error('About metadata differs from build');
  if (expected.commit && (await page.getByTestId('app-commit').innerText()).trim() !== expected.commit.slice(0, 12)) throw new Error('About commit mismatch');
  if (await page.locator('time').getAttribute('datetime') !== expected.builtAt) throw new Error('Build time mismatch');
  await page.getByRole('button', { name: '复制版本信息' }).click();
  await page.getByText('版本信息已复制。', { exact: true }).waitFor();
  const clipboard = await page.evaluate(() => navigator.clipboard.readText());
  if (!clipboard.includes(expected.version) || !clipboard.includes(expected.release) || (expected.commit && !clipboard.includes(expected.commit))) throw new Error('Copied metadata incomplete');
  await page.screenshot({ path: 'about-desktop.png' });
  await page.setViewportSize({ width: 390, height: 844 });
  for (const section of ['帮助', '关于']) {
    await nav.getByRole('button', { name: section, exact: true }).click();
    await page.getByRole('heading', { name: section, exact: true, level: 1 }).waitFor();
    if (await page.evaluate(() => document.documentElement.scrollWidth > innerWidth)) throw new Error(section + ' overflows mobile viewport');
    await page.screenshot({ path: section === '帮助' ? 'help-mobile.png' : 'about-mobile.png' });
  }
  await page.getByRole('button', { name: '返回工作台', exact: true }).click();
  if (await page.getByRole('textbox', { name: '消息输入框' }).inputValue() !== '保留帮助页面打开前的草稿') throw new Error('Settings lost draft');
  await page.setViewportSize({ width: 1440, height: 1000 });
  await page.locator('.workbench-account-trigger').click();
  await page.getByRole('menuitem', { name: '帮助', exact: true }).click();
  await page.getByRole('heading', { name: '帮助', exact: true }).waitFor();
  await page.getByRole('button', { name: '返回工作台', exact: true }).click();
  await page.locator('.workbench-account-trigger').click();
  await page.getByRole('menuitem', { name: '关于', exact: true }).click();
  await page.getByRole('heading', { name: '关于', exact: true }).waitFor();
  await page.getByRole('button', { name: '返回工作台', exact: true }).click();
  await page.keyboard.press('Control+,');
  const imageModel = page.getByRole('combobox', { name: '默认图片模型' });
  await imageModel.selectOption('gpt-image-2');
  await imageModel.selectOption('gpt-image-2.5-flare');
  await page.getByRole('button', { name: '返回工作台', exact: true }).click();
  await page.reload();
  const rejection = 'Model "gpt-image-2.5-flare" is not available for this group';
  await page.route('**/generate', route => route.fulfill({ status: 400, json: { message: rejection } }));
  await page.getByRole('textbox', { name: '消息输入框' }).fill('生成一张海边日出的插画');
  const [request] = await Promise.all([
    page.waitForRequest(request => request.method() === 'POST' && request.url().endsWith('/generate')),
    page.getByRole('button', { name: '发送', exact: true }).click(),
  ]);
  const payload = request.postDataJSON();
  if (payload.mode !== 'chat' || payload.model !== 'gpt-6.1-sol' || payload.imageModel !== 'gpt-image-2.5-flare') throw new Error('Chat request lost the configured image model');
  await page.getByText(rejection, { exact: true }).first().waitFor();
  if (await page.getByText(rejection, { exact: true }).count() !== 1) throw new Error('Generation error was displayed more than once');
  if (errors.length) throw new Error(errors.join('; '));
  return { status: 'PASS', separateMenus: true, manualTopics: 8, tableOfContents: true, apiKeyNavigation: true, settingsSearch: true, aboutMatchesBuildInfo: true, copyVersion: true, mobileLayout: true, draftPreserved: true, accountMenuLinks: true, configuredChatImageModel: true, generationErrorShownOnce: true, build: expected };
}
