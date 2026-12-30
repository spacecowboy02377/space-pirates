// From the workspace root: node Tests/PrivateCard/check.mjs [--integrated]
// Exercise the guide by itself first, then follow links in a clean release-shaped folder.
import assert from 'node:assert/strict';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const root = fileURLToPath(new URL('../../', import.meta.url));
const guide = 'Docs/Private-match.html';
assert.ok(existsSync(join(root, guide)), 'Missing private crew action guide');
const { chromium } = createRequire(join(root, 'Playtest/package.json'))('playwright-core');
const executablePath = [process.env.GAME_BROWSER, 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(x => x && existsSync(x));
assert.ok(executablePath, 'Point GAME_BROWSER at an installed Chromium browser');
const evidence = join(root, process.argv.includes('--integrated') ? 'Evidence/MatchGuide/integrated' : 'Evidence/PrivateCard');
mkdirSync(evidence, { recursive: true });
const run = mkdtempSync(join(evidence, 'proof-'));
const clean = join(run, 'Clean Flight');
function copy(name) {
  const dest = join(clean, name);
  mkdirSync(dirname(dest), { recursive: true });
  copyFileSync(join(root, name), dest);
  return pathToFileURL(dest).href;
}
const url = copy(guide);
assert.deepEqual(readdirSync(join(clean, 'Docs')), ['Private-match.html']);
const browser = await chromium.launch({ executablePath, headless: true, args: [
  '--disable-gpu', '--disable-gpu-compositing', '--disable-accelerated-2d-canvas', '--disable-webgl',
  '--disable-3d-apis', '--disable-software-rasterizer', '--mute-audio', '--disable-component-update',
  '--disable-background-networking', '--disable-sync', '--no-pings', '--host-resolver-rules=MAP * ~NOTFOUND'
] });
try {
  const context = await browser.newContext({ offline: true, serviceWorkers: 'block', permissions: [] });
  const page = await context.newPage();
  const allowed = new Set([url]);
  const errors = [], requests = [];
  await context.route('**/*', route => {
    const target = route.request().url().split('#')[0];
    if (allowed.has(target)) return route.continue();
    errors.push('Blocked ' + target.split(':')[0]);
    return route.abort();
  });
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => { if (['error','warning'].includes(m.type())) errors.push(m.text()); });
  page.on('request', req => requests.push(req.url().split('#')[0]));
  await page.goto(url);
  assert.equal(await page.evaluate(() => navigator.onLine), false);
  assert.equal(await page.locator('script, form, [contenteditable], input, textarea, iframe, link, [ping], [src], [srcset], object, embed, audio, video').count(), 0);
  const jumps = page.getByRole('navigation', { name: 'Action guide' }).getByRole('link');
  assert.deepEqual(await jumps.allTextContents(), ['Host','Joiner','Voice','Gunner','New captain','Recovery']);
  assert.deepEqual(requests, [url]);
  // A crew member can arrive at a role by deep link, bypassing the title and introduction.
  for (const [id,checks] of Object.entries({
    host: [/trusted LAN or private VPN only/i,/same Flight-04 build/,/PLAY\.cmd/,/direct TCP/i,/no matchmaking/i,
      /3–12 hands/,/including you/i,/8–48/,/28777/,/only with invitees/i,/not encrypted/,/HOST\.cmd.*Join crew.*rival ship.*HUD #/i],
    joiner: [/127\.0\.0\.1/,/Host address/,/Join the host’s crew.*host’s current ship/,
      /Join by ship number.*HUD #.*1–2147483647.*digits only/,/Captain a rival ship.*opponent/,
      /HULL 02 \/ #38.*enter 38.*02/,/Join voyage/,/held hand.*first/i,/12 berths/,/Relief/,
      /32 players.*host.*31 guests/,/12 hulls.*AI.*rescue/,/12 berths.*32 players/],
    voice: [/Hold V/,/54 m/,/rivals/i,/market/i,/permission/i],
    gunner: [/No arc/,/Hand off the gun/,/Space/,/hired guns/i],
    captain: [/Captain \/ Helm/,/living, loyal/,/successor/,/Flag: #38.*P5.*Promote.*Give prize/,
      /Release helm/,/brake/i],
    recovery: [/Cannot listen/,/No open berth/,/Too many connections/,/Hand still connected/,/Hand already resumed/,
      /same tab/,/same IP, port and code/,/90 seconds of host time/,/ticket.*not your callsign/i,
      /Esc.*On entry.*90 s hold/,/New hand/,/no transfer/i,/restarts the hold/i,/Reload flight deck/,/Relaunch/]
  })) {
    const text = (await page.locator('#'+id).innerText()).replace(/\s+/g,' ');
    for (const check of checks) assert.match(text,check,id+' missing '+check);
  }
  const digest = createHash('sha256').update(readFileSync(join(clean,guide))).digest('hex');
  const report = { guide, sha256:digest, browser: browser.version(), offline: true, screens: [], print: [], links: [], errors };
  console.log(run);
  const inspect = () => page.evaluate(() => {
    const visible = [...document.querySelectorAll('body,body *')].filter(e => e.offsetWidth && e.offsetHeight);
    const width = document.documentElement.clientWidth;
    const bounds = e => e.getBoundingClientRect();
    const overflow = visible.filter(e => (getComputedStyle(e).display !== 'inline' && e.scrollWidth > e.clientWidth + 1)
      || bounds(e).left < -1 || bounds(e).right > width + 1);
    const text = visible.filter(e => [...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim()));
    return { width, height: innerHeight, minType: Math.min(...text.map(e => parseFloat(getComputedStyle(e).fontSize))),
      sheetPx: [...document.querySelectorAll('article')].map(e => Math.ceil(bounds(e).height)),
      overflow: overflow.map(e => e.tagName + '.' + e.className),
      smallLinks: visible.filter(e => e.matches('a') && (bounds(e).height < 44 || bounds(e).width < 44)).map(e => e.textContent) };
  });
  for (const [width,height] of [[320,568],[360,800],[390,844],[412,915],[568,320],[640,960],[657,900],[768,1024],
    [1008,768],[1009,768],[1024,768],[1280,720],[1440,900],[1920,1080]]) {
    await page.setViewportSize({width,height});
    const stats = await inspect();
    report.screens.push(stats);
    const folio = await page.locator('article .meta').first().evaluate(e => e.getBoundingClientRect().height / parseFloat(getComputedStyle(e).lineHeight));
    assert(folio<1.1, `Wrapped running title at ${width}`);
    assert.deepEqual(stats.overflow, [], JSON.stringify(stats));
    assert.deepEqual(stats.smallLinks, [], JSON.stringify(stats));
    assert(stats.minType >= 12.8, JSON.stringify(stats));
    if ([320,390,768,1440].includes(width)) await page.screenshot({path: join(run, `Screen-${width}.png`), fullPage:true});
    if (![320,390,568,768,1440].includes(width)) continue;
    for (const link of await page.locator('a[href^="#"]').all()) {
      const target = await link.getAttribute('href');
      await link.click();
      assert.equal(new URL(page.url()).hash, target);
      const visible = await page.locator(target === '#top' ? 'h1' : target+' h3').evaluate(e => {
        const b = e.getBoundingClientRect();
        const top = document.elementFromPoint(b.left+b.width/2, b.top+b.height/2);
        return b.top >= 0 && b.bottom <= innerHeight && e.contains(top);
      });
      assert(visible, `${width}: ${target} obscured or out of view`);
    }
  }
  await page.goto(url);
  await page.setViewportSize({width:390,height:844});
  await page.keyboard.press('Tab');
  assert(await jumps.first().evaluate(a => a.matches(':focus-visible') && getComputedStyle(a).outlineStyle !== 'none'));
  await page.keyboard.press('Enter');
  assert.equal(new URL(page.url()).hash, '#host');
  await page.emulateMedia({media:'print'});
  for (const [format,width,height] of [['A4',718,1046],['Letter',740,980]]) {
    await page.setViewportSize({width,height});
    const stats = await inspect();
    const path = join(run, `${format}.pdf`);
    const pdf = await page.pdf({format,path,landscape:false,printBackground:false,displayHeaderFooter:false,tagged:true});
    const pages = pdf.toString('latin1').match(/\/Type\s*\/Page\b/g)?.length;
    const text = execFileSync('pdftotext', ['-raw','-enc','UTF-8',path,'-'], {encoding:'utf8'});
    const sides = text.split('\f').map(t=>t.replace(/\s+/g,' ').trim()).filter(Boolean);
    const edges = sides.map(t => [t.slice(0,58),t.slice(-43)]);
    console.log(format, pages, JSON.stringify(stats), edges);
    report.print.push({format,pages,edges,...stats});
    for(const [i,face] of (await page.locator('article').all()).entries()) {
      await face.screenshot({path:join(run, `${format}-preview-${i+1}.png`)});
    }
    assert.equal(pages,2);
    assert.equal(sides.length,2);
    assert(stats.sheetPx.every(h=>h<=height-32), 'Leave room for at least one extra line in each print format');
    assert(stats.minType>=16 && stats.overflow.length===0,'Print text clipped or below 12pt');
    const boxes = [...pdf.toString('latin1').matchAll(/\/MediaBox\s*\[0 0 ([\d.]+) ([\d.]+)\]/g)];
    assert(boxes.length>0 && boxes.every(b=>Number(b[2])>Number(b[1])), 'Not portrait');
    const plain = t => t.normalize('NFKC').toLowerCase().replace(/[^a-z0-9]/g,'');
    for (const [i,face] of (await page.locator('article').all()).entries()) {
      const blocks = await face.locator('h2,h3,p,li,dt,dd,figcaption,samp').allInnerTexts();
      for (const t of blocks) assert(plain(sides[i]).includes(plain(t)),`Missing from ${format} side ${i+1}: ${t}`);
    }
    assert.match(sides[0],/Get everyone aboard.*28777.*2147483647.*Join voyage.*54 m.*Private matches don’t save.*contract progress or position\./s);
    assert.match(sides[1],/Take the watch.*Hand off the gun.*Give prize.*Release helm.*90 seconds.*New hand.*Relaunch/s);
    assert(!/file:\/|[A-Z]:[\\/]/i.test(text), 'Local path printed');
  }
  assert(requests.every(r=>r===url), 'The standalone guide requested a dependency');
  report.standaloneLoads = requests.length;
  await page.emulateMedia({media:'screen'});
  const manuals = await page.locator('a:not([href^="#"])').evaluateAll(links=>links.map(a=>a.getAttribute('href')));
  assert(manuals.includes('Stations.html#stations'), 'Missing fire-controls reference for gunners');
  // Read the packager's public docs list without running it, inspecting saves or opening a build.
  const docsList = `import ast, json, pathlib, sys
tree = ast.parse(pathlib.Path(sys.argv[1]).read_bytes())
for node in tree.body:
    if isinstance(node, ast.Assign) and any(getattr(t, 'id', '') == 'DOCS' for t in node.targets):
        print(json.dumps(ast.literal_eval(node.value)))
        break`;
  const packaged = JSON.parse(execFileSync('python', ['-B','-c',docsList,join(root,'Tools/package.py')], { encoding:'utf8' }));
  report.guideListedInPackage = packaged.includes(guide);
  for (const href of manuals) {
    assert(/^[\w.-]+\.(html|md)(#[\w-]+)?$/.test(href), 'Only relative sibling links');
    const name = 'Docs/'+href.split('#')[0];
    assert(packaged.includes(name), `Not a packaged reference: ${name}`);
    allowed.add(copy(name));
  }
  assert(new Set(manuals.map(h=>h.split('#')[0])).size>=2);
  for (const href of manuals) {
    const target = new URL(href,url);
    await page.goto(url);
    await page.locator(`a[href="${href}"]`).click();
    await page.waitForURL(target.href);
    if (target.hash) assert(await page.locator(target.hash).isVisible(),href);
    assert((await page.locator('body').innerText()).includes('Solar Cutthroats') || /Solar Cutthroats/.test(await page.title()),href);
    report.links.push(href);
  }
  assert(requests.every(r=>allowed.has(r)));
  assert.deepEqual(errors, []);
  writeFileSync(join(run,'checks.json'),JSON.stringify(report,null,2)+'\n');
  console.log(`PASS ${report.screens.length} screens, ${report.links.length} manual links, both portrait formats, no external requests or errors`);
} finally { await browser.close(); }
