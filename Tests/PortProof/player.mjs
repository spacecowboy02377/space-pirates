// The fast keyboard path from qa/voyage.mjs, without its shared screenshots or long ore run.
import assert from 'node:assert/strict';
import {existsSync, readdirSync, writeFileSync} from 'node:fs';
import {basename, dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {setTimeout as delay} from 'node:timers/promises';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const work = process.cwd(), out = dirname(work), bank = join(work, 'first-time');
assert.equal(dirname(out), fileURLToPath(new URL('../../Evidence/PortProof', import.meta.url)), 'Use run.py');
assert(basename(out).startsWith('run-') && basename(work) === 'work' && process.env.TEMP === join(work, 'tmp'));
assert.deepEqual(readdirSync(bank), [], 'First-time saves must start empty');
const origin = 'http://127.0.0.1:39494', bridge = 'ws://127.0.0.1:39494/flight';
const report = {errors: [], hulls: [], keys: [], starts: [], stops: 0, sockets: 0, resources: 0};
const fault = msg => { if (report.errors.length < 10) report.errors.push(String(msg).slice(0, 320)); };
const clean = () => { if (report.errors.length) throw Error(report.errors[0]); };
let page, live, socket;
const key = async k => { report.keys.push(k); await page.keyboard.press(k); };
const see = (selector, hasText) => page.locator(selector).filter({hasText}).waitFor({state: 'visible'});
const shot = name => page.screenshot({path: join(out, name + '.jpg'), type: 'jpeg', quality: 87});
async function until(check, message) {
  const end = performance.now() + 5000;
  while (!check()) { clean(); assert(performance.now() < end, message); await delay(30); }
}

function observe(ws) {
  socket = ws;
  report.sockets++;
  if (ws.url() !== bridge) fault('Unexpected socket: ' + ws.url());
  ws.on('socketerror', fault);
  ws.on('framesent', ({payload}) => {
    try {
      const msg = JSON.parse(payload);
      if (msg.op === 'start') {
        if (msg.mode !== 'solo' || msg.fresh) fault('Expected ordinary solo start');
        report.starts.push(msg.design);
      }
      if (msg.op === 'stop') report.stops++;
    } catch (e) { fault(e); }
  });
  ws.on('framereceived', ({payload}) => {
    try {
      const frame = JSON.parse(payload);
      if (!frame.world) { live = null; return; }
      const hand = frame.world.people.find(p => p.id === frame.id);
      const ship = frame.world.ships.find(s => s.id === hand.ship);
      if (frame.online) fault('Unexpected multiplayer session');
      live = {design: ship.design, kit: hand.kit, credits: hand.credits, frame: frame.world.frame, paused: frame.paused};
    } catch (e) { fault(e); }
  });
}

async function keyboard() {
  await see('#readiness', /^Lance Ready\b/i);
  await key('Space'); await see('#readiness', /^Lance \d+\.\d s\b/i);
  await key('f'); await see('#secondary', /Hold fire/i);
  await key('4'); await see('#berth', /Starboard|Port/i);
  await key('2'); await see('#berth', /Lower deck/i);
  await key('e'); await see('#berth', /Top deck/i);
  await key('1'); await see('#berth', /Helm/i);
  await page.keyboard.down('w');
  try { await see('#readiness', /\b[1-9]\d*% sail/i); }
  finally { await page.keyboard.up('w'); }
  report.keys.push('w');
  for (const [k, heading] of [['h', 'Repairs'], ['Tab', 'Chart'], ['F1', 'Guide']]) {
    await key(k); await see('#sheet', new RegExp('^' + heading + '$', 'i'));
    if (k === 'F1') {
      await see('#choices [data-key="mentor"]', /First Watch/i);
      await see('#choices [data-key="tab:8"]', /Voyage log/i);
      await shot('Guide');
    }
    await key(k); await page.locator('#tray').waitFor({state: 'hidden'});
  }
  console.log('PASS keyboard: fire, volley, station, ladder, throttle, repairs, chart, F1 guide');
}

async function sail(design, name) {
  const id = String(design).padStart(2, '0');
  const lease = join(bank, `Captain-${id}.json.lock`);
  await page.click(`[data-design="${design}"]`);
  assert.equal(await page.textContent('#vesselName'), name);
  await page.locator('#portrait').evaluate(async (img, url) => {
    await img.decode();
    if (img.currentSrc !== url || !img.naturalWidth) throw Error('Wrong portrait: ' + img.currentSrc);
  }, `${origin}/cards/${id}.jpg`);
  await page.click('#launch');
  await page.locator('#game:visible, #note.bad:visible').first().waitFor({timeout: 65000});
  clean();
  assert(await page.isVisible('#game'), await page.innerText('#note'));
  await see('#ownCode', new RegExp('^Hull ' + id));
  await see('#berth', /Helm/i);
  await see('#wallet', /^250 cr/i);
  await until(() => live?.design === design && live.frame > 0, `Missing live hull ${id}`);
  assert.equal(live.kit, 0); assert.equal(live.credits, 250); assert(existsSync(lease));
  await key('F2'); await page.locator('#hud').waitFor({state: 'hidden'});
  const render = await page.evaluate(async () => {
    const canvas = document.querySelector('#sky'), gl = canvas.getContext('webgl2');
    const start = performance.now();
    for (let i = 0; i < 4; i++) await new Promise(requestAnimationFrame);
    if (!gl || gl.isContextLost() || gl.getError() !== gl.NO_ERROR) throw Error('WebGL 2 fault');
    return {craft: +canvas.dataset.craft, calls: +canvas.dataset.calls, triangles: +canvas.dataset.tris,
      fourFramesMs: Math.round(performance.now() - start), resolution: [canvas.width, canvas.height]};
  });
  assert(render.craft > 0 && render.calls > 0 && render.triangles > 0, JSON.stringify(render));
  await shot('Hull-' + id);
  await key('F2'); await page.locator('#hud').waitFor({state: 'visible'});
  report.hulls.push({design, name, ...render});
  console.log('PASS', id, name, render.calls, 'draws,', render.triangles, 'triangles');
  if (design === 2) await keyboard();
  if (design !== 24) {
    await key('Escape'); await see('#pauseTip', /paused/i);
    await until(() => live?.paused, 'No pause acknowledgement');
    await page.click('#leave'); await page.locator('#menu').waitFor();
    await until(() => live === null && !existsSync(lease), 'No stop acknowledgement / lease release');
  } else {
    // Playwright drops its socket map on navigation; check the actual server lease instead.
    assert(socket && !socket.isClosed());
    assert(existsSync(lease), 'No live hull 24 lease before tab close');
    await page.close();
    await until(() => page.isClosed() && !existsSync(lease), 'Tab departure did not release hull 24');
    report.tabClosedAndReleased = true;
  }
  clean();
}

const browser = await chromium.launch({headless: true, executablePath: process.env.GAME_BROWSER, args: [
  '--disable-background-networking', '--disable-sync', '--disable-component-update', '--no-first-run',
  '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1', '--no-proxy-server', '--no-pings',
  '--mute-audio', '--use-fake-device-for-media-stream', '--enable-webgl', '--ignore-gpu-blocklist',
  '--disable-renderer-backgrounding', '--disable-background-timer-throttling', '--enable-unsafe-swiftshader'
]});
try {
  report.browser = browser.version();
  const ctx = await browser.newContext({viewport: {width: 1280, height: 720}, serviceWorkers: 'block',
    permissions: [], acceptDownloads: false});
  await ctx.route('**/*', route => {
    const req = route.request();
    if (new URL(req.url()).origin === origin && req.method() === 'GET') return route.continue();
    fault('Blocked request: ' + req.url()); return route.abort();
  });
  await ctx.routeWebSocket(url => url.href !== bridge, ws => { fault('Blocked socket: ' + ws.url()); return ws.close(); });
  page = await ctx.newPage();
  page.setDefaultTimeout(14000);
  page.on('pageerror', fault);
  page.on('console', msg => { if (msg.type() === 'error') fault(msg.text()); });
  page.on('requestfailed', req => fault(`${req.failure()?.errorText} ${req.url()}`));
  page.on('response', r => { report.resources++; if (!r.ok()) fault(`HTTP ${r.status()} ${new URL(r.url()).pathname}`); });
  page.on('websocket', observe);
  await page.goto(origin + '/');
  await page.locator('#launch:enabled').waitFor();
  clean();
  await page.click('[data-mode="solo"]'); await page.click('[data-raid="1"]');
  await page.locator('#menu .quality').dblclick({delay: 90}); await see('#menu .quality', /Lean/i);
  await shot('Selection');
  for (const [id, name] of [[2, 'Keelwing'], [5, 'Silk Knife'], [10, 'Shearwater'], [24, 'Secondhand Ghost']]) {
    await sail(id, name);
  }
  assert.deepEqual(report.starts, [2, 5, 10, 24]);
  assert.equal(report.stops, 3); assert.equal(report.sockets, 1); assert(report.tabClosedAndReleased);
  console.log('PASS four first-time solo launches, three menu departures, live tab disconnect');
} catch (e) {
  if (!report.errors.length) fault(e);
  if (page && !page.isClosed()) await shot('Failure').catch(fault);
  throw new Error(report.errors.join('; '), {cause: e});
} finally {
  try { await browser.close(); }
  finally { writeFileSync(join(out, 'player.json'), JSON.stringify(report, null, 2) + '\n', {flag: 'wx'}); }
}
