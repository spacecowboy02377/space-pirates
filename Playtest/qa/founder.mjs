// node Playtest/qa/founder.mjs — two private Free sail crews on the frozen Stage-J player.
// Only keyboard, wheel and visible controls steer the game; the recorder is receive-only.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createHash,randomUUID} from 'node:crypto';
import {once} from 'node:events';
import {mkdirSync,mkdtempSync,readFileSync,writeFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {join,resolve} from 'node:path';
import {setTimeout as delay} from 'node:timers/promises';
import {air,crews,payment,root,split,stageJ,verify} from '../../Tests/Founder/verify.mjs';

const stage=resolve(root,'../Builds/Stage-J'),exe=join(stage,'SolarCutthroats.exe');
const origin='http://127.0.0.1:39454',code=randomUUID();
const hash=file=>createHash('sha256').update(readFileSync(join(stage,file))).digest('hex');
const hashes=Object.fromEntries(Object.keys(stageJ).map(f=>[f,hash(f)]));
assert.deepEqual(hashes,stageJ,'Frozen Stage-J player or site changed');
mkdirSync(root,{recursive:true});
const folder=mkdtempSync(join(root,'run-'+new Date().toISOString().replace(/[:.]/g,'-')+'-'));
const saves=join(folder,'saves');mkdirSync(saves);
console.log(folder);
const started=performance.now(),ms=()=>Math.round(performance.now()-started);
const run={origin,exe,hashes,saves,started:new Date().toISOString(),viewport:{width:1152,height:720},
  inputs:[],views:{},trace:{},settings:{},photos:[],errors:[],result:'FAIL'};
const save=()=>writeFileSync(join(folder,'match.json'),JSON.stringify(run,null,2)+'\n');
const pages={};let browser,flight,exit;
async function available(port){
  const s=createServer().listen(port,'127.0.0.1');await once(s,'listening');
  const result=s.address().port;await new Promise(done=>s.close(done));return result;
}
async function start(){
  await available(39454);
  run.matchPort=await available(0);
  const args=['--no-browser','--port','39454','--saves',saves];
  flight=spawn(exe,args,{windowsHide:true,cwd:folder,stdio:['ignore','pipe','pipe']});
  run.pid=flight.pid;run.args=args;
  exit=new Promise(done=>{
    flight.once('exit',(status,signal)=>{run.exit={status,signal};done();});
    flight.once('error',e=>{run.errors.push(e.message);done();});
  });
  // Do not attach to anything already running, even if the port was claimed after our probe.
  let output='';
  await new Promise((done,fail)=>{
    const timer=setTimeout(()=>fail(Error('No Stage-J banner: '+output)),25000);
    const collect=b=>{output=(output+b).slice(-1600);if(output.includes('SOLAR CUTTHROATS   /   '+origin)){clearTimeout(timer);done();}};
    flight.stdout.on('data',collect);flight.stderr.on('data',collect);
    exit.then(()=>{clearTimeout(timer);fail(Error('Own player exited: '+output));});
  });
  process.env.TEMP=process.env.TMP=process.env.TMPDIR=folder;
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,args:[
    '--mute-audio','--disable-audio-output','--disable-audio-input','--disable-background-networking',
    '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--enable-webgl','--ignore-gpu-blocklist',
    '--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows']});
  run.browser=browser.version();
}
async function close(){
  try{await browser?.close();}finally{
    if(flight?.pid&&!run.exit)flight.kill(); // Only this direct child, by handle.
    await exit;run.closed=Boolean(run.exit);
  }
}
// Deduplicate repeated signal history. Keep just each client's own ship readings, at
// transitions, near zero, and about once per second otherwise. No outgoing packets.
function observe(page,who){
  const seen=new Set(),trace=run.trace[who]={events:[],samples:[]};let previous='';
  page.on('websocket',socket=>{
    if(socket.url()!==origin.replace('http','ws')+'/flight'){run.errors.push('Unexpected socket');return;}
    socket.on('framereceived',({payload})=>{
      if(typeof payload!=='string')return;
      const {world:w,id,ui}=JSON.parse(payload);if(!w||!ui)return;
      const s=w.ships.find(x=>x.id===ui.ship);if(!s)return;
      for(const e of w.events)if(!seen.has(e.id)){
        seen.add(e.id);const {id,frame,ship,kind,text,who}=e;trace.events.push({id,frame,ship,kind,text,who});
      }
      const holes=w.holes.filter(b=>b.ship===s.id).map(b=>({id:b.id,zone:b.zone,open:b.open,loss:b.loss,worker:b.worker,done:b.done}));
      const state={ship:s.id,mode:s.mode,hull:s.hull,leaks:ui.leaks,holes,manual:s.hold,claims:s.claims,cargo:s.cargo+s.gold,ammo:s.ammo,
        crew:w.people.filter(p=>p.ship===s.id).map(p=>[p.id,p.rank,p.hp]),player:id};
      const signature=JSON.stringify(state),last=trace.samples.at(-1);
      if(signature!==previous||w.frame-last.frame>=30||w.frame>last.frame&&s.mode<=1&&(s.air<1||(s.pressure<1&&s.pressure>0)||s.pressure===0&&last.pressure>0)){
        trace.samples.push({ms:ms(),frame:w.frame,air:s.air,pressure:s.pressure,grace:s.protection,...state});previous=signature;
      }
    });
  });
}
async function launch(who,name,design){
  const p=pages[who]=await browser.newPage({viewport:run.viewport,permissions:[],serviceWorkers:'block'});
  p.setDefaultTimeout(12000);
  p.on('pageerror',e=>run.errors.push(`${who}: ${e.message}`));
  p.on('console',m=>{if(m.type()==='error')run.errors.push(`${who}: ${m.text().slice(0,300)}`);});
  p.on('response',r=>{if(r.status()>=400)run.errors.push(`${who}: ${r.status()} ${r.url()}`);});
  await p.route('**/*',r=>new URL(r.request().url()).origin===origin?r.continue():r.abort());
  observe(p,who);await p.goto(origin);await p.waitForSelector('#launch:enabled');
  await p.click('#menu .sound');await p.locator('#menu .quality').dblclick({delay:120});
  await p.click(`[data-design="${design}"]`);await p.click('[data-raid="0"]');await p.click('[data-count="-1"]');
  const settings=run.settings[who]={name,design,crew:await p.innerText('#count'),quality:await p.innerText('#menu .quality'),sound:await p.innerText('#menu .sound')};
  assert.match(settings.quality,/Lean/i);assert.match(settings.sound,/Sound off/i);assert.match(settings.crew,/3 \/ 12/);
  await p.click(`[data-mode="${who==='host'?'host':'join'}"]`);
  await p.fill('#callsign',name);await p.fill('#port',String(run.matchPort));await p.fill('#code',code);
  if(who==='rival'){await p.fill('#address','127.0.0.1');await p.selectOption('#join','0');}
  await p.click('#launch');await p.locator('#game:visible, #note.bad:visible').first().waitFor({timeout:65000});
  assert(await p.isVisible('#game'),await p.innerText('#note'));
  await wait(who,'helm',h=>/Captain.*Helm/i.test(h.berth)&&h.hull===100);
  await key(who,'h');await click(who,'assist');await wait(who,'manual repairs',h=>/standby/i.test(h.choices));
}
async function key(who,key){
  const page=pages[who];assert(!/^v$/i.test(key));await page.bringToFront();
  run.inputs.push({ms:ms(),who,key});await page.keyboard.press(key);
}
async function click(who,cmd){
  const p=pages[who];await p.bringToFront();
  run.inputs.push({ms:ms(),who,click:cmd});await p.locator(`#hud button[data-key="${cmd}"]:visible`).click();
}
async function hud(who){
  const h=await pages[who].evaluate(()=>{
    const read=q=>{const e=document.querySelector(q);return e?.getClientRects().length?e.innerText.trim().replace(/\s+/g,' '):'';};
    const gauge=n=>read(`#gauges .scale:nth-child(${n}) span`);
    const [,air,kPa]=gauge(2).match(/(\d+)%\s*\/\s*(\d+) kPa/i)||[];
    const v={hull:parseInt(gauge(1)),air:+air,kPa:+kPa,rescue:read('#loss button'),disabled:document.querySelector('#loss button').disabled,meter:read('#meterText')};
    for(const k of ['ownName','ownCode','radio','berth','wallet','health','readiness','target','detail','dist','alarm','advice','log','toast','loss','sheet','choices','primary','sector','speeds'])v[k]=read('#'+k);
    return v;
  });
  return {ms:ms(),...h};
}
async function wait(who,label,test,timeout=9000){
  const end=performance.now()+timeout;let h;
  do{
    h=await hud(who);if(test(h))return h;
    await delay(timeout>25000?170:55);
  }while(performance.now()<end);
  assert.fail(`${who} waiting for ${label}: ${JSON.stringify(h)}`);
}
async function snap(tag,photos=crews){
  const view=run.views[tag]={};
  await Promise.all(crews.map(async who=>{
    const p=pages[who];if(!p||!await p.isVisible('#game'))return;
    view[who]=await hud(who);
    if(photos.includes(who)){
      const file=`${tag}-${who}.png`;await p.screenshot({path:join(folder,file),timeout:12000});run.photos.push(file);
    }
  }));
  console.log(ms(),tag,...crews.map(who=>{const h=view[who];return h?`${who}: ${h.hull}/${h.air}/${h.kPa} ${h.wallet} ${h.rescue||h.alarm}`:'-';}));save();return view;
}
async function log(tag){
  for(const who of crews){
    await key(who,'F1');await click(who,'tab:8');await wait(who,'log',h=>/Ships lost/i.test(h.choices));
  }
  if(tag.endsWith('receipt'))await snap(tag+'-top',[tag.startsWith('first')?'rival':'host']);
  for(const who of crews){
    const p=pages[who],box=await p.locator('#choices').boundingBox();
    await p.mouse.move(box.x+box.width/2,box.y+box.height/2);await p.mouse.wheel(0,800);run.inputs.push({ms:ms(),who,wheel:800});
  }
  await snap(tag);
  for(const who of crews){await click(who,'tab:0');await wait(who,'log closed',h=>!h.sheet);}
}
async function gun(who,target){
  const name=(await hud(target)).ownName;
  await key(who,'t');await wait(who,'rival lock',h=>h.target===name&&/100% hull/i.test(h.detail));
  await key(who,'4');await wait(who,'unprotected gun solution',h=>/Port 1|Starboard 1/i.test(h.berth)&&/Cannon/i.test(h.primary)&&/Hull/i.test(h.sector)&&/Wind.*Lead/i.test(h.advice),17000);
}
async function shoot(who,other,hull){
  const before=await wait(who,'reload',h=>/^Ready/i.test(h.readiness));
  const rounds=parseInt(before.readiness.match(/(\d+) rounds/i)[1]);
  await key(who,'Space');
  await Promise.all([wait(who,'cannon fired',h=>h.readiness.toLowerCase().includes(`${rounds-1} rounds`)&&/Hull hit/i.test(h.log)&&(!hull||h.detail.includes(`${hull}%`))),
    wait(other,`impact to ${hull}`,h=>h.hull===hull)]);
}
async function rescue(tag,loser,winner){
  await Promise.all([wait(loser,'rescue countdown',h=>h.disabled&&h.rescue),wait(winner,'salvage',h=>/Salvaged/i.test(h.log))]);
  const view=await snap(tag+'-loss');
  await wait(loser,'enabled relaunch',h=>!h.disabled&&/^Relaunch$/i.test(h.rescue));
  await snap(tag+'-ready',[loser]);await click(loser,'relaunch');
  await wait(loser,'recommission',h=>!h.loss&&h.ownCode!==view[loser].ownCode&&h.hull===100&&/relaunched/i.test(h.log));
  await key(winner,'1');await wait(winner,'return to helm',h=>/helm/i.test(h.berth));
  await snap(tag+'-back');await log(tag+'-log');
}
async function splitTrial(){
  await snap('start');for(const who of crews)await key(who,'h');
  await gun('host','rival');await shoot('host','rival',76);await snap('split-hit1');
  // Leave the first cannon's 24 structural loss in place, but actually seal its air leak.
  await key('rival','2');await wait('rival','cabin',h=>/lower deck/i.test(h.berth));await key('rival','r');
  await wait('rival','placement',h=>/deploying tool/i.test(h.meter));await snap('split-place',[]);
  await wait('rival','nanites',h=>/hands free/i.test(h.meter));await snap('split-robot',['rival']);
  await key('rival','1');await wait('rival','cabin seal',h=>/Hull sealed/i.test(h.log),21000);
  await snap('split-sealed',['rival']);await key('rival','h');
  await wait('rival','pressure restored',h=>h.kPa===100&&/Outer skin/i.test(h.choices));
  await snap('split-recovered',['rival']);await key('rival','h');
  for(const [i,hull] of [52,28,4].entries()){
    await shoot('host','rival',hull);await snap(`split-hit${i+2}`,hull===4?crews:[]);
  }
  await shoot('host','rival',0);await rescue('split','rival','host');
  console.log('Split',split(run));
}
async function airTrial(){
  // A fresh rival at the helm returns fire. One cannon only, no dock or job until relaunch.
  await gun('rival','host');await shoot('rival','host',76);await snap('air-hit');
  await key('host','h');await wait('host','one unattended hole',h=>/Hull.*24.*air leak/i.test(h.choices));
  await snap('air-hole',['host']);await key('host','h');
  await key('rival','1');await wait('rival','helm',h=>/helm/i.test(h.berth));
  await wait('host','cabin vacuum',h=>h.kPa===0||h.loss,78000);await snap('air-zero');
  await wait('host','seal can no longer finish',h=>/too late/i.test(h.advice)||h.loss,50000);
  await snap('air-late',['host']);
  await wait('host','last second',h=>/Reserve <1s/i.test(h.advice)||h.loss,25000);
  await snap('air-edge',['host']);await rescue('air','host','rival');
  console.log('Air',air(run));
}
async function settle(tag){
  // Neither ship has left its berth. A long leak outlasts the combat lockout.
  for(const who of crews){await key(who,'o');await wait(who,'Anchorage',h=>/serviced/i.test(h.alarm));}
  await snap(tag+'-dock');
  for(const who of crews){await key(who,'o');await wait(who,'cast off',h=>!h.alarm&&/Clear of Anchorage/i.test(h.log));}
  await snap(tag+'-cast',[]);await log(tag+'-receipt');
}
async function lastTrial(){
  // Seal one of two actual wounds: a remaining leak still kills a ship, even after the robot succeeds.
  await gun('host','rival');await shoot('host','rival',76);await shoot('host','rival',52);
  await key('rival','h');await wait('rival','two open wounds',h=>/2 air leaks/i.test(h.alarm)&&/standby/i.test(h.choices));
  await snap('last-two');await key('rival','h');await key('rival','2');
  await wait('rival','cabin',h=>/lower deck/i.test(h.berth));await key('rival','r');
  await wait('rival','first robot',h=>/hands free/i.test(h.meter));await key('rival','1');await key('rival','h');
  await wait('rival','one hole still open',h=>/Hull sealed/i.test(h.log)&&/1 air leak/i.test(h.alarm)&&/Outer skin/i.test(h.choices),21000);
  await snap('last-one',['rival']);await key('rival','h');await key('host','1');
  await wait('rival','vacuum with one hole',h=>h.kPa===0,39000);await snap('last-zero',['rival']);
  await wait('rival','last reserve lost',h=>h.loss,70000);await rescue('last','rival','host');
}
async function returnToPlay(){
  for(const who of crews){
    const p=pages[who];await p.bringToFront();run.inputs.push({ms:ms(),who,down:'w'});await p.keyboard.down('w');
    try{await wait(who,'helm moving',h=>Number(h.speeds.match(/([\d.]+) m\/s/i)?.[1])>=2);}
    finally{run.inputs.push({ms:ms(),who,up:'w'});await p.keyboard.up('w');}
  }
  await snap('underway');for(const who of crews)await key(who,'c');
}
try{
  await start();await launch('host','Argo',2);await launch('rival','Dusk',24);
  await wait('host','private link',h=>/1 LINK/i.test(h.radio));
  await splitTrial();
  await airTrial();
  await settle('first');payment(run);
  await lastTrial();await settle('final');await returnToPlay();
  await key('host','Escape');await pages.host.click('#leave');
  await Promise.all(crews.map(who=>pages[who].waitForSelector('#menu')));run.menus=true;
}catch(e){
  run.failure=String(e.stack||e).replaceAll(code,'[private]');console.error(run.failure);
  await snap('fault').catch(e=>run.errors.push(e.message));process.exitCode=1;
}finally{
  await close();run.elapsedMs=ms();save();
  if(!run.failure){run.summary=verify(run,folder);run.result='PASS';save();}
  console.log(run.result,run.summary||run.errors,'own child closed:',run.closed);
}
