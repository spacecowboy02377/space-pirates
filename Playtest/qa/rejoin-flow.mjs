// node Playtest/qa/rejoin-flow.mjs — only the frozen Stage-J player, never an existing URL.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createHash} from 'node:crypto';
import {EventEmitter, once} from 'node:events';
import {existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, realpathSync, writeFileSync} from 'node:fs';
import {join, resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {root, origin, frozen, ledger, verify} from '../../Tests/RejoinFlow/verify.mjs';

const stage = fileURLToPath(new URL('../../Evidence/Builds/Stage-J/',import.meta.url));
const exe = join(stage,'SolarCutthroats.exe');
const chrome = process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
assert.equal(process.argv.length,2,'No URL, build or save overrides');
assert.equal(realpathSync(stage),resolve('D:/space pirates/Evidence/Builds/Stage-J'));
assert(existsSync(chrome),'Need installed Chrome or GAME_BROWSER');
const sha = data=>createHash('sha256').update(data).digest('hex');
const hashes = Object.fromEntries(Object.keys(frozen).map(file=>[file,sha(readFileSync(join(stage,file)))]));
assert.deepEqual(hashes,frozen,'Stage-J changed');
mkdirSync(root,{recursive:true});
assert.equal(realpathSync(root),resolve('D:/space pirates/Evidence/RejoinFlow'));
const started=new Date().toISOString(), saves=mkdtempSync(join(root,`run-${started.replace(/[:.]/g,'-')}-`));
const proof=join(saves,'proof');
console.log('Evidence:',proof);
const run={started,saves,exe,hashes,viewport:{width:1366,height:768},players:[],links:[],shots:{},actions:{},
  errors:[],transport:[],served:[],browserClosed:false,result:'FAIL'};
const clock=performance.now(), ms=()=>Math.round(performance.now()-clock);
const mark=name=>{run.actions[name]=ms();};
const flush=()=>writeFileSync(join(proof,'report.json'),JSON.stringify(run,null,2)+'\n');
let player, browser, page, cdp;

async function boot(){
  assert(!player);
  const args=['--no-browser','--port','39456','--saves',saves];
  const child=spawn(exe,args,{cwd:saves,stdio:['ignore','pipe','pipe'],windowsHide:true});
  const info={pid:child.pid,args,output:''}; run.players.push(info);
  const closed=new Promise(done=>child.once('close',(status,signal)=>{
    Object.assign(info,{exit:ms(),status,signal}); done();
  }));
  player={child,info,closed};
  // Trust only the exact post-bind banner of this child, not a successful HTTP probe.
  await new Promise((ok,fail)=>{
    const timer=setTimeout(()=>fail(Error('Stage-J bind timed out: '+info.output)),20000);
    child.on('error',e=>{clearTimeout(timer);fail(e);});
    child.stderr.on('data',b=>{info.output=(info.output+b).slice(-2000);});
    child.stdout.on('data',b=>{
      info.output=(info.output+b).slice(-2000);
      const banner='SOLAR CUTTHROATS   /   '+origin;
      if(!info.banner && info.output.split(/\r?\n/).includes(banner)){
        clearTimeout(timer); Object.assign(info,{banner,ready:ms()}); ok();
      }
    });
    closed.then(()=>{clearTimeout(timer);fail(Error('Stage-J exited before binding: '+info.output));});
  });
  console.log('Bound:',info.pid,info.banner);
}
async function stop(){
  if(!player)return;
  const {child,info,closed}=player;
  if(child.pid && child.exitCode===null && child.signalCode===null){
    info.kill=ms(); assert(child.kill('SIGKILL'),'Could not stop our child');
  }
  await closed; player=null;
}
process.on('exit',()=>{if(player?.child.pid && player.child.exitCode===null && !player.child.killed)player.child.kill('SIGKILL');});

// Passive Playwright events only. No WebSocket wrapper, script injection, HTTP replay or game commands.
const wire=new EventEmitter();
const latest=()=>run.links.at(-1);
async function untilWire(test){
  const signal=AbortSignal.timeout(10000);
  while(!test(latest()))await once(wire,'frame',{signal});
}
function observe(ws){
  const link={url:ws.url(),open:ms(),sent:[],idle:[],frames:0,neutral:[]}; run.links.push(link);
  ws.on('close',()=>{link.close=ms();});
  ws.on('socketerror',error=>run.transport.push({at:ms(),error}));
  ws.on('framesent',({payload})=>{
    if(typeof payload!=='string'){run.errors.push('Unexpected binary output');return;}
    link.sent.push({at:ms(),...JSON.parse(payload)});
  });
  ws.on('framereceived',({payload})=>{
    if(typeof payload!=='string'){run.errors.push('Unexpected binary input');return;}
    const {id,world,ui,online,paused,status}=JSON.parse(payload), at=ms();
    if(status)run.errors.push(status);
    if(!world){link.idle.push({at,empty:world===null && ui===null && id===0 && !paused && !online});}
    else {
      const h=world.people.find(v=>v.id===id), s=world.ships.find(v=>v.id===h.ship);
      const {credits,kit,blade,gun,contract,name,progress}=h;
      const {design,plates,rig,level,crawl,p,f,nav,docked,cargo,gold,throttle,yaw,pitch}=s;
      const state={at,frame:world.frame,online,paused,name,room:ui.room,tab:ui.tab,tankMax:ui.tankMax,speed:ui.speed,
        bank:{credits,kit,blade,gun,contract,design,plates,rig,level,crawl},progress,p,f,nav,docked,cargo,gold,throttle,yaw,pitch};
      link.frames++; link.first??=state; link.last=state;
      if(run.links.length===2 && !run.actions.release)link.neutral.push(state);
    }
    wire.emit('frame');
  });
}
async function openBrowser(){
  // Keep even Playwright's temporary profile in this disposable run.
  process.env.TMP=process.env.TEMP=process.env.TMPDIR=proof;
  const {chromium}=await import('playwright-core');
  browser=await chromium.launch({executablePath:chrome,headless:true,args:[
    '--mute-audio','--disable-audio-input','--disable-audio-output','--use-fake-device-for-media-stream',
    '--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1',
    '--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding'
  ]});
  run.browser=browser.version();
  page=await browser.newPage({viewport:run.viewport,serviceWorkers:'block',permissions:[]});
  page.setDefaultTimeout(10000);
  cdp=await page.context().newCDPSession(page);
  page.on('websocket',observe);
  page.on('pageerror',e=>run.errors.push(e.stack||String(e)));
  page.on('console',m=>{if(m.type()==='error')run.errors.push(m.text().slice(0,350));});
  page.on('request',r=>{if(/^https?:/.test(r.url()) && !r.url().startsWith(origin+'/'))run.errors.push(r.url());});
  page.on('requestfailed',r=>run.transport.push({at:ms(),url:r.url(),error:r.failure()?.errorText}));
  page.on('response',async r=>{
    if(!r.ok() && r.status()!==304)run.errors.push(r.status()+' '+r.url());
    if(r.url()===origin+'/flight.js'){
      try {run.served.push({at:ms(),status:r.status(),sha256:sha(await r.body())});}
      catch(err){run.errors.push(String(err));}
    }
  });
  await page.goto(origin+'/'); await page.waitForSelector('#launch:enabled');
  await page.click('#menu .sound');
  for(let n=0;n<2 && !/lean/i.test(await page.innerText('#menu .quality'));n++)await page.click('#menu .quality');
  await page.fill('#callsign','Harrier');
}
async function history(){
  const {currentIndex,entries}=await cdp.send('Page.getNavigationHistory');
  return {currentIndex,entries:entries.map(e=>e.url)};
}
async function shot(label){
  const view=await page.evaluate(async()=>{
    await document.fonts.ready;
    const q=sel=>document.querySelector(sel), visible=sel=>!!q(sel)?.getClientRects().length;
    const text=sel=>visible(sel)?q(sel).innerText.trim().replace(/\s+/g,' '):'';
    if(visible('#portrait')){
      await q('#portrait').decode();
      await Promise.all(q('#portrait').getAnimations().map(a=>a.finished));
    }
    const b=q('#reloadFlight')?.getBoundingClientRect();
    const fields=['note','berth','ownCode','readiness','wallet','suit','choices','log','alarm','speeds','advice','toast','vesselName'];
    return {...Object.fromEntries(fields.map(k=>[k,text('#'+k)])),url:location.href,navigation:performance.getEntriesByType('navigation')[0].type,
      menu:visible('#menu'),game:visible('#game'),loading:visible('#loading'),pause:visible('#pause'),disabled:q('#launch').disabled,
      buttons:document.querySelectorAll('#reloadFlight').length,focus:document.activeElement.id,
      hittable:!!b && document.elementFromPoint(b.x+b.width/2,b.y+b.height/2)?.id==='reloadFlight',
      reload:text('#reloadFlight'),info:text('#recoveryInfo'),tip:text('#reloadFlight + small'),
      mode:q('[data-mode].chosen')?.dataset.mode,design:q('[data-design].chosen')?.dataset.design,
      raid:q('[data-raid].chosen')?.dataset.raid,crew:text('#count'),callsign:q('#callsign').value,
      quality:text('#menu .quality'),sound:text('#menu .sound')};
  });
  const file=`${String(Object.keys(run.shots).length+1).padStart(2,'0')}-${label}.png`;
  run.shots[label]={file,at:ms(),...view,history:await history(),state:latest()?.last};
  await page.screenshot({path:join(proof,file)}); flush();
  console.log(file,view.note||[view.berth,view.wallet,view.readiness].join(' • '));
}
const press=k=>page.keyboard.press(k);
const text=(id,part,timeout=10000)=>page.waitForFunction(([id,part])=>document.getElementById(id).innerText.toLowerCase().includes(part),[id,part],{timeout});
async function launch(action){
  assert.match(await page.innerText('#menu .sound'),/sound off/i); assert.match(await page.innerText('#menu .quality'),/lean/i);
  await page.click('[data-mode="solo"]'); await page.click('[data-design="24"]'); await page.click('[data-raid="0"]');
  if((await page.innerText('#count')).startsWith('4'))await page.click('[data-count="1"]');
  if(action==='launch')await shot('initial');
  assert.deepEqual(latest().sent,[],'activity before manual Set sail');
  mark(action); await page.click('#launch');
  await page.waitForFunction(()=>document.querySelector('#note.bad')||(!document.querySelector('#game').hidden && +document.querySelector('#sky').dataset.craft>0),null,{timeout:65000});
  assert(await page.isVisible('#game'),await page.innerText('#note')); await text('berth','helm');
}
async function walk(key,choice){
  const button=page.locator(`#choices button[data-key="${choice}"]`);
  await page.keyboard.down(key);
  try {await button.waitFor({state:'visible'});} finally {await page.keyboard.up(key);}
  await button.click();
}
async function lose(label){
  assert(!latest().close && !player.child.killed && player.child.exitCode===null,'not a live loss');
  await stop(); await page.waitForSelector('#reloadFlight'); await shot(label);
}
async function exercise(){
  assert.deepEqual(readdirSync(saves),[]); await boot(); mkdirSync(proof);
  await openBrowser(); await launch('launch');
  await press('o'); await text('alarm','serviced'); await press('g'); await text('berth','anchorage');
  await walk('w','buy:4'); await text('wallet','165 cr'); await shot('fitted');
  await walk('d','quest:1'); await text('choices','signed'); await shot('banked'); run.atPort=ledger(saves);
  await press('o'); await text('berth','helm'); await press('n'); await press('Enter');
  await text('advice','m to mine',30000); await press('m'); await text('wallet','84 hold',20000);
  const keys=['d','e','w','ArrowRight']; mark('hold');
  for(const key of keys)await page.keyboard.down(key);
  await untilWire(l=>l.last.throttle>.1 && l.last.pitch>0 && l.last.yaw>0 && l.sent.slice(-2).every(m=>m.x===1 && m.y===1 && m.z===1));
  await page.waitForFunction(()=>/[1-9]\d*% sail.*aim [1-9]/i.test(document.getElementById('readiness').innerText));
  await shot('underway'); await lose('lost'); run.afterCrash=ledger(saves);
  await boot();
  // Explicit negative observation: restarting the server must not reconnect the dead document.
  await page.waitForTimeout(1250); await shot('waiting'); assert.equal(run.links.length,1);
  await press('Tab'); assert.equal(await page.evaluate(()=>document.activeElement.id),'reloadFlight');
  mark('reload'); await Promise.all([page.waitForEvent('load'),page.click('#reloadFlight')]);
  await page.waitForSelector('#launch:enabled'); await untilWire(l=>l.idle.length>=2 && l.idle.at(-1).at-l.idle[0].at>=900);
  await shot('menu'); await launch('relaunch');
  // No key-up, blur, brake or test-injected zero before the new helm has been observed.
  await untilWire(l=>l.last.frame-l.first.frame>=35); await shot('restored');
  mark('release'); for(const key of keys)await page.keyboard.up(key);
  await press('u'); await text('choices','pending'); await shot('trade');
  await press('o'); await text('alarm','serviced'); await shot('redock');
  await press('F1'); await page.click('#choices [data-key="tab:8"]'); await text('choices','service 1'); await shot('log');
  run.afterReturn=ledger(saves);
  // Negative control on teardown, after the successful recovery. No third player or synthetic outage.
  await lose('again');
  // The dead document still offers vessel cards. Does selecting one change the recovery instructions?
  await page.click('[data-design="5"]'); await shot('selection');
  mark('early');
  const failed=page.waitForEvent('requestfailed',r=>r.url()===origin+'/' && r.isNavigationRequest(),{timeout:20000});
  await page.click('#reloadFlight',{noWaitAfter:true});
  const request=await failed;
  await page.waitForFunction(()=>!document.querySelector('#menu') && document.readyState==='complete' && document.body?.innerText.trim().length>0);
  run.early={error:request.failure().errorText,history:await history(),buttons:await page.locator('#reloadFlight').count(),text:await page.innerText('body')};
  await page.screenshot({path:join(proof,'early.png')});
}
try {
  await exercise();
} catch(err){
  run.errors.push(err.stack||String(err));
  await page?.screenshot({path:join(proof,'problem.png'),timeout:4000}).catch(()=>{});
  throw err;
} finally {
  try {await browser?.close(); run.browserClosed=!!browser && !browser.isConnected();}
  finally {await stop(); mkdirSync(proof,{recursive:true}); flush();}
}
try {
  const summary=verify(run,saves); run.result='PASS'; console.log('PASS',summary);
} catch(e){run.assertion=e.stack;throw e;} finally {flush();}
