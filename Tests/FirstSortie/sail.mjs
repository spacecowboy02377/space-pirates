// Only Playwright keyboard + pointer inputs. Decisions use painted HUD text and button focus.
import assert from 'node:assert/strict';
import {basename, dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {mkdirSync, readdirSync, writeFileSync} from 'node:fs';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const work = process.cwd(), out = dirname(work), bank = join(work, 'saves');
assert.equal(dirname(out), fileURLToPath(new URL('../../Evidence/FirstSortie', import.meta.url)));
assert(basename(work) === 'private' && process.env.TEMP === join(work, 'tmp'), 'Use rehearse.py');
assert.deepEqual(readdirSync(bank), []);
const route = process.argv[2], contract = route === 'iron', hands = contract ? 4 : 3;
assert(['iron','free','detour'].includes(route) && basename(out).includes('-' + route + '-'));
const origin = 'http://127.0.0.1:39783', bridge = 'ws://127.0.0.1:39783/flight';
const frames = join(out, 'screenshots'); mkdirSync(frames);
const log = {route, hands, errors: [], clicks: [], presses: [], starts: [], snapshots: [], resources: 0};
const start = performance.now(), ms = () => Math.round(performance.now() - start);
const fault = e => {if (log.errors.length < 12) log.errors.push(String(e).slice(0,550));};
const tidy = s => s.replace(/\s+/g, ' ').trim();
let page;
const view = (selector, hasText, timeout = 13000) => page.locator(selector).filter({hasText}).first().waitFor({state:'visible', timeout});
const hide = selector => page.locator(selector).waitFor({state:'hidden'});
const text = async selector => tidy(await page.locator(selector).innerText());
const key = async k => {log.clicks.push([ms(), k]); await page.keyboard.press(k);};
const click = async selector => {log.clicks.push([ms(), 'click ' + selector]); await page.locator(selector).click();};
const row = name => page.locator('#choices button').filter({hasText: name}).first();
async function choose(name) {
  const button = row(name);
  log.clicks.push([ms(), 'click ' + tidy(await button.innerText())]);
  await button.click();
}
async function walk(k, stall) {
  log.clicks.push([ms(), 'down ' + k]); await page.keyboard.down(k);
  try {await view('#readiness', stall, 5000);}
  finally {await page.keyboard.up(k); log.clicks.push([ms(), 'up ' + k]);}
  await view('#readiness', stall);
}
async function snap(name) {
  const state = await page.evaluate(() => {
    const get = s => document.querySelector(s), shown = e => e && e.getClientRects().length > 0;
    const clean = e => shown(e) ? e.innerText.replace(/\s+/g, ' ').trim() : '';
    const fields = 'count ownCode berth wallet speeds alarm advice toast target detail dist pilot guide primary secondary readiness radio radarcap meterText sheet log panelKeys'.split(' ');
    const ui = Object.fromEntries(fields.map(id => [id, clean(get('#' + id))]));
    const list = get('#choices'), rect = list.getBoundingClientRect();
    ui.rows = [...list.children].filter(shown).map(e => {
      const r = e.getBoundingClientRect();
      return {label:clean(e), visible:r.top >= rect.top - 1 && r.bottom <= rect.bottom + 1,
        wide:e.scrollWidth > e.clientWidth + 1, focus:document.activeElement === e};
    });
    ui.focus = document.activeElement.id || clean(document.activeElement).slice(0, 70);
    ui.hudFits = ['advice', 'guide', 'readiness'].every(id => {
      const e = get('#' + id); return e.clientWidth + 1 >= e.scrollWidth && e.clientHeight + 1 >= e.scrollHeight;
    });
    return ui;
  });
  const record = {name, ms:ms(), nPress:log.presses.length, ...state};
  log.snapshots.push(record);
  console.log(name, state.wallet, state.target, state.dist, state.advice, state.toast, state.sheet, state.focus);
  await page.screenshot({path:join(frames, name + '.jpg'), type:'jpeg', quality:93, timeout:15000});
  assert.deepEqual(log.errors, []);
  return record;
}
async function launch(fresh) {
  await view('#launch:enabled', /set sail/i);
  if (fresh) {
    await click('[data-mode="solo"]'); await click('[data-raid="0"]'); await click('[data-design="2"]');
    if (hands === 3) await click('[data-count="-1"]');
    await view('#count', new RegExp('^' + hands + ' / 12'));
    await page.evaluate(() => document.fonts.ready);
    await snap('01-menu');
  }
  await click('#launch');
  await page.locator('#game:visible, #note.bad:visible').first().waitFor({timeout:65000});
  assert(await page.isVisible('#game'), await text('#note'));
  await view('#ownCode', /^Hull 02/i); await view('#berth', /Helm/i); await view('#radio', /SOLO/);
  if (fresh) {
    await view('#wallet', /^250 cr.*0 hold/i); await view('#advice', /^O .*dock/i);
    await snap('02-spawn');
    await key('j'); await view('#sheet', /^Crew$/i);
    const crew = await snap('03-crew');
    assert.equal(crew.rows.filter(r => /\bAI\b/i.test(r.label)).length, hands - 1, JSON.stringify(crew.rows));
    await key('F1'); await view('#sheet', /^Guide$/i); await view('#choices', /First Watch.*On/is);
    await snap('04-guide'); await key('End');
    await page.waitForFunction(() => {const e=document.querySelector('#choices'); return e.scrollTop+e.clientHeight+2 >= e.scrollHeight;});
    await snap('05-guide-end');
    await key('F1'); await hide('#tray');
  }
}
async function enterMarket() {
  await key('g'); await view('#berth', /Anchorage/i); await view('#sheet', /Trade/i);
  await walk('w', /Armourer/i); await row(/Pressure suit/i).waitFor();
}
async function sign() {
  await key('o'); await view('#alarm', /serviced/i); await view('#sheet', /Trade/i); await snap('06-moored');
  await enterMarket(); await snap('07-centre');
  await walk('d', /Factor/i); await row(/Iron run/i).waitFor();
  await key('u'); await hide('#tray'); await snap('08-factor-closed');
  await key('e'); await view('#sheet', /Trade/i); await snap('09-factor');
  await choose(/^Iron run/i); await view('#choices', /Iron run.*pending/is); await snap('10-signed');
  await key('o'); await hide('#tray'); await view('#berth', /Helm/i);
  await view('#log', /Clear of Anchorage/i); await snap('11-cast-off');
}
async function chart() {
  await key('Tab'); await view('#sheet', /Chart/i); await view('#choices', /Iron/i);
  // Choose Anchorage first so activating the iron row must change the lock, not just the styling.
  await choose(/^Anchorage/i); await view('#target', /^Anchorage$/i);
  await key('Shift+Tab'); await view('#choices button:focus', /./);
  for (let i=0; i < 10 && !/^Iron/i.test(await text('#choices button:focus')); i++) await key('ArrowDown');
  await view('#choices button:focus', /^Iron/i);
  await key('Enter'); await view('#target', /^Iron/i); await view('#pilot', /Set course/i);
  const lock = await snap('12-chart-lock');
  await key('Enter'); await page.waitForTimeout(550);
  const repeat = await snap('13-chart-enter');
  assert.equal(repeat.focus, lock.focus); assert.match(repeat.pilot, /Set course/i);
  assert.equal(repeat.dist, lock.dist);
  assert.match(log.presses.at(-1)[1], /^target:/);
  await key('ArrowLeft'); await page.locator('#sky:focus').waitFor();
  await key('Enter'); await view('#pilot', /Cancel/i); await snap('14-chart-helm');
  await key('Tab'); await hide('#tray');
}
async function detour() {
  // Plot the initial auto-lock without N, then test the effect of taking P before the first cut.
  await key('Enter'); await view('#pilot', /Cancel/i); await snap('06-default-pilot');
  await view('#dist', /^40 m$/i, 20000); await view('#pilot', /Set course/i);
  await view('#speeds', / 0\.0 m\/s/i); await snap('07-empty-stop');
  await key('p'); await view('#target', /^Anchorage$/i); await snap('08-early-return');
  await view('#dist', /^\d{1,2} m$/i, 26500); await key('o'); await view('#alarm', /serviced/i);
  await view('#log', /Base 0 cr/i); await snap('09-empty-bank');
  await key('o'); await hide('#tray'); await view('#log', /Clear of Anchorage/i);
}
async function mine() {
  await key('n'); await view('#target', /^Iron/i); await view('#detail', /10 s.*84 cr/i);
  await snap('15-selected');
  if (contract) {
    await chart();
  } else {
    await key('m'); await view('#toast', /54 m/i); await snap('16-too-early');
    await key('Enter'); await view('#pilot', /Cancel/i); await snap('17-approach');
  }
  await view('#dist', /^(?:[1-4]?\d|5[0-3]) m$/i, 23000);
  await view('#pilot', /Set course/i, 20000); await view('#speeds', / 0\.0 m\/s/i);
  await snap('18-stopped');
  await key('m'); await view('#meterText', /Extract iron.*\d+%/i); await snap('19-cutting');
  if (!contract) {
    await view('#meterText', /Extract iron.*\b[2-6]\d%/i);
    await key('m'); await hide('#activity'); await snap('20-cancelled');
    await key('m'); await view('#meterText', /Extract iron.*\d+%/i); await snap('21-restart');
  }
  await view('#wallet', /84 hold/i, 16500); await hide('#activity');
  await view('#log', /Iron secured/i); await snap('22-secured');
}
async function settle() {
  await key('p'); await view('#target', /^Anchorage$/i); await snap('23-home');
  await view('#dist', /^\d{1,2} m$/i, 26500);
  await key('o'); await view('#alarm', /serviced/i); await view('#sheet', /Trade/i);
  const total = 250 + 84 + (contract ? 175 : 0);
  await view('#wallet', new RegExp('^' + total + ' cr.*0 hold', 'i')); await snap('24-bank');
  await key('F1'); await view('#sheet', /Guide/i); await choose(/^Voyage log/i);
  await view('#sheet', /Voyage log/i); await snap('25-receipt');
  return total;
}
async function buy(total) {
  await enterMarket();
  if (contract) await walk('a', /Shipwright/i);
  const gear = contract ? /^Hull plating/i : /^Pressure suit/i;
  const balance = total - (contract ? 110 : 85);
  await row(gear).waitFor(); await snap('26-offer');
  await choose(gear); await view('#log', /fitted/i);
  await view('#wallet', new RegExp('^' + balance + ' cr', 'i')); await snap('27-fitted');
  await leave(); await launch(false); await view('#wallet', new RegExp('^' + balance + ' cr', 'i'));
  await key('o'); await view('#alarm', /serviced/i); await enterMarket();
  if (contract) await walk('a', /Shipwright/i);
  await view('#choices button', contract ? /Hull plating\s+1/i : /Pressure suit\s+1/i);
  await snap('28-reloaded'); await leave();
}
async function leave() {
  await key('Escape'); await view('#pauseTip', /paused/i); await click('#leave'); await view('#launch', /set sail/i);
}
const browser = await chromium.launch({headless:true, executablePath:process.env.GAME_BROWSER, args:[
  '--disable-background-networking','--disable-sync','--disable-component-update','--no-first-run',
  '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--no-proxy-server','--no-pings',
  '--mute-audio','--disable-audio-input','--enable-webgl','--ignore-gpu-blocklist',
  '--disable-renderer-backgrounding','--disable-background-timer-throttling','--enable-unsafe-swiftshader'
]});
try {
  log.browser = browser.version();
  const viewport = contract ? {width:1440,height:810} : {width:1280,height:720}; log.viewport = viewport;
  const ctx = await browser.newContext({viewport, serviceWorkers:'block', permissions:[], acceptDownloads:false});
  await ctx.route('**/*', route => {
    const req = route.request();
    if (new URL(req.url()).origin === origin && req.method() === 'GET') return route.continue();
    fault('Blocked ' + req.url()); return route.abort();
  });
  await ctx.routeWebSocket(url => url.href !== bridge, ws => {fault('Blocked ' + ws.url()); return ws.close();});
  page = await ctx.newPage(); page.setDefaultTimeout(12500);
  page.on('pageerror', fault); page.on('console', m => {if (m.type() === 'error') fault(m.text());});
  page.on('requestfailed', r => fault(`${r.failure()?.errorText} ${r.url()}`));
  page.on('response', r => {log.resources++; if (!r.ok()) fault('HTTP ' + r.status() + ' ' + r.url());});
  // Audit only player-issued key names and solo parameters; no socket writes, game frames or save reads.
  page.on('websocket', ws => {
    if (ws.url() !== bridge) fault('Unexpected link');
    ws.on('socketerror', fault); ws.on('framesent', ({payload}) => {
      const m = JSON.parse(payload);
      if (m.op === 'press') log.presses.push([ms(),m.key]);
      if (m.op === 'start') {
        const {mode, crew, design, raid} = m; log.starts.push({mode,crew,design,raid});
        if (mode !== 'solo' || crew !== hands || design !== 2 || raid || m.fresh) fault('Invalid launch');
      }
    });
  });
  await page.goto(origin + '/'); await launch(true);
  if (contract) await sign();
  if (route === 'detour') await detour();
  await mine(); const total = await settle(); await buy(total);
  assert.equal(log.starts.length,2); assert.deepEqual(log.errors,[]); log.complete = true;
} catch(e) {
  fault(e.stack || e); if (page && !page.isClosed()) await snap('failure').catch(()=>{}); throw e;
} finally {
  await browser.close();
  writeFileSync(join(out,'ui.json'), JSON.stringify(log,null,2) + '\n', {flag:'wx'});
}
