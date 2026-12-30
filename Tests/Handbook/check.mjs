// node Tests/Handbook/check.mjs [path/to/extracted/Docs] — local documents only.
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const root = fileURLToPath(new URL('../../', import.meta.url));
const docs = resolve(process.argv[2] || join(root, 'Docs'));
const output = join(root, 'Evidence', 'Handbook');
const files = readdirSync(docs);
assert(files.includes('Handbook.html'), 'Missing offline captain’s handbook');
const entry = join(docs, 'Handbook.html');
const url = pathToFileURL(entry).href;
const data = readFileSync(entry);
const guides = {
  'First-voyage.html': 'First voyage', 'Shipyard.html': 'Shipyard',
  'Private-match.html': 'Private match', 'Stations.html': 'Battle stations',
  'Damage-control.html': 'Damage control', 'Private-match.html#recovery': 'Read the message first',
  'Fire-control.html': 'Wind & shot', 'Field-guide.md': 'Solar Cutthroats • field guide'
};
const allowed = new Set([url]);
for (const dest of Object.keys(guides)) {
  const name = dest.split('#')[0];
  assert(files.includes(name), `Missing or wrong case: ${name}`);
  allowed.add(new URL(name, url).href);
}
assert(data.length < 100 * 1024, 'Keep this front page under 100 KiB');
assert.doesNotMatch(data.toString(), /<script\b|\bon\w+\s*=|https?:\/\/|@import\b/i);
const { chromium } = createRequire(new URL('../../Playtest/package.json', import.meta.url))('playwright-core');
const browser = await chromium.launch({
  executablePath: process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  headless: true, args: ['--disable-gpu', '--disable-webgl', '--disable-background-networking',
    '--disable-component-update', '--disable-sync', '--no-first-run', '--host-resolver-rules=MAP * ~NOTFOUND']
});
const report = { chrome: browser.version(), bytes: data.length,
  sha256: createHash('sha256').update(data).digest('hex'), protocol: 'file:',
  javaScriptEnabled: false, offline: true, sizes: {}, landings: {}, errors: [] };
try {
  const context = await browser.newContext({ offline: true, javaScriptEnabled: false, acceptDownloads: false, hasTouch: true,
    serviceWorkers: 'block', viewport: { width: 1280, height: 720 } });
  const page = await context.newPage();
  page.setDefaultTimeout(5000);
  const localDocument = req => req.isNavigationRequest() && req.frame() === page.mainFrame()
    && allowed.has(req.url().split('#')[0]);
  await context.route('**/*', route => localDocument(route.request()) ? route.continue() : route.abort());
  context.on('request', req => {
    if (!localDocument(req)) report.errors.push(`Unexpected request: ${req.url().slice(0, 120)}`);
  });
  page.on('console', msg => { if (msg.type() === 'error') report.errors.push(msg.text()); });
  page.on('pageerror', error => report.errors.push(error.message));
  page.on('download', file => report.errors.push(`Download: ${file.suggestedFilename()}`));
  await page.goto(url);
  const links = await page.locator('a').evaluateAll(nodes => nodes.map(a => a.getAttribute('href')));
  assert.deepEqual([...links].sort(), Object.keys(guides).sort());
  assert.equal(await page.locator('a[download], a[target], base, script, input, button, iframe').count(), 0);
  assert.equal(await page.evaluate(() => navigator.onLine), false);
  assert.equal(await page.locator('h1').innerText(), 'Captain’s handbook');
  assert.match(await page.locator('main').innerText(), /first hour/i);
  mkdirSync(output, { recursive: true });

  const captures = [[800, 520], [1280, 720], [1920, 1080], [390, 844]];
  const extra = [[320, 640], [430, 932], [680, 820], [768, 1024], [1024, 600], [1366, 768]];
  for (const viewport of [...captures, ...extra]) {
    const [width, height] = viewport, key = `${width}x${height}`;
    await page.setViewportSize({ width, height });
    const stats = await page.evaluate(async () => {
      const { scrollWidth, scrollHeight } = document.documentElement;
      const boxes = [...document.links].map(a => a.getBoundingClientRect());
      const overlap = boxes.some((b, i) => boxes.slice(i + 1).some(o =>
        b.left < o.right && b.right > o.left && b.top < o.bottom && b.bottom > o.top));
      const clipped = [...document.querySelectorAll('header, main, section, a, h1, h2, strong, li, span')]
        .filter(e => e.clientWidth && (e.scrollWidth > e.clientWidth + 1 || e.scrollHeight > e.clientHeight + 1))
        .map(e => e.tagName + '.' + e.className);
      const images = [...document.images];
      await Promise.all(images.map(img => img.decode()));
      return { scrollWidth, scrollHeight, overlap, clipped,
        minHit: Math.min(...boxes.map(b => Math.min(b.width, b.height))),
        lastLinkBottom: Math.ceil(Math.max(...boxes.map(b => b.bottom))),
        art: images.some(i => i.naturalWidth > 0 && i.width > 0 && i.currentSrc.startsWith('data:image/webp;base64,')) };
    });
    report.sizes[key] = stats;
    if (captures.includes(viewport)) {
      await page.screenshot({ path: join(output, key + '.png') });
      assert.equal(stats.scrollHeight, height, `${key} needs vertical scrolling: ${stats.scrollHeight}px`);
      assert(stats.lastLinkBottom <= height, `${key} link below fold`);
    }
    assert.equal(stats.scrollWidth, width, `${key} horizontal scrolling`);
    assert.deepEqual(stats.clipped, [], `${key} clipped: ${stats.clipped}`);
    assert(!stats.overlap && stats.minHit >= 44, `${key} overlapping or small links: ${stats.minHit}`);
    assert(stats.art, `${key} missing embedded ship`);
  }
  for (const dest of links) {
    await page.keyboard.press('Tab');
    assert.equal(await page.locator('a:focus-visible').getAttribute('href'), dest);
    assert(await page.locator('a:focus-visible').evaluate(a => parseFloat(getComputedStyle(a).outlineWidth) >= 2));
  }
  for (const [width, height] of captures) {
    await page.setViewportSize({ width, height });
    const proof = report.sizes[`${width}x${height}`];
    proof.linksOpened = 0;
    for (const dest of links) {
      const link = page.locator(`a[href="${dest}"]`);
      if (width === 390) await link.tap();
      else await link.click();
      await page.waitForURL(new URL(dest, url).href);
      const selector = dest.endsWith('.md') ? 'body' : dest.includes('#') ? ':target h3' : 'h1';
      const target = page.locator(selector).first();
      assert((await target.innerText()).includes(guides[dest]), `Wrong guide: ${dest}`);
      await target.waitFor({ state: 'visible' });
      if (dest.includes('#')) assert(await target.evaluate(el => {
        const b = el.getBoundingClientRect();
        return b.top >= 0 && b.bottom <= innerHeight && el.contains(document.elementFromPoint(b.left+4, b.top+b.height/2));
      }), `Hidden shortcut: ${dest} at ${width}`);
      report.landings[dest] = guides[dest];
      await page.goBack();
      assert.equal(page.url(), url);
      proof.linksOpened++;
    }
  }
  assert.deepEqual(report.errors, []);
  writeFileSync(join(output, 'verification.json'), JSON.stringify(report, null, 2) + '\n');
  console.log(`Handbook: ${links.length} offline links, ${data.length} bytes, ${Object.keys(report.sizes).length} sizes, no errors.`);
} finally {
  await browser.close();
}
