// From project root: node Tests/ShipyardCard/check.mjs. No game, server or GPU.
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const root = new URL('../../', import.meta.url);
const source = path => readFileSync(new URL(path, root), 'utf8');
const card = new URL('Docs/Shipyard.html', root);
const locked = JSON.parse(source('Art/Locked/approved.json'));
const designs = ['02', '05', '10', '24'];
assert(existsSync(card), 'Missing offline shipyard card');
const { chromium } = createRequire(new URL('Playtest/package.json', root))('playwright-core');
const browser = await chromium.launch({
  executablePath: process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args: ['--disable-gpu', '--disable-background-networking'], headless: true
});
try {
  const page = await browser.newPage({offline:true, viewport:{width:1440,height:960}});
  const requests = [], errors = [];
  page.on('request', req => requests.push(req.url()));
  page.on('pageerror', error => errors.push(error.message));
  page.on('console', msg => { if(msg.type()==='error') errors.push(msg.text()); });
  await page.goto(card.href);
  const names = await page.locator('article h2').allInnerTexts();
  assert.deepEqual(names.map(s => s.replace(/\s+/g, ' ').trim()), designs.map(id => `${id} ${locked[id].name}`));
  const sim = name => source(`Unity/Assets/Scripts/Simulation/${name}.cs`);
  const rated = sim('Fleet').match(/Cruise\(\)=>(.*?);/)[1];
  const yaw = sim('Navigation').match(/float yaw=.*?s.design==(\d+)\?([.\d]+)f:([.\d]+)f/);
  const rigs = sim('CombatGeometry').split('static readonly Layout Rig').slice(1);
  const anchors = JSON.parse(source('Art/Anchors/fleet.json'));
  const models = page.locator('article');
  for (const [i,id] of designs.entries()) {
    const speed = Number(rated.match(new RegExp(`design==${Number(id)}\\?(\\d+)`))?.[1] ?? rated.split(':').at(-1));
    const rudder = Number(yaw[Number(id)===Number(yaw[1]) ? 2 : 3]);
    const group = rigs.find(s => s.startsWith(id+' '));
    const [fore,aft] = ['ForeSail','AftSail'].map(zone => group.split(`new Curtain(Area.${zone},`).length-1);
    const hull = models.nth(i);
    const actual = await hull.locator('dd').allTextContents();
    assert.deepEqual(actual, [`${speed} m/s`, `≈${(Math.PI/2/rudder).toFixed(1)} s`, `${fore} fore · ${aft} aft`], id+' specifications');
    assert.equal(fore+aft, anchors[id].sails.length);
    assert.equal(anchors[id].source, locked[id].source);
    assert.equal(await hull.locator('figure .cloth').count(),fore+aft);
    assert.equal(await hull.locator('figure .aim').count(),2);
    assert.equal(await hull.locator('figure .drive').count(),2);
    assert.equal(anchors[id].guns.length,8);
    assert(await hull.locator('.order').innerText());
  }
  const guns = sim('Guns');
  const arc = Math.acos(Number(guns.match(/ArcLimit=([.\d]+)f/)[1]))*180/Math.PI;
  const range = guns.match(/distance>(\d+)\|\|distance<(\d+)/);
  const watch = sim('Watch').match(/Abs\(broad\)<([.\d]+)f\|\|ray.Length\(\)>(\d+)/);
  const watchAngle = Math.acos(Number(watch[1]))*180/Math.PI;
  const spot = guns.match(/op=="spot".*?\.p\)<(\d+)\)\{\s*t.spot=(\d+)/);
  const defence = guns.match(/op=="fire"&&h.room==Room.Lookout.*?\.p\)<(\d+)/);
  const cap = Number(sim('Damage').match(/Rigging\(Ship s\).*?1-Min\(([.\d]+)f/)[1]);
  const turn = sim('Navigation').match(/float yaw=.*?\(([.\d]+)f\+([.\d]+)f\*rig\)/);
  const text = await page.locator('main').innerText();
  const tokens = [`${arc.toFixed(1)}°`, `${watchAngle.toFixed(1)}°`,`${range[2]}–${range[1]} m`,
    `≤${watch[2]} m`, `<${spot[1]} m`, `${spot[2]} s`, `<${defence[1]} m`];
  for (const token of tokens) assert(text.includes(token), 'Missing: '+token);
  for (const count of [1,2]) {
    const rig = 1-count*cap;
    const rate = Number(turn[1])+Number(turn[2])*rig;
    const cells = await page.locator('.rigging tbody tr').nth(count-1).locator('td').allTextContents();
    assert.deepEqual(cells,[`${Math.round(100*rig)}%`, `≈${Math.round(100*rate)}%`]);
  }
  const evidence = new URL('Evidence/ShipyardCard/', root);
  mkdirSync(evidence, {recursive:true});
  const path = name => fileURLToPath(new URL(name, evidence));
  const images = await page.locator('img').evaluateAll(async imgs => {
    await Promise.all(imgs.map(img => img.decode()));
    return imgs.map(img => [img.complete && img.naturalWidth >= 600 && img.alt.length > 10, img.currentSrc.startsWith('data:image/')]);
  });
  assert.equal(images.length, 8);
  assert(images.flat().every(Boolean), 'missing original embedded images or labels');
  for (const id of designs) {
    const points = await page.locator(`#ship-${id} .aim`).evaluateAll(tags => tags.map(t => t.dataset.aim.split(',').map(Number)));
    assert.deepEqual(points, anchors[id].sailHits.map(h => h.aim));
  }
  const snapshot = async name => page.screenshot({path:path(name+'.png'), fullPage:true, animations:'disabled'});
  const verify = async (view, width, height) => {
    await page.setViewportSize({width,height});
    await page.locator(`label:has(#${view})`).click();
    assert(await page.locator(`#${view}`).isChecked());
    for (const [cls,mode] of [['beauty',view!=='drives'],['markers',view==='targets'],['stern',view==='drives'],['motors',view==='drives']])
      assert.equal(await page.locator(`figure .${cls}:visible`).count(),mode?4:0,`${width}px, ${view}: ${cls}`);
    const check = await page.evaluate(() => {
      const content = [...document.querySelectorAll('body,header,article,section,dd,h2,table,th,td,figure,p,fieldset')];
      const overflow = content.filter(el => el.offsetWidth > 0 && el.scrollWidth > el.clientWidth+1).map(el => [el.tagName, el.className]);
      const copy = [...document.querySelectorAll('article p, section p, th, td, dt, dd, h2, kbd, label span')].filter(el => el.getBoundingClientRect().width>0);
      const font = Math.min(...copy.map(e=>parseFloat(getComputedStyle(e).fontSize)));
      const heights = [...document.querySelectorAll('article')].map(e=>e.getBoundingClientRect().top);
      const dims = [...document.querySelectorAll('figure')].map(el=>el.getBoundingClientRect().width);
      const spread = Math.max(...dims)-Math.min(...dims);
      return {overflow, font, spread, columns:heights.filter(x=>x===heights[0]).length,height:document.documentElement.scrollHeight};
    });
    assert.deepEqual(check.overflow,[], `${width}px: ${JSON.stringify(check.overflow)}`);
    assert(check.font>=13, `Small type at ${width}px: ${check.font}`);
    if (width>=1280) {
      assert.equal(check.columns,4);
      assert(check.spread<=1, `Uneven comparison plates: ${check.spread}px`);
      assert(check.height<=height, `Scroll at ${width}×${height}: ${check.height}px`);
    }
    if (width<=390) assert.equal(check.columns,1);
    return check;
  };
  const sizes = {};
  for(const [width,height] of [[320,640],[390,844],[720,960],[1024,768],[1200,800],[1280,720],[1366,768],[1440,900],[1920,1080],[1440,960]]) {
    sizes[`${width}x${height}`] = await verify('fleet',width,height);
    if (width===390) await snapshot('Phone');
    if (width===1440 && height===960) await snapshot('Fleet');
    if (width===1280) await snapshot('Laptop');
  }
  await page.keyboard.press('ArrowRight');
  assert(await page.locator('#targets').isChecked(),'Keyboard view selection');
  await verify('targets',1440,960); await snapshot('Sail-targets');
  await verify('drives',1440,960); await snapshot('Stern-drives');
  await verify('targets',320,640);
  await verify('drives',390,844);
  await page.evaluate(() => { window.print=()=>{document.title='Print requested'}; });
  await page.getByRole('button',{name:'Print fleet card'}).click();
  assert.equal(await page.title(),'Print requested');
  await page.reload();
  await verify('drives',1440,960);
  await page.emulateMedia({media:'print'});
  assert.equal(await page.locator('figure .beauty:visible').count(),4,'printing must restore the fleet view');
  assert.equal(await page.locator('figure .stern:visible, fieldset:visible, button:visible').count(),0);
  const printType = await page.locator('h1,h2,article p,dt,dd,th,td,kbd,.datum').evaluateAll(tags =>
    Math.min(...tags.filter(t=>t.getBoundingClientRect().width>0).map(t=>parseFloat(getComputedStyle(t).fontSize))));
  assert(printType>=16, `Body under 12pt on paper: ${printType}px`);
  const paper = {};
  for (const format of ['A4','Letter']) {
    const pdf = await page.pdf({format, path:path(`Shipyard-${format}.pdf`),printBackground:false, displayHeaderFooter:false});
    const count = pdf.toString('latin1').match(/\/Type\s*\/Page\b/g)?.length;
    paper[format] = count;
    assert.equal(count, 1, `Not a single ${format} sheet`);
  }
  await page.setViewportSize({width:725,height:990});
  await snapshot('Print-preview');
  assert.deepEqual(requests, [card.href,card.href]);
  assert.deepEqual(errors, []);
  console.log(JSON.stringify({designs,images:images.length,views:3,sizes,paper,printMinPt:printType*72/96,requests:requests.length,errors}));
} finally { await browser.close(); }
