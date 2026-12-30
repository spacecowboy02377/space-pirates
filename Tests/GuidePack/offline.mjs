// Called by check.py after the static gate. No server, game, user profile or external assets.
import { readFileSync, existsSync } from 'node:fs';
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';

const jobs = JSON.parse(readFileSync(0, 'utf8'));
const { chromium } = createRequire(new URL('../../Playtest/package.json', import.meta.url))('playwright-core');
const executablePath = [process.env.GAME_BROWSER, 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(f => f && existsSync(f));
if (!executablePath) throw Error('Set GAME_BROWSER to installed Chrome or Edge');
const browser = await chromium.launch({ executablePath, headless: true, args: [
  '--disable-gpu', '--disable-gpu-compositing', '--disable-gpu-rasterization', '--disable-webgl',
  '--disable-3d-apis', '--disable-accelerated-2d-canvas', '--disable-software-rasterizer', '--mute-audio',
  '--disable-background-networking', '--disable-component-update', '--disable-sync', '--no-pings',
  '--no-first-run', '--host-resolver-rules=MAP * ~NOTFOUND'
] });
const report = { version: browser.version(), offline: true, cards: {}, outsideRequests: [], errors: [] };

async function probe(job) {
  const url = pathToFileURL(job.path).href;
  const fail = message => report.errors.push(`${job.name}: ${String(message).slice(0, 220)}`);
  const context = await browser.newContext({ offline: true, serviceWorkers: 'block', permissions: [],
    reducedMotion: 'reduce', viewport: {width: 1366, height: 768}, acceptDownloads: false });
  try {
    const page = await context.newPage();
    page.setDefaultTimeout(4000);
    const allowed = req => req.isNavigationRequest() && req.frame() === page.mainFrame() && req.url().split('#')[0] === url;
    const outside = address => { report.outsideRequests.push(address.slice(0, 110)); fail('outside request: ' + address); };
    await context.route('**/*', route => allowed(route.request()) ? route.continue() : route.abort());
    await context.routeWebSocket('**/*', ws => { outside(ws.url()); return ws.close(); });
    let documents = 0;
    context.on('request', req => allowed(req) ? documents++ : outside(req.url()));
    page.on('pageerror', err => fail(err.message));
    page.on('console', msg => { if (msg.type() === 'error') fail(msg.text()); });
    page.on('dialog', dialog => { fail('unexpected dialog'); return dialog.dismiss(); });
    await page.goto(url);
    const stats = await page.evaluate(async () => {
      if (navigator.onLine) throw Error('offline mode inactive');
      const images = [...document.images], fonts = [...document.fonts];
      await Promise.all([...images.map(img => img.decode()), ...fonts.map(font => font.load())]);
      if (images.some(img => !img.naturalWidth || !img.currentSrc.startsWith('data:'))) throw Error('bad image');
      const heading = document.querySelector('h1');
      const box = heading.getBoundingClientRect();
      if (!heading.checkVisibility() || box.top < 0 || box.bottom > innerHeight) throw Error('title off screen');
      const links = [...document.querySelectorAll('a[href], area[href]')].map(a => new URL(a.getAttribute('href'), document.baseURI).href);
      return { heading: heading.textContent.trim(), images: images.length, fonts: fonts.length, links };
    });
    if (stats.heading !== job.heading || stats.images !== job.expected.images || stats.fonts !== job.expected.fonts)
      fail('rendered heading or decoded asset count differs from source');
    const expected = job.routes.map(dest => new URL('../' + dest, url).href);
    if (stats.links.length !== expected.length || stats.links.some((link, i) => decodeURI(link) !== decodeURI(expected[i])))
      fail('browser resolves links differently from source');
    if (job.name === 'Docs/First-voyage.html' && !await page.locator('article#choose.current').isVisible())
      fail('new player did not start at #choose');
    const landings = [];
    for (const id of job.fragments) {
      await page.goto(url + '#' + encodeURIComponent(id));
      const visible = await page.evaluate(async key => {
        await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
        const node = document.getElementById(key);
        if (!node?.checkVisibility({ opacityProperty: true, visibilityProperty: true })) return false;
        const b = node.getBoundingClientRect();
        return b.height > 0 && b.width > 0 && b.left < innerWidth && b.right > 0 && b.top < innerHeight && b.bottom > 0;
      }, id);
      if (!visible) fail('hidden or offscreen landing #' + id);
      else landings.push(id);
    }
    if (documents !== 1) fail(`expected one file request, got ${documents}`);
    report.cards[job.name] = { heading: stats.heading, images: stats.images, fonts: stats.fonts, documents, landings };
  } catch (err) {
    fail(err.message);
  } finally {
    await context.close();
  }
}

try {
  for (const job of jobs) await probe(job);
} finally {
  await browser.close();
}
console.log(JSON.stringify(report));
