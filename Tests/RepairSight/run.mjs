// Stock Stage-P, Solo Raid. One loopback UI server. Host match is intentionally
// NOT used: its separate direct listener would bind a wildcard address.
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { once } from 'node:events';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { resolve } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';
import assert from 'node:assert/strict';

const root=fileURLToPath(new URL('../../',import.meta.url));
const evidence=resolve(root,'Evidence/RepairSight');
const stage=resolve(root,'Evidence/Builds/Stage-P');
const port=39491, ip='127.0.0.1', origin=`http://${ip}:${port}`;
const viewport={width:1366,height:768};
const wing=process.argv[2]==='wing';
assert(!process.argv[2]||wing,'Usage: node Tests/RepairSight/run.mjs [wing]');
const digest=file=>createHash('sha256').update(readFileSync(resolve(stage,file))).digest('hex');
const bundle=digest('Flight/flight.js');
assert.equal(bundle,JSON.parse(readFileSync(resolve(stage,'flight-build.json'),'utf8'))['flight.js']);
const run={source:'Stage-P',dll:digest('SolarCutthroats.dll'),bundle,origin,viewport,mode:'Solo Raid',
  started:new Date().toISOString(),errors:[],events:[],released:false,finished:false};
async function assertAvailable(){
  const probe=createServer();probe.listen(port,ip);await once(probe,'listening');
  await new Promise(ok=>probe.close(ok));
}
await assertAvailable();
mkdirSync(evidence,{recursive:true});
const folder=mkdtempSync(resolve(evidence,wing?'wing-':'raid-'));
const tmp=mkdtempSync(resolve(folder,'disposable-'));
const saves=resolve(tmp,'saves');mkdirSync(saves);run.saves=saves;
Object.assign(process.env,{TMP:tmp,TEMP:tmp,TMPDIR:tmp,DOTNET_CLI_HOME:tmp,DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_NOLOGO:'1'});
const {chromium}=await import('../../Playtest/node_modules/playwright-core/index.mjs');
let server,browser,page;
const save=()=>writeFileSync(resolve(folder,'run.json'),JSON.stringify(run,null,2)+'\n');
const start=performance.now();
function record(event){run.events.push({ms:Math.round(performance.now()-start),...event});}
async function boot(){
  server=spawn('dotnet',[resolve(stage,'SolarCutthroats.dll'),'--site',resolve(stage,'Flight'),'--no-browser','--port',String(port),'--saves',saves],
    {cwd:tmp,windowsHide:true,stdio:['ignore','pipe','inherit']});
  run.child=server.pid;
  await new Promise((ok,fail)=>{
    const timeout=setTimeout(()=>fail(Error('Missing local server banner')),16000);
    let banner='';
    server.once('error',e=>{clearTimeout(timeout);fail(e)});
    server.once('exit',code=>{clearTimeout(timeout);fail(Error(`Child exit ${code}: ${banner}`))});
    server.stdout.on('data',d=>{banner+=d;if(banner.includes('SOLAR CUTTHROATS   /   '+origin)){clearTimeout(timeout);ok()}});
  });
  console.log(folder,'Stage-P',server.pid,origin);
  browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-sync',
      '--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows',
      '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']});
  run.browser=browser.version();
  page=await browser.newPage({viewport,permissions:[],serviceWorkers:'block'});
  page.setDefaultTimeout(6500);
  page.on('pageerror',e=>run.errors.push(e.message));
  page.on('console',m=>{if(m.type()==='error')run.errors.push(m.text().slice(0,300))});
  page.on('request',r=>{if(/^https?:/.test(r.url())&&new URL(r.url()).origin!==origin)run.errors.push('Unexpected origin '+r.url())});
  await page.goto(origin);await page.waitForSelector('#launch:enabled');
  run.design=wing?2:5;
  await page.click('[data-mode="solo"]');await page.click('[data-raid="1"]');await page.click(`[data-design="${run.design}"]`);
  await page.fill('#callsign','Spar');await page.click('#menu .sound');
  run.graphics=await page.innerText('#menu .quality');assert.match(run.graphics,/High/i);
  assert.match(await page.innerText('#count'),/^4 \/ 12$/);assert.match(await page.innerText('#menu .sound'),/off/i);
  await page.click('#launch');await page.waitForSelector('#game:visible,#note.bad:visible',{timeout:60000});
  assert(await page.isVisible('#game'),await page.innerText('#note'));
  await until('berth',/helm/i);assert.match(await page.innerText('#radio'),/solo/i);
  await key('h');await page.click('#choices button[data-key="assist"]');await until('choices',/standby/i);
  await key('h');
  if(wing)await walk('e',6000);
  await key('2');await until('berth',/lower deck/i);
}
async function key(name){record({key:name});await page.keyboard.press(name)}
async function walk(keys,ms){
  record({walk:keys,duration:ms});
  try {for(const k of keys)await page.keyboard.down(k);await delay(ms)}
  finally {for(const k of keys)await page.keyboard.up(k)}
}
async function until(id,re,timeout=5500){
  await page.locator('#'+id).filter({hasText:re}).first().waitFor({timeout});
}
// HUD and the already rendered scope bitmap only. No packets, bundle injection,
// test API, game-state access, clock changes, movement or damage shortcuts.
async function read(){return page.evaluate(()=>{
  const text=id=>{const el=document.querySelector('#'+id);return el?.getClientRects().length?el.innerText.replace(/\s+/g,' ').trim():''};
  const fields=Object.fromEntries(['berth','alarm','advice','guide','log','gauges','suit','health','radio','meterText','toast','choices'].map(id=>[id,text(id)]));
  const scope=document.querySelector('#scope');
  const rgba=scope.getContext('2d').getImageData(0,0,scope.width,scope.height).data;
  // Exact orange glyph pixels of unassigned world-space tags. Count separately
  // from orange particles, mesh lighting or log text, which are on other layers.
  let count=0,x0=Infinity,x1=0,y0=Infinity,y1=0;
  for(let i=0;i<rgba.length;i+=4){
    if(rgba[i+3]!==255||rgba[i]!==255||rgba[i+1]!==173||rgba[i+2]!==120)continue;
    const x=i/4%scope.width,y=Math.floor(i/4/scope.width);
    x0=Math.min(x,x0);x1=Math.max(x,x1);y0=Math.min(y,y0);y1=Math.max(y,y1);count++;
  }
  const rect=id=>{const {x,y,width,height}=document.querySelector('#'+id).getBoundingClientRect();return [x,y,width,height].map(Math.round)};
  return {...fields,alarmBox:rect('alarm'),adviceBox:rect('advice'),scopeOrange:{count,box:count?[x0,y0,x1,y1]:null}};
})}
async function shot(name,settle=165){
  if(settle)await delay(settle);
  const hud=await read();const file=name+'.jpg';
  await page.screenshot({path:resolve(folder,file),type:'jpeg',quality:94,timeout:5500});
  record({file,...hud});save();
  console.log(name,hud.berth,'|',hud.advice,'|',hud.guide,'|',hud.meterText,'|',hud.scopeOrange.count);
  return hud;
}
async function place(zone,label){
  await until('guide',new RegExp(`E\\s+Patch ${zone}`,'i'),1400);
  await shot(label+'-reach');await key('e');
  await until('meterText',/deploying tool/i,1500);await until('log',new RegExp('Deploying nanite tool.*'+zone,'i'));
  await shot(label+'-engage',320);
  await until('meterText',/hands free/i,5000);await shot(label+'-free',170);
}
async function play(){
  await until('log',/hull breached/i,33000);
  await shot('01-cabin-entry');await walk('d',485);await place('Hull','02-inner');
  await walk('a',460);await shot('03-step-back');
  await until('log',/keel breached/i,11000);await shot('04-cabin-keel');
  await key('6');await until('berth',/keel EVA/i);await shot('05-keel-entry');
  await walk('a',310);await shot('06-keel-after-A');
  await walk('d',860);await walk('w',325);await place('Keel','07-keel');
  await key('2');await until('berth',/lower deck/i);await shot('08-refill');
  await until('log',/hull sealed/i,12500);await shot('09-membrane',340);
  await key('h');await until('choices',/Outer skin/i);await shot('10-docket');await key('h');
  await until('guide',/climb to deck/i);await key('e');await until('berth',/top deck/i);await shot('11-outer-entry');
  await walk('d',455);await place('Hull','12-outer');
  await walk('a',460);await until('guide',/close airlock/i);await shot('13-airlock');await key('e');await until('berth',/lower deck/i);
  await until('log',/keel breached/i,9000);await shot('14-second-keel');
  await key('6');await until('berth',/keel EVA/i);await shot('15-far-landing');
  await walk('a',440);await walk('w',1280);await shot('16-halfway');await walk('w',1280);
  await place('Keel','17-far');await walk('s',530);await shot('18-far-back');
  await key('2');await until('berth',/lower deck/i);await until('log',/Bow breached/i,8500);
  await shot('19-cabin-blind');await key('h');await until('choices',/bow/i);await shot('20-queue');await key('h');
  await key('r');await until('advice',/approach bow/i,1700);await shot('21-routed',260);await shot('22-closing',800);
  await until('meterText',/deploying tool/i);await shot('23-twin-engage');
  await until('meterText',/hands free/i);await shot('24-twin-free');
  await key('h');await until('choices',/Filling/i);await shot('25-status');await key('h');
  await walk('a',310);await until('guide',/patch Bow/i,1100);await shot('26-next-bow');await key('e');
  await until('meterText',/deploying tool/i);await shot('27-two-bows');
  await until('meterText',/hands free/i);await shot('28-two-robots');
  await until('log',/Keel restored/i,7000);await key('h');await until('choices',/standby/i);await shot('29-restored');
  assert.deepEqual(run.errors,[]);run.finished=true;
}
async function queue(label){
  await key('h');await until('choices',/standby/i);
  await page.locator('#choices').hover();await page.mouse.wheel(0,940);record({wheel:940});
  await shot(label,200);await key('h');await page.locator('#tray').waitFor({state:'hidden'});await page.mouse.move(705,360);
}
async function underside(){
  await key('6');await until('berth',/keel EVA/i);await walk('a',740);await walk('w',1470);
}
async function regainSocket(){
  // Do not guess the return distance from elapsed time: use the walk-up prompt.
  const start=performance.now();await page.keyboard.down('w');
  try {
    await page.waitForFunction(()=>/E\s+Patch Fore curtain/i.test(document.querySelector('#guide').innerText),null,{timeout:3300});
    await delay(95);
  } finally {await page.keyboard.up('w');record({walk:'w',duration:Math.round(performance.now()-start),until:'E Patch Fore curtain'})}
}
async function lowerWing(){
  // Two near-coincident Keel −6 hits, then Stern and two Fore curtain −16 hits.
  // The first fore tear is on the lower port cloth, not on the deck winch.
  await until('alarm',/2 air leaks/i,33000);await key('6');await until('berth',/Keel EVA/i);
  await shot('w01-pair');await queue('w02-pair-panel');await walk('d',430);
  await delay(155);
  if(!/E\s+Patch Keel/i.test(await page.innerText('#guide')))await walk('d',315);
  await place('Keel','w03-first');await place('Keel','w04-second');
  await key('2');await until('berth',/lower deck/i);await shot('w05-below');
  await underside();
  await shot('w06-before',540);await until('log',/ForeSail damaged/i,15000);
  await shot('w07-lower-tear');await key('3');await until('berth',/top deck/i);await shot('w08-landing');
  await walk('a',795); // Port rail, then follow it forward until E is offered.
  await regainSocket();
  await shot('w09-fore-reach');await key('r');
  await until('alarm',/routing/i,1500);const route=await shot('w10-route',300);
  assert.match(route.advice,/Approach (Stern|Hull)/i);
  await regainSocket();
  await queue('w11-fore-panel');await place('(?:ForeSail|Fore curtain)','w12-fore');
  await queue('w13-fore-working');await underside();await shot('w14-under-wing');
  await key('1');await until('berth',/Helm/i);
  await page.mouse.move(680,432);await page.mouse.down({button:'right'});
  await page.mouse.move(590,43,{steps:5});await page.mouse.up({button:'right'});
  await page.mouse.move(680,413);await page.mouse.wheel(0,-530);record({helmDrag:[-90,-389],wheel:-530});
  await shot('w15-at-tear',400);
  await key('F2');await shot('w15-clear');await key('F2');
  await key('2');await until('berth',/lower deck/i);await key('r');await until('alarm',/routing/i);
  await shot('w16-stern',260);await until('meterText',/deploying tool/i);await until('meterText',/hands free/i);
  await key('1');await until('berth',/Helm/i);await shot('w17-still-working',420);
  await until('log',/ForeSail restored/i,13500);await shot('w18-restored');await queue('w19-after');
  assert.deepEqual(run.errors,[]);run.finished=true;
}
try {await boot();await (wing?lowerWing():play())}
catch(e){console.error(e);run.errors.push(String(e));process.exitCode=1;
  if(page&&!page.isClosed())await shot('fault',0).catch(e=>console.error(e.message));
} finally {
  try {
    if(page&&!page.isClosed()&&await page.isVisible('#game')){
      await key('Escape');await page.click('#leave',{timeout:2500});await page.waitForSelector('#menu:visible',{timeout:3000});run.left=true;
    }
  } finally {
    try {await browser?.close()} finally {
      if(server?.pid&&server.exitCode===null&&server.signalCode===null){const exited=once(server,'exit');server.kill();await exited}
      await assertAvailable();run.released=true;
      rmSync(tmp,{recursive:true,force:true,maxRetries:5,retryDelay:250});run.removedDisposable=true;save();
      console.log('Closed private browser & child, port released, removed unique saves:',run.released,'completed',run.finished);
    }
  }
}
