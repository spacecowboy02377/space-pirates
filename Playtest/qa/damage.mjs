// node Playtest/qa/damage.mjs [all|damage|oxygen|prompt] [http://127.0.0.1:PORT/] — isolated private matches against the packaged player.
// Only visible UI, native Playwright input and wall time. No game hooks, packet reads, clock overrides or mic.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {randomUUID} from 'node:crypto';
import {writeFileSync} from 'node:fs';
import {resolve} from 'node:path';
import {setTimeout as delay} from 'node:timers/promises';
import {evidence, freePort, player} from '../../Tests/DamageControl/player.mjs';

const viewport = {width:960, height:600};
const selected = process.argv[2] || 'all';
assert(['all','damage','oxygen','prompt'].includes(selected), 'Expected all, damage, oxygen or prompt');
const key = async (page, k) => { await page.bringToFront(); await page.keyboard.press(k); };
const button = (page, cmd) => page.locator(`#choices button[data-key="${cmd}"]`).click();
const leak = /1 air leak\s*•\s*R to repair/i;
const free = /Nanites.*hands free/i;
const below = /Lower deck/i;
const seconds = (a,b) => Number(((b.ms-a.ms)/1000).toFixed(3));
let run;

// Read a single displayed frame atomically. In particular, hidden tray/meter text is stale after completion.
async function hud(page) {
  return page.evaluate(() => {
    const read = selector => {
      const el = document.querySelector(selector);
      return el?.getClientRects().length ? el.innerText.trim().replace(/\s+/g,' ') : '';
    };
    const gauge = n => read(`#gauges .scale:nth-child(${n}) span`);
    const [,air,kPa] = gauge(2).match(/^(\d+)%\s*\/\s*(\d+) kPa$/i) || [];
    const meter = read('#meterText');
    return {ms:Math.round(performance.now()), ship:read('#ownName'), berth:read('#berth'), hull:parseInt(gauge(1)), air:+air, kPa:+kPa,
      tank:parseFloat(read('#suit span')), hp:parseInt(read('#health span')), alarm:read('#alarm'),
      meter, percent:parseInt(meter.match(/\d+(?=%)/)?.[0]), log:read('#log'), toast:read('#toast'),
      repair:read('#choices [data-key^="repair:"]'), panel:read('#sheet'), target:read('#target'),
      detail:read('#detail'), readiness:read('#readiness'), sector:read('#sector'), radio:read('#radio')};
  });
}

function record(label, s) {
  run.checkpoints.push({label, ...s});
  console.log(label, `${s.berth} | ${s.hull}% hull ${s.air}% air ${s.kPa} kPa | ${s.tank}s ${s.hp} HP`, s.alarm, s.meter);
  return s;
}
async function until(page, label, condition, timeout=6000, check=()=>{}) {
  run.phase = label;
  const deadline = performance.now()+timeout;
  let s;
  do {
    s = await hud(page);
    assert(s.berth && Number.isFinite(s.kPa) && Number.isFinite(s.hp) && Number.isFinite(s.tank), `Lost HUD during ${label}: ${JSON.stringify(s)}`);
    check(s);
    if (condition(s)) return record(label,s);
    await delay(65);
  } while (performance.now()<deadline);
  assert.fail(`Stuck waiting for ${label} (${timeout} ms). Last visible HUD: ${JSON.stringify(s)}`);
}
function timed(label, a, b, expected, tolerance=0.6) {
  const actual = seconds(a,b);
  run.timings.push({label,actual,expected,tolerance,unit:'s'});
  console.log(label, actual+' s');
  assert(Math.abs(actual-expected)<=tolerance, `${label}: ${actual} s; expected ${expected} ± ${tolerance} s`);
}
async function shot(p, name) {
  const file = `${run.test}-${name}.png`;
  const image=await p.screenshot({path:resolve(evidence,file),timeout:9000});
  assert.deepEqual([image.readUInt32BE(16),image.readUInt32BE(20)], [viewport.width,viewport.height]);
  run.screenshots.push(file);
}

async function client(browser, pages, match, host) {
  const name = host ? 'Flint' : 'Mica';
  run.phase = `Launch ${name}`;
  const p = await browser.newPage({viewport});
  pages.push(p);
  p.setDefaultTimeout(10000);
  p.on('pageerror', err => run.errors.push(`${name}: ${err.message}`));
  p.on('console', msg => { if(msg.type()==='error') run.errors.push(`${name}: ${msg.text().slice(0,300)}`); });
  await p.goto(run.url);
  await p.waitForSelector('#launch:enabled');
  await p.click(`[data-design="${host ? 2 : 24}"]`);
  await p.click('[data-raid="0"]');
  await p.click('[data-count="-1"]');
  assert.match(await p.innerText('#count'),/^3 \/ 12$/);
  await p.locator('#menu .quality').dblclick({delay:110});
  await p.click('#menu .sound');
  assert.match(await p.innerText('#menu .quality'), /Lean/i);
  assert.match(await p.innerText('#menu .sound'), /Sound off/i);
  await p.click(`[data-mode="${host?'host':'join'}"]`);
  await p.fill('#callsign',name);
  await p.fill('#port',String(match.port));
  await p.fill('#code',match.code);
  if(!host){await p.fill('#address','127.0.0.1');await p.selectOption('#join','0');}
  await p.click('#launch');
  await p.locator('#game:visible, #note.bad:visible').first().waitFor({timeout:65000});
  assert(await p.isVisible('#game'),await p.innerText('#note'));
  await p.locator('#berth').filter({hasText:/Captain.*Helm/i}).waitFor();
  assert.match(await p.innerText('#ownName'),host?/Keelwing/i:/Secondhand Ghost/i);
  return p;
}

async function robot(p, outside, brokenHull) {
  const stage = outside ? 'Plating' : 'Cabin';
  const site = outside ? /Top deck/i : below;
  const away = outside ? below : /Helm/i;
  const started = await until(p,`${stage}: deployment`,s=>/Deploying.*hold still/i.test(s.alarm) && /Deploying tool/i.test(s.meter));
  assert.match(started.berth,site);
  assert(started.percent<=15,'Missed the start of deployment');
  if(outside) await shot(p,'03b-exterior-placement');
  let progress = started.percent;
  const deployed = await until(p,`${stage}: robot working`,s=>free.test(s.meter),5000,s=>{
    assert.match(s.berth,site);
    if(free.test(s.meter)) return;
    assert.match(s.alarm,/Deploying.*hold still/i);
    assert(s.percent>=progress,'Placement progress regressed');
    progress=s.percent;
  });
  assert(progress>=80 && deployed.percent<10, 'Expected a completed placement and a fresh autonomous meter');
  assert.match(deployed.log,/Robot working.*hands free/i);
  timed(`${stage} placement`,started,deployed,3);
  await key(p,outside?'2':'1');
  const left = await until(p,`${stage}: left site`,s=>away.test(s.berth) && free.test(s.meter),2500);
  assert(seconds(deployed,left)<2,'Did not leave promptly after deployment');
  if(!outside) await shot(p,'02-hands-free');
  progress=left.percent;
  let middle;
  const done = await until(p,`${stage}: autonomous completion`,s=>!s.meter,17000,s=>{
    assert.match(s.berth,away);
    if(!s.meter) return;
    assert.match(s.meter,free);
    assert(s.percent>=progress,'Autonomous progress regressed');
    progress=s.percent;
    assert.equal(s.hull,brokenHull,'Structure changed before the exterior job finished');
    if(!outside) assert.match(s.alarm,/1 air leak/i);
    else {assert.equal(s.alarm,'');assert.equal(s.air,started.air,'Sealed ship lost or gained reserve gas');}
    if(!middle && s.percent>=50) middle=record(`${stage}: still away at halfway`,s);
  });
  assert(middle && progress>=95,'Robot did not stay active to the end of the patch');
  timed(`${stage} hands-free patch`,deployed,done,15);
  assert.equal(done.alarm,'');
  assert.match(done.log,outside?/Hull restored/i:/Hull sealed.*outer skin exposed/i);
  if(!outside) assert(done.kPa<middle.kPa && middle.kPa<left.kPa && done.air<middle.air && middle.air<left.air,
    'The live breach should continue draining both pressure and reserve until sealed');
  return done;
}

async function breach(gun, p) {
  const before=await hud(p);
  assert.deepEqual([before.hull,before.air,before.kPa],[100,100,100]);
  await key(p,'h');await button(p,'assist');
  await p.locator('#choices [data-key="assist"]').filter({hasText:/Standby/i}).waitFor();
  await key(p,'h');await key(p,'2');
  await until(p,'Manual watch, below',s=>below.test(s.berth) && !s.panel);
  await key(gun,'t');
  await until(gun,'Rival targeted',s=>/Secondhand Ghost/i.test(s.target)&&/100% hull/i.test(s.detail));
  await key(gun,'4');
  await until(gun,'Hull in gun sights',s=>/Port 1/i.test(s.berth)&&/Hull/i.test(s.sector)&&/70 rounds/i.test(s.readiness));
  // A new rival has six seconds of protection, not shown as a HUD countdown.
  await delay(6300);
  await key(gun,'Space');
  await until(gun,'Port cannon confirmed hit',s=>/69 rounds/i.test(s.readiness)&&/Hull hit/i.test(s.log)&&/76% hull/i.test(s.detail));
  const hit=await until(p,'Hull breached, repair alert',s=>leak.test(s.alarm)&&/Hull breached.*losing air/i.test(s.log));
  assert.equal(hit.hull,76,'One cannon must remove 24 structure');
  const falling=await until(p,'Pressure and reserve falling',s=>s.kPa<=hit.kPa-3 && s.air<hit.air);
  assert.match(falling.alarm,leak);
  await key(p,'h');
  const wound=await until(p,'One unattended hull leak',s=>/Hull.*24.*Air leak/i.test(s.repair));
  const row=p.locator('#choices button[data-key^="repair:"]');
  assert.equal(await row.count(),1);
  const id=await row.getAttribute('data-key');
  if(run.test==='damage') await shot(p,'01-breach');
  await key(p,'h');await key(p,'r');
  return {hit,wound,id,row};
}

async function damage(gun,p) {
  const {hit,wound,id,row}=await breach(gun,p);
  const sealed=await robot(p,false,wound.hull);
  assert.equal(sealed.hull,hit.hull,'Cabin seal must not restore structure');
  await key(p,'h');
  const residual=await until(p,'Residual outer skin',s=>/Hull.*24.*Outer skin/i.test(s.repair));
  assert.equal(await row.getAttribute('data-key'),id,'The same wound must remain for plating');
  assert(residual.air<100 && residual.kPa<100);
  await shot(p,'03-outer-skin');
  const recovered=await until(p,'Pressure recovered without reserve or plating',s=>s.kPa===100,10000,s=>{
    assert.equal(s.air,sealed.air);assert.equal(s.hull,hit.hull);assert.equal(s.alarm,'');
  });
  assert(recovered.kPa>sealed.kPa);
  run.pressureRecoverySeconds=seconds(sealed,recovered);
  await key(p,'3');
  await until(p,'EVA at residual wound',s=>/Top deck/i.test(s.berth)&&/EVA/i.test(s.alarm)&&/Outer skin/i.test(s.repair));
  await button(p,id);await key(p,'h');
  const restored=await robot(p,true,hit.hull);
  assert.deepEqual([restored.hull,restored.kPa,restored.air],[100,100,sealed.air]);
  await key(p,'h');
  await p.locator('#choices').filter({hasText:/No damage reported/i}).waitFor();
  assert.equal(await row.count(),0);
  assert.match(await p.innerText('#choices [data-key="assist"]'),/Standby/i);
  await shot(p,'04-restored');
  await until(gun,'Shooter sees repaired hull',s=>/Secondhand Ghost/i.test(s.target)&&/100% hull/i.test(s.detail)&&/69 rounds/i.test(s.readiness));
}

// Isolate a contradictory HUD instruction without interrupting either timed gameplay run.
async function prompt(gun,p) {
  await breach(gun,p);
  await until(p,'Sole leak assigned',s=>free.test(s.meter)&&/Robot working/i.test(s.log));
  await key(p,'1');
  const busy=await until(p,'Helm with one active robot',s=>/Helm/i.test(s.berth)&&free.test(s.meter));
  if(/R to repair/i.test(busy.alarm)) {
    await key(p,'r');
    const response=await until(p,'Follow the advertised action',s=>s.toast!==busy.toast||!free.test(s.meter),2000);
    assert.match(response.meter,free,'Repeated repair must not cancel the robot');
    await shot(p,'01-advertised-action');
    assert.doesNotMatch(response.toast,/No unattended damage/i,
      `The only hole is being patched, but the HUD says “${busy.alarm}” and pressing R says “${response.toast}”`);
  }
  assert.doesNotMatch(busy.alarm,/R to repair/i,'Do not advertise repair when the sole leak is already assigned');
}

async function oxygen(host,p) {
  await key(p,'2');
  const full=await until(p,'Fresh suit below',s=>below.test(s.berth)&&s.tank===30&&s.hp===240);
  await key(p,'6');
  const out=await until(p,'Keel EVA',s=>/Keel EVA/i.test(s.berth)&&/EVA.*30 s.*2 to refill/i.test(s.alarm));
  assert(out.tank>=29.5 && out.hp===full.hp);
  let last=out.tank;
  const thresholds=[20,10,1];
  // The tank rounds to a tenth, but the alarm counts whole seconds remaining. Time both
  // edges separately, and require the warning to reach zero BEFORE any HP can be lost.
  const zeroAlarm=/^EVA\s*·\s*0 s\s*•\s*2 to refill$/i;
  let firstZero;
  const empty=await until(p,'Both oxygen displays empty',s=>zeroAlarm.test(s.alarm),32500,s=>{
    assert.match(s.berth,/Keel EVA/i);assert.match(s.alarm,/EVA.*2 to refill/i);
    assert(s.tank<=last && s.tank>=0,'Oxygen must count down while outside');
    if(s.tank>0 || !zeroAlarm.test(s.alarm)) assert.equal(s.hp,full.hp,'Lost health before oxygen ran out');
    if(s.tank===0 && !firstZero) firstZero=record('First 0.0 s tank reading',s);
    if(s.tank<=thresholds[0]) record(`Tank at ${thresholds.shift()} s`,s);
    last=s.tank;
  });
  assert.equal(empty.tank,0,'EVA alarm reached zero while gauge was positive');
  assert.deepEqual(thresholds,[]);
  timed('Tank gauge zero',out,firstZero,30);
  timed('Suit exhaustion',out,empty,30);
  timed('Tank/alert zero offset',firstZero,empty,0,0.25);
  const firstHurt=await until(p,'First visible HP loss',s=>s.hp<full.hp,1000,s=>{
    assert.equal(s.tank,0);assert.match(s.alarm,zeroAlarm);
  });
  timed('Health drain onset',out,firstHurt,30);
  const hurt=await until(p,'HP falling at zero oxygen',s=>s.hp<=full.hp-20,2500,s=>{
    assert.equal(s.tank,0);assert(s.hp>0);assert.match(s.alarm,zeroAlarm);
  });
  assert(hurt.hp<empty.hp);
  await shot(p,'01-exhausted');
  await key(p,'2');
  const back=await until(p,'Back below, refilling',s=>below.test(s.berth)&&s.tank>0&&s.tank<30&&!s.alarm,2000);
  assert(back.hp>0 && back.hp<=hurt.hp && back.tank<5);
  last=back.tank;
  const refilled=await until(p,'Full tank, stable health',s=>s.tank===30,5000,s=>{
    assert.match(s.berth,below);assert.equal(s.alarm,'');assert.equal(s.hp,back.hp);
    assert(s.tank>=last,'Tank ran down below deck');last=s.tank;
  });
  timed('Suit refill',back,refilled,3);
  assert.deepEqual([refilled.air,refilled.kPa,refilled.hull],[100,100,100]);
  await shot(p,'02-refilled');
  assert.match((await hud(host)).radio,/1 link/i);
}

async function trial(browser,server,test) {
  const pages=[];
  run={test:test.name,started:new Date().toISOString(),url:server.url,source:server.source,viewport,
    graphics:'Lean',browser:browser.version(),checkpoints:[],timings:[],screenshots:[],errors:[],passed:false};
  try {
    const match={port:await freePort(),code:randomUUID()};
    const host=await client(browser,pages,match,true);
    const rival=await client(browser,pages,match,false);
    await until(host,'Private captain connected',s=>/1 link/i.test(s.radio));
    await test(host,rival);
    await key(host,'Escape');await host.click('#leave');
    await Promise.all(pages.map(p=>p.waitForSelector('#menu')));
    assert.deepEqual(run.errors,[],'Browser errors');
    run.passed=true;console.log('PASS',test.name);
  } catch (error) {
    run.errors.push(error.stack || String(error));
    console.error('FAIL',test.name,run.phase,error);
    process.exitCode=1;
    for(const [i,p] of pages.entries()){
      if(p.isClosed()) continue;
      if(await p.isVisible('#game')) record(`Fault client ${i}`,await hud(p));
      if(!run.screenshots.includes('prompt-01-advertised-action.png'))
        await shot(p,`fault-${i}`).catch(e=>run.errors.push(e.message));
    }
  } finally {
    writeFileSync(resolve(evidence,test.name+'.json'),JSON.stringify(run,null,2)+'\n');
    await Promise.all(pages.map(p=>p.context().close()));
  }
}

const server=await player();
let browser;
try {
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-timer-throttling',
      '--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows']});
  for(const test of [damage,oxygen,prompt]) if(selected==='all'||test.name===selected) await trial(browser,server,test);
} finally {
  try {await browser?.close();} finally {await server.stop();}
}
