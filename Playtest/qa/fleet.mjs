// Run from the project root: node Playtest/qa/fleet.mjs [loopback Flight Test URL]
// Real input and rendered HUD only. No game internals, socket commands or microphone.
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {randomUUID} from 'node:crypto';
import {once} from 'node:events';
import {mkdirSync, writeFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {chromium} from 'playwright-core';

const url = new URL(process.argv[2] || 'http://127.0.0.1:39175/');
assert.ok(url.protocol === 'http:' && url.hostname === '127.0.0.1' && url.href === `${url.origin}/`, 'Use the loopback Flight Test root only');
const run = `run-${new Date().toISOString().replace(/[:.]/g, '-')}`;
const folder = fileURLToPath(new URL(`../../Evidence/FleetQA/${run}/`, import.meta.url));
mkdirSync(folder, {recursive:true});
console.log('Evidence:', folder);
const code = randomUUID();
const reserve = createServer().listen(0, url.hostname);
await once(reserve, 'listening');
const port = reserve.address().port;
await new Promise(done => reserve.close(done));
const browser = await chromium.launch({
  headless:true, executablePath:process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl', '--ignore-gpu-blocklist', '--disable-background-timer-throttling',
    '--disable-renderer-backgrounding', '--disable-backgrounding-occluded-windows', '--mute-audio',
    '--disable-audio-input', '--disable-background-networking', '--no-proxy-server',
    '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']
});
const proof = {schema:3, run, chrome:browser.version(), flightPort:url.port, contexts:0, frames:{}, errors:[]};
const crew = new Map();
const clean = text => String(text).replaceAll(code, '[private]').replace(/\b(?:\d{1,3}\.){3}\d{1,3}\b/g, '[address]');
const save = () => writeFileSync(join(folder, 'fleet.json'), JSON.stringify(proof, null, 2) + '\n');
const see = (page, selector, re, timeout=9000) => page.locator(selector).filter({hasText:re}).waitFor({state:'visible',timeout});
const key = async (page, k) => { await page.bringToFront(); await page.keyboard.press(k); };
const button = (page, action) => page.locator(`#choices button[data-key="${action}"]`);

async function launch(name, design, berth) {
  const context = await browser.newContext({viewport:{width:1440, height:900}, permissions:[], serviceWorkers:'block'});
  await context.route('**/*', route => {
    if (new URL(route.request().url()).origin === url.origin) return route.continue();
    proof.errors.push(`${name}: blocked non-local request`);
    return route.abort();
  });
  const page = await context.newPage();
  crew.set(name, page);
  page.setDefaultTimeout(10000);
  const error = msg => proof.errors.push(`${name}: ${clean(msg).slice(0,400)}`);
  page.on('pageerror', error);
  page.on('console', msg => { if (msg.type() === 'error') error(msg.text()); });
  page.on('response', r => { if (r.status() >= 400) error(`${r.status()} ${new URL(r.url()).pathname}`); });
  await page.goto(url.href);
  await page.waitForSelector('#launch:enabled');
  await page.click('#menu .sound');
  await see(page, '#menu .sound', /Sound off/i);
  await page.locator('#menu .quality').dblclick({delay:90});
  await see(page, '#menu .quality', /Lean/i);
  await page.click(`[data-design="${design}"]`);
  await page.click('[data-raid="0"]');
  await page.click(`[data-mode="${berth === undefined ? 'host' : 'join'}"]`);
  await page.fill('#callsign', name);
  await page.fill('#port', String(port));
  await page.fill('#code', code);
  if (berth !== undefined) {
    await page.fill('#address', url.hostname);
    await page.selectOption('#join', String(berth));
  }
  await page.click('#launch');
  await page.waitForSelector('#game:visible, #note.bad:visible', {timeout:70000});
  assert.ok(await page.locator('#game').isVisible(), clean(await page.innerText('#note')));
  await see(page, '#health', new RegExp(name, 'i'));
  return page;
}

async function capture(stage, ...portraits) {
  const group = proof.frames[stage] = {};
  await Promise.all(Array.from(crew, async ([name,page]) => {
    if (!await page.locator('#game').isVisible()) {
      group[name] = {menu:clean(await page.innerText('#note'))};
      return;
    }
    group[name] = await page.evaluate(() => {
      const ids = 'ownCode ownName berth health radio wallet target detail dist sector readiness primary secondary alarm toast speeds pilot radarcap log'.split(' ');
      const view = Object.fromEntries(ids.map(id => [id, document.getElementById(id).textContent.trim().replace(/\s+/g, ' ')]));
      const pilot = document.getElementById('pilot');
      view.pilotLocked=pilot.disabled;
      view.selectedCourse=pilot.classList.contains('on');
      if (!document.querySelector('#tray').hidden) {
        view.panel = document.querySelector('#sheet').textContent;
        view.rows = Array.from(document.querySelectorAll('#choices .row'), row => ({
          key:row.dataset.key, text:row.firstElementChild.textContent, sub:row.lastElementChild.textContent,
          selected:row.classList.contains('on')
        }));
      }
      return view;
    });
    if (portraits.includes(name)) {
      // Avoid a second pair of animation frames per tab while live defenders attack.
      const cdp = await page.context().newCDPSession(page);
      try {
        const {data} = await cdp.send('Page.captureScreenshot',{format:'png', optimizeForSpeed:true});
        writeFileSync(join(folder, `${stage}-${name}.png`),Buffer.from(data,'base64'));
      } finally { await cdp.detach(); }
    }
  }));
  save();
  console.log(stage, ...Object.entries(group).map(([name,f]) => `${name}: ${f.berth || f.menu} ${f.alarm || ''}`));
}

try {
  const host = await launch('Atlas', 2);
  const officer = await launch('Piper', 5, -1);
  const rival = await launch('Sable', 24, 0);
  proof.contexts = browser.contexts().length;
  await see(host, '#radio', /2 LINK/i);
  await see(officer, '#berth', /Officer/i);
  await see(rival, '#berth', /Captain/i);
  await key(host, 't');
  await see(host, '#target', /Secondhand Ghost/i);
  await key(host, 'k');
  await button(host, 'area:4').click();
  await see(host, '#sector', /Ion drive/i);
  await key(host, 'k');
  await host.locator('#tray').waitFor({state:'hidden'});
  await key(host, 'y');
  await key(rival, 'j');
  await see(rival, '#sheet', /Crew/i);
  // Spawn protection lasts six simulation seconds. There is no countdown on the HUD.
  await rival.waitForTimeout(6500);
  await capture('01-crews', 'Atlas', 'Piper');

  await key(host, 'Space');
  await see(host, '#detail', /Disabled/i);
  await key(host, 'b');
  await see(host, '#berth', /Boarding/i);
  await see(rival, '#alarm', /Hostile aboard/i);
  await button(rival, 'yield').waitFor();
  await rival.bringToFront();
  const boardedAt = performance.now();
  await capture('02-boarded', 'Sable', 'Atlas');
  console.log('Boarding capture ms:',Math.round(performance.now()-boardedAt));
  await button(rival, 'yield').click();
  await see(rival, '#alarm', /Colours struck/i);
  await see(host, '#primary', /Review terms/i);
  await key(host, 'j');
  await button(host, 'accept').waitFor();
  await capture('03-terms', 'Atlas', 'Sable');

  await button(host, 'accept').click();
  await see(host, '#primary', /Assign captain/i);
  await see(rival, '#berth', /Deckhand/i);
  await see(rival, '#ownName', /Keelwing/i);
  await key(rival, '1');
  await see(rival, '#toast', /Only the captain steers/i);
  // Transfer discards the old ship's tray. Re-open it as the recruited hand.
  await rival.locator('#tray').waitFor({state:'hidden'});
  await key(rival, 'j');
  await see(rival, '#sheet', /Crew/i);
  await capture('04-recruited', 'Sable');

  // The default officer can be a hired hand. Click the human's exact roster label.
  await key(officer, '1');
  await see(officer, '#toast', /Only the captain steers/i);
  const officerPick=host.locator('#choices button[data-key^="pick:"]').filter({has:host.getByText(/^P\d+ Piper$/)});
  const sailor=(await officerPick.getAttribute('data-key')).split(':')[1];
  const trophy=(await host.locator('#target').innerText()).match(/^#(\d+) /)[1];
  await officerPick.click();
  const promotion=`appoint:${sailor}:${trophy}`;
  await see(host, `[data-key="${promotion}"]`, new RegExp(`Promote P${sailor} Piper`,'i'));
  await capture('05-nominee', 'Atlas', 'Piper');
  await officer.locator('#toast:empty').waitFor({state:'attached'});
  await button(host, promotion).click();
  await see(officer, '#ownName', /Secondhand Ghost/i);
  await see(officer, '#alarm', /Under flagship orders/i);
  await see(host, '#primary', /Fleet orders/i);
  await key(host, 'j');
  await see(host, '#choices [data-key^="command:"]', new RegExp(`Recall #${trophy} Ghost`,'i'));
  await capture('06-appointed', 'Piper', 'Atlas');

  // The prize cannot cancel a flagship order, but highlights the exact selected leg.
  const ship = proof.frames['06-appointed'].Piper.ownCode.split('#')[1];
  await key(host, 'Tab');
  await see(host, '#sheet', /Chart/i);
  const gold = host.locator('#choices button[data-key^="target:"]').filter({hasText:/^Gold · /i}).first();
  const deposit = await gold.getAttribute('data-key');
  await gold.click();
  await see(host, '#target', /^Gold · /i);
  await key(host, 'j');
  const command = host.locator(`#choices button[data-key^="command:${ship}:${deposit.split(':')[1]}:"]`);
  await command.filter({hasText:new RegExp(`Order #${trophy} Ghost`,'i')}).waitFor();
  await key(officer, 'Tab');
  await button(officer, deposit).click();
  await see(officer, '#target', /^Gold · /i);
  await key(officer, 'Tab');
  await officer.locator('#tray').waitFor({state:'hidden'});
  await capture('07-destination', 'Atlas');
  await command.click();
  await see(officer, '#log', /Flagship orders received/i);
  await see(officer, '#pilot.on:disabled', /Flagship orders/i);
  const start = parseFloat(proof.frames['07-destination'].Piper.dist);
  await officer.waitForFunction(from => parseFloat(document.querySelector('#dist').textContent) <= from - 25, start);
  await key(officer, 'Enter');
  await see(officer, '#toast', /Flagship course/i);
  await capture('08-under-orders', 'Piper');

  const release = button(host, `release:${ship}`);
  await release.click();
  await release.waitFor({state:'detached'});
  await see(officer, '#log', /Helm released/i);
  await see(officer, '#pilot:enabled:not(.on)', /Set course/i);
  await key(officer, 'j');
  await button(officer, 'break').waitFor();
  await officer.locator('#toast:empty').waitFor({state:'attached'});
  await capture('09-released', 'Piper', 'Atlas');

  // The same Enter that failed under orders now plots a course on the prize.
  await key(officer, 'j');
  await key(officer, 'Enter');
  await see(officer, '#pilot', /Cancel/i);
  await capture('10-free-helm', 'Piper');
  await see(officer, '#pilot', /Set course/i, 30000);
  await see(officer, '#speeds', /\/\s+0\.0 m\/s$/);
  await key(officer, 'j');
  await button(officer, 'break').waitFor();
  await button(host, `target:${ship}`).click();
  await see(host, '#primary', /Fleet orders/i);
  await capture('11-deposit', 'Piper', 'Atlas');

  await button(officer, 'break').click();
  await see(officer, '#alarm', /Deserter • −20% until victory/i);
  await command.waitFor({state:'detached'});
  await see(host, '#primary', /Storm lance/i);
  await capture('12-deserted', 'Piper', 'Atlas', 'Sable');

  await key(officer, 'j');
  await key(officer, 't');
  await see(officer, '#target', /Keelwing/i);
  await key(officer, 'y');
  // The penalty must outlive the event, not just be a short-lived notification.
  await officer.locator('#log:empty').waitFor({state:'attached'});
  await capture('13-rivals', 'Piper');

  await key(host, 'Escape');
  await host.click('#leave');
  await Promise.all([host, officer, rival].map(page => page.waitForSelector('#menu')));
  assert.deepEqual(proof.errors, []);
} catch (error) {
  proof.errors.push(clean(error));
  await capture('fault', ...crew.keys()).catch(e => proof.errors.push(clean(e)));
  throw new Error(clean(error.stack));
} finally {
  save();
  await browser.close();
}
const audit = fileURLToPath(new URL('../../Tests/FleetQA/fleet.test.mjs', import.meta.url));
const check = spawnSync(process.execPath, ['--test', audit], {stdio:'inherit', env:{...process.env, FLEET_RUN:run}});
if (check.error) throw check.error;
process.exitCode = check.status ?? 1;
