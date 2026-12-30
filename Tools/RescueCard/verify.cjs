'use strict';
// Local chrome, an ephemeral profile, and a file URL only. No game process is needed.
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { execFileSync } = require('node:child_process');
const { createHash } = require('node:crypto');
const assert = require('node:assert/strict');
const root = path.resolve(__dirname, '../..');
const { chromium } = require(path.join(root, 'Playtest/node_modules/playwright-core'));
const source = path.join(root, 'Docs/Damage-control.html');
const url = pathToFileURL(source).href;
const evidence = path.join(root, 'Evidence/RescueCard');
const executablePath = [process.env.GAME_BROWSER, 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(x => x && fs.existsSync(x));
const flags = ['--disable-gpu', '--disable-gpu-compositing', '--disable-webgl', '--disable-3d-apis',
  '--disable-accelerated-2d-canvas', '--disable-software-rasterizer', '--disable-background-networking',
  '--disable-sync', '--disable-component-update', '--no-pings', '--host-resolver-rules=MAP * ~NOTFOUND'];

async function run() {
  assert(executablePath, 'Install-free check requires local Chrome or Edge');
  const raw = fs.readFileSync(source);
  assert(!/https?:|file:|@import|url\s*\(|@font-face|<script\b|[A-Z]:[\\/](?:Users|space pirates)/i.test(raw.toString()));
  fs.mkdirSync(evidence, { recursive: true });
  const out = fs.mkdtempSync(path.join(evidence, 'proof-'));
  console.log(path.relative(root, out));
  const save = name => path.join(out, name);
  const browser = await chromium.launch({ executablePath, args: flags, headless: true });
  const errors = [], requests = [];
  const summary = { file: 'Docs/Damage-control.html', sha256: createHash('sha256').update(raw).digest('hex'),
    bytes: raw.length, browser: browser.version(), flags, offline: true, screens: [], print: [], errors, requests };
  try {
    const ctx = await browser.newContext({ offline: true, serviceWorkers: 'block', deviceScaleFactor: 1 });
    await ctx.route('**/*', route => {
      const dest = route.request().url();
      if (dest === url) return route.continue();
      requests.push(dest.split(':')[0]);
      return route.abort();
    });
    const p = await ctx.newPage();
    p.on('request', req => { if (!req.url().startsWith(url) && !req.url().startsWith('data:')) requests.push(req.url().split(':')[0]); });
    p.on('pageerror', e => errors.push(e.message.slice(0, 120)));
    p.on('console', m => { if (['warning','error'].includes(m.type())) errors.push(m.text().slice(0, 120)); });
    await p.goto(url, { waitUntil: 'load' });
    const checks = await p.evaluate(async () => {
      const images = Array.from(document.images);
      await Promise.all(images.map(img => img.decode()));
      const good = images.filter(i => i.naturalWidth && i.naturalHeight && i.complete && i.alt && /^data:image\/(jpeg|png);base64,/.test(i.src));
      return { images: images.length, decoded: good.length, frames: document.querySelectorAll('.pair').length,
        links: Array.from(document.links, a => a.getAttribute('href')).every(h => h.startsWith('#') && document.querySelector(h) !== null),
        embedded: !document.querySelector('link,iframe,object,video,audio,script,embed,form') && document.fonts.size === 0,
        offline: !navigator.onLine, title: document.title, webgl: !!document.createElement('canvas').getContext('webgl') };
    });
    assert.equal(checks.images, 29); assert.equal(checks.decoded, checks.images);
    assert.equal(checks.frames, 5); assert(checks.links && checks.embedded && checks.offline && !checks.webgl);
    summary.inspection = checks;
    async function layout(width, height, media) {
      await p.setViewportSize({ width, height });
      await p.emulateMedia({ media });
      const stats = await p.evaluate(() => {
        const visible = Array.from(document.querySelectorAll('body *')).filter(e => e.offsetWidth && e.offsetHeight);
        const text = visible.filter(e => [...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim()));
        const overflow = visible.filter(e => e.scrollWidth > e.clientWidth + 2 && getComputedStyle(e).display !== 'inline');
        const boxes = Array.from(document.querySelectorAll('article'), el => Math.ceil(el.getBoundingClientRect().height));
        const tiny = Array.from(document.links).filter(a => a.offsetWidth && a.getBoundingClientRect().height < 43.9);
        return { width: window.innerWidth, height: document.body.scrollHeight, faces: boxes,
          fontFloor: Math.min(...text.map(e => parseFloat(getComputedStyle(e).fontSize))),
          beyond: document.documentElement.scrollWidth - window.innerWidth,
          overflow: overflow.map(e => `${e.tagName}.${e.className}`), tiny: tiny.length,
          hidden: Array.from(document.images).filter(i => !i.offsetWidth || !i.offsetHeight).length };
      });
      assert(stats.beyond === 0 && stats.overflow.length === 0 && !stats.hidden && !stats.tiny, JSON.stringify(stats));
      return stats;
    }
    for (const width of [320, 360, 390, 480, 568, 640, 720, 768, 800, 900, 980, 1024, 1280, 1440, 1920]) {
      const stats = await layout(width, width < 600 ? 844 : 960, 'screen');
      summary.screens.push(stats);
      if ([320, 390, 768, 1440].includes(width)) {
        await p.screenshot({ path: save(`screen-${width}.jpg`), type: 'jpeg', quality: 93, fullPage: true });
      }
      if (width === 390 || width === 1440) {
        for (const link of await p.locator('a').all()) {
          const hash = await link.getAttribute('href');
          await link.click();
          assert.equal(new URL(p.url()).hash, hash);
          assert(await p.locator(hash).evaluate(el => { const r = el.getBoundingClientRect(); return r.top < innerHeight && r.bottom > 0; }));
        }
        await p.evaluate(() => window.scrollTo(0, 0));
      }
    }
    for (const [format, width, height] of [['A4', 710, 1039], ['Letter', 732, 972]]) {
      const stats = await layout(width, height, 'print');
      const pdf = save(`${format}.pdf`);
      const data = await p.pdf({ path: pdf, format, printBackground: false, displayHeaderFooter: false, tagged: true });
      const pages = (data.toString('latin1').match(/\/Type\s*\/Page\b/g) || []).length;
      const text = execFileSync('pdftotext', ['-layout', '-enc', 'UTF-8', pdf, '-'], { encoding: 'utf8' });
      const sides = text.split('\f').map(x => x.replace(/\s+/g, ' ').trim()).filter(Boolean);
      const contents = sides.map(x => [x.slice(0, 65), x.slice(-80)]);
      console.log(format, pages, 'pages;', stats.faces, 'px;', stats.fontFloor, 'px min;', contents.map(x => x[1].slice(-25)));
      for (let side = 0; side < 2; ++side) await p.locator('article').nth(side).screenshot({
        path: save(`${format}-${side + 1}.jpg`), type: 'jpeg', quality: 95 });
      summary.print.push({format, pages, contents, ...stats});
      assert.equal(pages, 2); assert.equal(sides.length, 2); assert(stats.fontFloor >= 16);
      assert(stats.faces.every(h => h <= height));
      assert(sides[0].includes('empty suit.') && sides[1].includes('same tank.'));
      assert(!sides[0].includes('Worked repair') && sides[1].includes('100%'));
      assert(/damage control/i.test(sides[0]) && /night.side triage/i.test(sides[0]));
      assert(/Secondhand Ghost/i.test(sides[1]) && /pressure/i.test(sides[1]));
      assert(!/file:\/|[A-Z]:[\\/]|@\w+\./i.test(text));
    }
    assert.deepEqual(errors, []); assert.deepEqual(requests, []);
    fs.writeFileSync(save('checks.json'), JSON.stringify(summary, null, 2) + '\n');
    console.log(`OK: ${summary.screens.length} widths, ${checks.decoded} decoded images, ${checks.frames} matched frames, ${errors.length} console issues, ${requests.length} external requests`);
  } finally { await browser.close(); }
}
run().catch(e => { console.error(e.message.slice(0, 480)); process.exitCode = 1; });
