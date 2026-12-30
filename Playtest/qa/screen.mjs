// node Playtest/qa/screen.mjs [--stage-h | Flight directory | dedicated http://127.0.0.1:PORT/] [--focus] [--strict]
// Two real crews, keyboard/mouse only. Read what players see, not game state or packets.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {randomUUID} from 'node:crypto';
import {mkdirSync, rmSync, writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {setTimeout as wait} from 'node:timers/promises';
import {target,evidence,matchPort,launch} from '../../Tests/Lookout/player.mjs';
import {compareSights} from '../../Tests/Lookout/sights.mjs';
import {audit,flares,hp,rounds} from '../../Tests/Lookout/audit.mjs';
import {stage,stageFolder,launchStage} from '../../Tests/ScreenQA/stage.mjs';
import {auditStage} from '../../Tests/ScreenQA/audit.mjs';

const strict = process.argv.includes('--strict');
const focus = process.argv.includes('--focus');
const args = process.argv.slice(2).filter(v=>v!=='--strict' && v!=='--focus');
assert(args.length<=1,'Expected at most one Flight directory or loopback URL');
const historical = args[0]==='--stage-h';
assert(!focus || (!historical && args.length===1),'--focus needs an explicit current package or dedicated loopback URL');
const staged = historical || focus;
const source = historical ? stage : target(args[0]);
if(focus)source.candidate='Focused';
const folder = staged ? stageFolder() : evidence(), temp = join(folder,'temp');
console.log('Evidence:',folder);
mkdirSync(temp);
process.env.TEMP = process.env.TMP = process.env.TMPDIR = temp;
const code = randomUUID(), viewport = {width:960,height:600};
const run = {schema:historical?1:2,source,viewport,strict,started:new Date().toISOString(),players:{},events:[],times:{},frames:{},errors:[],passed:false};
const clean = s=>String(s).replaceAll(code,'[private]');
const save = ()=>writeFileSync(join(folder,'screen.json'),clean(JSON.stringify(run,null,2))+'\n');
const now = ()=>Math.round(performance.now());
const pages = new Map();
let browser,stop;
async function key(page,key) {
  await page.bringToFront();
  run.events.push([now(),pages.get(page),key]);
  await page.keyboard.press(key);
  return run.events.at(-1)[0];
}
const see = (page,selector,re,timeout=8000)=>page.locator(selector).filter({hasText:re}).waitFor({state:'visible',timeout});
const row = (page,key)=>page.locator(`#choices button[data-key="${key}"]`);
async function enter(name,host) {
  const context = await browser.newContext({viewport,permissions:[],serviceWorkers:'block'});
  const origin = new URL(source.url).origin;
  await context.route('**/*',route=>{
    if (new URL(route.request().url()).origin===origin) return route.continue();
    run.errors.push(name+': blocked non-local request');
    return route.abort();
  });
  const page = await context.newPage();
  pages.set(page,name);
  page.setDefaultTimeout(10000);
  const error = text=>run.errors.push(name+': '+clean(text).slice(0,400));
  page.on('pageerror',error);
  page.on('console',msg=>{if(msg.type()==='error')error(msg.text());});
  page.on('response',r=>{if(r.status()>=400)error(r.status()+' '+new URL(r.url()).pathname);});
  await page.goto(source.url);
  await page.waitForSelector('#launch:enabled');
  await page.click('#menu .sound');
  await see(page,'#menu .sound',/sound off/i);
  await page.locator('#menu .quality').dblclick({delay:80});
  await see(page,'#menu .quality',/lean/i);
  await page.click(`[data-design="${host?2:24}"]`);
  await page.click('[data-raid="0"]');
  await page.click('[data-count="-1"]');
  await see(page,'#count',/^3 \/ 12$/);
  await page.click(`[data-mode="${host?'host':'join'}"]`);
  await page.fill('#callsign',name);
  await page.fill('#port',String(run.matchPort));
  await page.fill('#code',code);
  if(!host){await page.fill('#address','127.0.0.1');await page.selectOption('#join','0');}
  run.players[name] = {host,quality:await page.innerText('#menu .quality'),sound:await page.innerText('#menu .sound')};
  await page.click('#launch');
  await page.locator('#game:visible, #note.bad:visible').first().waitFor({timeout:65000});
  assert(await page.isVisible('#game'),clean(await page.innerText('#note')));
  await see(page,'#berth',/Captain.*Helm/i);
  await see(page,'#health',new RegExp(name,'i'));
  await see(page,'#ownName',host?/Keelwing/i:/Secondhand Ghost/i);
  return page;
}
async function view(page) {
  return page.evaluate(()=>{
    const read = el=>el?.getClientRects().length ? el.innerText.trim().replace(/\s+/g,' ') : '';
    const fields = 'ownCode ownName berth health radio target dist detail primary secondary sector guide readiness alarm toast log sheet'.split(' ');
    const hud = Object.fromEntries(fields.map(id=>[id,read(document.getElementById(id))]));
    hud.hull = parseInt(read(document.querySelector('#gauges span')));
    hud.tank = parseFloat(read(document.querySelector('#suit span')));
    if(hud.sheet)hud.rows = [...document.querySelectorAll('#choices .row')].map(r=>[r.dataset.key,read(r)]);
    return hud;
  });
}
async function snap(label,...shots) {
  const frame = run.frames[label] = {ms:now()};
  await Promise.all([...pages].map(async ([page,name])=>{
    const hud = frame[name] = await view(page);
    if(shots.includes(page)&&hud.berth) {
      hud.shot = label+'-'+name+'.jpg';
      await page.screenshot({path:join(folder,hud.shot),type:'jpeg',quality:76,timeout:9000});
    }
  }));
  const {Beacon:a,Rook:b} = frame;
  if(!staged || ['options','cooldown','third','board','down','fault'].includes(label))
    console.log(label, a?.readiness, a?.alarm || a?.toast, '|', b?.primary, b?.log, b?.health);
  save();
  return frame;
}
const after = (stamp,ms)=>wait(Math.max(0,stamp+ms-now()));
const stockOf = (p,n)=>see(p,'#readiness',new RegExp(`\\b${n} flares?\\b`,'i'),3000);
const atWatch = p=>see(p,'#berth',/watch|lookout/i);
const ready = p=>see(p,'#readiness',/ready/i,12000);
async function click(page,key) {
  run.events.push([now(),pages.get(page),'click '+key]);
  await row(page,key).click();
  return run.events.at(-1)[0];
}
async function closePanel(page) {
  await page.locator('#tray button[data-key="tab:0"]').click();
  await page.locator('#tray').waitFor({state:'hidden'});
}
async function takeLookout(watch) {
  await key(watch,'k');await see(watch,'#sheet',/gunnery/i);
  const take=watch.locator('#choices button').filter({hasText:/take lookout/i});
  await take.waitFor({state:'visible',timeout:3000});
  assert.equal(await row(watch,'flare').count(),0,'Helm offered a flare before taking lookout');
  await snap('take',watch);
  run.events.push([now(),pages.get(watch),'click Take lookout']);
  await take.click();await atWatch(watch);
  if(!await watch.isVisible('#tray')) await key(watch,'k');
  await row(watch,'flare').waitFor();
  const options=await snap('options',watch);
  // A locked ship may still be protected. Test the offered action instead
  // of treating the guide's static F mark hint as proof of eligibility.
  if(/chart/i.test(options.Beacon.secondary)) {
    await closePanel(watch);await key(watch,'f');
    await see(watch,'#sheet',/chart/i,3000);await snap('chart',watch);
    await closePanel(watch);await key(watch,'k');
  }
  await see(watch,'#secondary',/mark target/i,12000);
  await row(watch,'spot').waitFor();await snap('spotReady',watch);await closePanel(watch);
}
async function prepare(watch,gun) {
  const joined = now();
  await key(watch,'t');await key(gun,'t');
  await see(watch,'#target',/Secondhand Ghost/i);
  await see(gun,'#target',/Keelwing/i);
  await key(watch,'l');
  await see(watch,'#toast',/lookout|watch/i);
  await snap('helm');
  if(staged) await takeLookout(watch);
  else {
    await key(watch,'5');await atWatch(watch);
    await key(watch,'k');await row(watch,'flare').waitFor();
    await snap('options');await closePanel(watch);
  }
  await key(gun,'4');await see(gun,'#primary',/cannon/i);
  // Grace lasts six simulation seconds. The successful PD hit independently
  // checks that grace is over before the paired cannon comparison.
  await after(joined,6600);
  await key(watch,'f');await see(watch,'#log',/marked.*lead assist/i);
  await snap('mark',watch);
  await key(watch,'Space');
  await see(watch,'#detail',/91% hull/i);await see(gun,'#log',/hull breached/i);
  await snap('point');
  await ready(watch);
  await snap('clear');
}
async function deploy(watch,label,remaining,viaPanel=false) {
  const at = viaPanel ? await click(watch,'flare') : await key(watch,'l');
  await stockOf(watch,remaining);
  await see(watch,'#log',/interception field/i);
  await snap(label);
  return at;
}
async function cannon(watch,gun) {
  const first=await deploy(watch,'armed',5);
  await after(first,700);await snap('active',gun);
  run.times.firstShot=(await key(gun,'Space'))-first;
  await see(gun,'#log',/shot deflected/i);
  await snap('intercept',gun);
  // Re-try in the gap between effect expiry and ability rearm, without
  // changing the battery, aim, range, ammunition or target section.
  await key(watch,'k');await see(watch,'#sheet',/gunnery/i);
  await after(first,4000);await snap('expired',gun);
  run.times.retry=(await key(watch,'l'))-first;
  await wait(350);
  const cold=await snap('cooldown',watch);
  assert.equal(flares(cold.Beacon),5,'Early retry spent another charge');
  await ready(gun);
  run.times.control=(await key(gun,'Space'))-first;
  await see(watch,'#log',/hull breached/i);await see(gun,'#detail',/76% hull/i);
  await snap('control',gun);
  if(staged) {
    await row(watch,'flare').waitFor({state:'visible',timeout:4000});
    await snap('rearmed',watch);
  } else await after(first,6500);
  const second=await deploy(watch,'second',4,true);
  run.times.second=second-first;
  await closePanel(watch);
  return second;
}
// Bracket real rearm using key timestamps rather than assuming the interval
// or mistaking the point-defence Ready text for a charge timer.
async function measureRearm(watch,previous,stock=3,label='fourth') {
  run.rearm=[];
  await after(previous,4650);
  while(now()-previous<8000) {
    const at=await key(watch,'l');
    await wait(285);
    const hud=await view(watch);
    run.rearm.push({elapsed:at-previous,stock:flares(hud),toast:hud.toast,log:hud.log});
    if(flares(hud)===stock-1) {
      await snap(label,watch);
      return at;
    }
    assert.equal(flares(hud),stock,'Unexpected flare expenditure during rearm');
  }
  assert.fail('Flare still unavailable after 8 seconds');
}
async function roundsTrial(watch,gun,at) {
  // A retained deflection is not evidence for the next projectile. Require
  // the old log entry to disappear, a fresh shot, and actual ammo spend.
  for(const [weapon,label,left] of [['missile','second',4],['repeater','third',3],['laser','fourth',2]]) {
    await key(gun,'x');await see(gun,'#primary',new RegExp(weapon,'i'));
    await ready(gun);
    if(left===3){await after(at,6500);at=await deploy(watch,label,left);}
    if(left===2)at=await measureRearm(watch,at);
    if(weapon==='laser')await after(at,2900); // late coverage inside the advertised 3.6 s
    const before=await view(gun);
    assert.doesNotMatch(before.log,/shot deflected/i);
    run.times[weapon]=(await key(gun,'Space'))-at;
    await see(gun,'#log',/shot deflected/i,3800);
    const result=await snap(weapon);
    assert(rounds(result.Rook)<rounds(before),weapon+' never left the gun');
  }
  return at;
}
async function exhaust(watch,gun,last) {
  await key(gun,'1');await see(gun,'#berth',/helm/i);await key(gun,'y');
  await after(last,5700);await snap('helm-clear');
  await after(last,6500);
  const fifth=await deploy(watch,'fifth',1);
  await key(watch,'5');
  await watch.locator('#berth').filter({hasText:/bow watch/i}).waitFor({state:'hidden'});
  await atWatch(watch);
  await key(watch,'l');await wait(350);await snap('repeat',watch);
  await key(watch,'1');await see(watch,'#berth',/helm/i);
  await after(fifth,1450);await snap('helm-field',watch);
  await after(fifth,4600);await snap('helm-expired',watch);
  await key(watch,'5');await atWatch(watch);
  await after(fifth,6500);
  const sixth=await deploy(watch,'sixth',0);
  await after(sixth,7300);
  run.times.dry=(await key(watch,'l'))-sixth;
  await wait(400);await snap('dry',watch);
  await key(watch,'1');await see(watch,'#berth',/helm/i);
  // Keep the same crew and damaged hull for the entire natural port lock.
  await after(sixth,29800);
  run.times.barred=(await key(watch,'o'))-sixth;
  await see(watch,'#toast',/combat|closed|lock/i);await snap('barred');
  await after(sixth,33100);
  run.times.dock=(await key(watch,'o'))-sixth;
  await stockOf(watch,6);await snap('docked',watch);
  await key(watch,'o');await see(watch,'#primary',/lance/i);
  await key(watch,'5');await atWatch(watch);
  await deploy(watch,'restocked',5);
}
async function repel(watch,gun,lastField) {
  await key(gun,'k');await click(gun,'area:4');await see(gun,'#sector',/ion drive/i);await closePanel(gun);
  if(!/Keelwing/i.test((await view(gun)).target))await key(gun,'t');
  await see(gun,'#target',/Keelwing/i);
  if(staged) {
    await key(watch,'k');await see(watch,'#sheet',/gunnery/i);
    await row(watch,'spot').waitFor();
  }
  await after(lastField,6600);
  await snap('lance');
  await key(gun,'Space');await see(gun,'#detail',/disabled/i);
  if(parseFloat((await view(gun)).dist)>=64){
    await key(gun,'Enter');
    await gun.waitForFunction(()=>parseFloat(document.querySelector('#dist').innerText)<63);
  }
  await key(gun,'b');
  await see(gun,'#berth',/boarding/i);await see(watch,'#alarm',/hostile aboard/i);
  await see(watch,'#secondary',/sidearm/i);
  await snap('board',watch);
  await key(watch,'f');
  await see(gun,'#health',/191 HP/i,2000);await see(watch,'#readiness',/191 HP/i,2000);
  await snap('sidearm',watch,gun);
  if(staged) await closePanel(watch);
  await ready(watch);await key(watch,'Space');
  await see(gun,'#health',/141 HP/i,2000);await see(watch,'#readiness',/141 HP/i,2000);
  await snap('repel',watch);
  // Hired hands can join this fight. Verify the two manual hits above, not
  // ownership of the final blow. Stop shooting the instant the duel ends.
  for(let i=0;i<4;i++) {
    await ready(watch);
    const hud=await view(watch);
    if(!/repel/i.test(hud.primary) || !/hostile aboard/i.test(hud.alarm))break;
    const before=hp(await view(gun));
    if(!before)break;
    await key(watch,'Space');
    await gun.waitForFunction(old=>parseInt(document.querySelector('#health span').innerText)<old,before,{timeout:2200});
    await snap('duel-'+i);
  }
  await see(gun,'#alarm',/medbay/i,4500);await see(watch,'#secondary',/mark/i);
  await snap('down',gun);
}
async function exercise(watch,gun) {
  await prepare(watch,gun);
  const second=await cannon(watch,gun);
  if(staged) {
    // The packaged regression already covers all round types, exhaustion
    // and resupply. Only repeat the lookout acceptance on this candidate.
    await key(gun,'1');await see(gun,'#berth',/helm/i);await key(gun,'y');
    const third=await measureRearm(watch,second,4,'third');
    return repel(watch,gun,third);
  }
  const fourth=await roundsTrial(watch,gun,second);
  await exhaust(watch,gun,fourth);
  await repel(watch,gun,run.frames.restocked.ms);
}
try {
  stop = historical ? await launchStage(folder,run) : await launch(source,folder,run);
  run.matchPort = await matchPort(source.url);
  browser = await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
    args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-audio-input','--disable-audio-output',
      '--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1',
      '--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows']});
  run.chrome = browser.version();
  const host = await enter('Beacon',true);
  const rival = await enter('Rook',false);
  await see(host,'#radio',/1 LINK/i);
  await exercise(host,rival);
  await key(host,'Escape');await host.click('#leave');
  await Promise.all([...pages.keys()].map(p=>p.waitForSelector('#menu')));
  await host.goto('about:blank');
  run.sights = await compareSights(host,folder);
  run.report = staged ? auditStage(run,folder) : audit(run,folder);
  console.log(run.report,run.times,run.sights);
  run.passed = !strict || !run.report.issues.length;
  if (!run.passed) process.exitCode = 2;
} catch(error) {
  run.errors.push(clean(error.stack));
  console.error(clean(error.stack));
  process.exitCode = 1;
  if(!run.sights)await snap('fault',...pages.keys()).catch(e=>run.errors.push(clean(e)));
} finally {
  try {await browser?.close();} finally {
    try {await stop?.();} finally {
      run.ended=new Date().toISOString();
      save();
      rmSync(temp,{recursive:true,force:true,maxRetries:4});
    }
  }
}