// Keyboard-only play on our own solo bridge. No game hooks; audit the actual outgoing commands.
// node Tests/PanelKeys/run.mjs <private-host.dll> [voyage|raid] [private-Playtest/src]
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {createServer} from 'node:net';
import {createHash} from 'node:crypto';
import {mkdirSync,mkdtempSync,readFileSync,writeFileSync,rmSync} from 'node:fs';
import {createRequire} from 'node:module';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const [hostPath,mode='voyage',source=join(play,'src')]=process.argv.slice(2);
assert(hostPath&&['voyage','raid'].includes(mode),'Pass a private .dll and voyage or raid');
const origin='http://127.0.0.1:39492',site=join(root,'Evidence/Builds/Stage-P/Flight');
const evidence=join(root,'Evidence/PanelKeys');mkdirSync(evidence,{recursive:true});
const out=mkdtempSync(join(evidence,mode+'-')),temp=mkdtempSync(join(out,'private-'));
process.env.TEMP=process.env.TMP=process.env.TMPDIR=temp;
const require=createRequire(join(play,'package.json'));
const {build}=require('esbuild'),{chromium}=require('playwright-core');
const hash=data=>createHash('sha256').update(data).digest('hex');
const audit={mode,origin,keys:[],commands:[],checks:[],errors:[]};console.log(out);
let browser,child,p;
async function available(){
  const probe=createServer().listen({port:39492,host:'127.0.0.1',exclusive:true});
  await once(probe,'listening');await new Promise(done=>probe.close(done));
}
async function start(){
  const src=resolve(source),dll=resolve(hostPath);
  const bundle=await build({absWorkingDir:src,entryPoints:['flight.js','pcm.js'],outdir:temp,nodePaths:[join(play,'node_modules')],
    write:false,bundle:true,format:'esm',target:'chrome110',platform:'browser',minify:true,legalComments:'eof'});
  const files=new Map([['/',readFileSync(join(src,'index.html'))],['/style.css',readFileSync(join(src,'style.css'))]]);
  for(const file of bundle.outputFiles)files.set(file.path.endsWith('pcm.js')?'/pcm.js':'/flight.js',file.contents);
  audit.sha256=Object.fromEntries([...files].map(([k,data])=>[k,hash(data)]));audit.sha256.dll=hash(readFileSync(dll));
  // A real document response keeps the page in Chromium's loopback address space.
  const local=join(temp,'Flight');mkdirSync(local);
  for(const [name,body] of files)writeFileSync(join(local,name==='/'?'index.html':name),body);
  await available();const saves=join(temp,'saves');mkdirSync(saves);
  child=spawn('dotnet',[dll,'--no-browser','--port','39492','--site',local,'--saves',saves],{cwd:temp,windowsHide:true,stdio:['ignore','pipe','pipe']});
  await new Promise((ok,fail)=>{
    let log='';const t=setTimeout(()=>fail(Error('Private startup timeout: '+log)),15000);
    child.once('error',fail);child.once('exit',code=>{clearTimeout(t);fail(Error(`Private host exit ${code}: ${log}`));});
    child.stderr.on('data',d=>log+=d);child.stdout.on('data',d=>{log+=d;if(log.includes('SOLAR CUTTHROATS   /   '+origin)){clearTimeout(t);ok();}});
  });
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
    args:['--disable-background-networking','--disable-audio-input','--mute-audio','--no-proxy-server',
      '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--enable-webgl','--ignore-gpu-blocklist']});
  audit.chrome=browser.version();p=await browser.newPage({viewport:{width:1280,height:720},serviceWorkers:'block',permissions:[]});p.setDefaultTimeout(9000);
  await p.route('**/*',route=>{
    const url=new URL(route.request().url());if(url.origin!==origin||url.pathname.startsWith('/licenses/')){audit.errors.push('Blocked request');return route.abort();}
    if(files.has(url.pathname))return route.continue();
    assert(/^\/(?:mark\.svg|(?:cards|fonts|hull|surface|fx)\/[\w./-]+)$/.test(url.pathname));
    return route.fulfill({path:join(site,url.pathname)});
  });
  p.on('pageerror',e=>audit.errors.push(e.message));p.on('console',m=>{if(m.type()==='error')audit.errors.push(m.text());});
  p.on('response',r=>{if(r.status()>=400)audit.errors.push(`${r.status()} ${r.url()}`);});
  p.on('websocket',s=>{assert.equal(s.url(),'ws://127.0.0.1:39492/flight');s.on('framesent',({payload})=>{
    assert.equal(typeof payload,'string');const cmd=JSON.parse(payload);
    if(cmd.op==='start'){assert.equal(cmd.mode,'solo');audit.commands.push({op:cmd.op,mode:cmd.mode,raid:cmd.raid});}
    else audit.commands.push(cmd);
  });});
  await p.goto(origin);await p.waitForSelector('#launch:enabled');await p.evaluate(()=>document.fonts.ready);
}
const read=sel=>p.locator(sel).innerText();
const see=(sel,hasText,timeout=9000)=>p.locator(sel).filter({hasText}).first().waitFor({state:'visible',timeout});
const hidden=sel=>p.locator(sel).waitFor({state:'hidden'});
const matches=sel=>p.evaluate(s=>document.activeElement.matches(s),sel);
const row=k=>`#choices button[data-key="${k}"]`;
const key=async(k,delay=0)=>{assert(!/^v$/i.test(k));await p.keyboard.press(k,{delay});audit.keys.push([k,delay]);};
async function tabTo(sel,reverse=false){
  for(let n=0;n<60;n++){if(await matches(sel))return;await key(reverse?'Shift+Tab':'Tab');}
  assert.fail(`Cannot reach ${sel}`);
}
const pass=(test,detail)=>{audit.checks.push({test,detail});console.log('PASS',test,detail??'');};
async function shot(name){await p.screenshot({path:join(out,name+'.jpg'),quality:86,timeout:18000});}
async function setup(){
  await tabTo('#menu .sound');await key('Space');await see('#menu .sound',/sound off/i);
  await key('Tab');await key('Enter');await key('Enter');await see('#menu .quality',/lean/i);
  await tabTo(`[data-raid="${Number(mode==='raid')}"]`);await key('Enter');await tabTo('#launch');await key('Enter');
  await see('#berth',/helm/i,70000);assert(await matches('#sky'));
}
const panel=title=>see('#sheet',new RegExp('^'+title+'$','i'));
async function choose(id,action='Enter',image){
  if(!await matches('#tray button'))await key('Shift+Tab');
  await tabTo(row(id));if(image)await shot(image);assert(await matches(row(id)));
  const start=audit.commands.length;
  if(action==='held-Enter'){
    for(let i=0;i<3;i++)await p.keyboard.down('Enter');await p.keyboard.up('Enter');audit.keys.push([action,3]);
  }else await key(action);
  await p.evaluate(()=>document.activeElement.id);
  const pressed=audit.commands.slice(start).filter(x=>x.op==='press').map(x=>x.key);
  assert.deepEqual(pressed,[id],`Unexpected command from ${action}`);pass(`${action}: ${id} only`);
}
async function helm(){if(await matches('#tray,#tray *'))await key('ArrowLeft');assert(await matches('#sky'));}
async function voyage(){
  const panels=[['Tab','Chart'],['i','Stations'],['k','Gunnery'],['h','Repairs'],['j','Crew'],['u','Trade'],['F1','Guide']];
  for(const [hotkey,title] of panels){
    await key(hotkey);await panel(title);await key('Shift+Tab');assert(await matches('#choices button:focus-visible'),title);
    await helm();await key(hotkey);await hidden('#tray');
  }
  pass('From helm into and out of all panel shortcuts',panels.map(([,title])=>title));
  await key('i');await see('#sheet',/^Stations$/i);await key('Shift+Tab');
  assert(await matches(row('helm')),'Shift+Tab must enter the open Stations tray, not chart a course');
  await key('Shift+Tab');assert(await matches('#tray .cap button'));await key('ArrowUp');
  await choose('look:3','Enter','station');await see('#berth',/windscreen watch/i);await key('1');await see('#berth',/helm/i);
  await helm();await key('k');await panel('Gunnery');await choose('area:4','Enter');await see('#sector',/ion drive/i);
  await helm();await key('h');await panel('Repairs');await choose('assist','Space');await see(row('assist'),/standby/i);
  assert(await matches(row('assist')));await choose('assist','Enter');await see(row('assist'),/auto/i);
  await helm();await key('j');await panel('Crew');await choose('tab:8');await panel('Voyage log');
  await choose('tab:7','Space');await panel('Guide');await choose('mentor');await see(row('mentor'),/off/i);
  await key('End');assert(await matches('#tray'));assert(await p.locator('#choices').evaluate(e=>e.scrollTop>0&&e.scrollHeight-e.scrollTop-e.clientHeight<=1));
  await shot('guide-end');await key('Home');await helm();await key('ArrowDown',220);await see('#readiness',/aim/i);await key('Backspace');
  await key('Tab');await panel('Chart');await choose('target:-1','Space');await see('#target',/Anchorage/i);
  await helm();await key('Tab');await hidden('#tray');await key('F2');await hidden('#hud');await key('F2');await see('#berth',/helm/i);
  pass('Guide scroll and helm trim/reset, Chart toggle and F2');
  await key('o');await see('#alarm',/serviced/i);await key('g');await see('#berth',/Anchorage/i);await key('w',690);
  await p.waitForSelector(row('buy:4'));await key('e');await panel('Trade');await key('Shift+Tab');await tabTo(row('buy:4'));
  await key('Escape');assert(await matches('#pause [data-ui="pause"]'));await key('Shift+Tab');assert(await matches('#leave'));
  await key('Tab');await key('Escape');assert(await matches(row('buy:4')));pass('Escape wraps Options and restores the focused suit');
  assert.match(await read('#wallet'),/250 cr/i);await choose('buy:4','held-Enter','suit');await see('#wallet',/165 cr/i);await see(row('buy:4'),/suit\s+1/i);
  await key('d',820);await see(row('quest:1'),/iron run/i);await choose('quest:1','Space');await hidden(row('quest:1'));await see('#choices',/signed.*iron run/i);
  await shot('signed');pass('Suit and signed Iron run',await read('#wallet'));
  await key('o');await see('#berth',/helm/i);await hidden('#tray');await key('n');await key('Enter');await see('#pilot',/cancel/i);await key('Enter');await see('#pilot',/set course/i);
  pass('Undock and pilot course/cancel',await read('#target'));
}
async function raid(){
  for(let i=0;i<7&&!/ion drive/i.test(await read('#sector'));i++){
    const before=await read('#sector');await key('z');await p.waitForFunction(old=>document.querySelector('#sector').innerText!==old,before);
  }
  await see('#sector',/ion drive/i);await key('Space');await see('#detail',/disabled/i);await key('Enter');
  await p.waitForFunction(()=>parseFloat(document.querySelector('#dist').innerText)<62,undefined,{timeout:18000});
  await key('b');await see('#berth',/boarding/i);
  for(let i=0;i<10&&!/review terms/i.test(await read('#primary'));i++){await key('f');await p.waitForTimeout(745);}
  await see('#primary',/review terms/i);await key('Space');await p.waitForSelector(row('accept'));
  await choose('accept','Enter','terms');await see('#wallet',/160 hold/i);
  const prefix=key=>p.locator(`#choices button[data-key^="${key}:"]`).first().getAttribute('data-key');
  await choose(await prefix('appoint'),'Space','captain');await see('#berth',/helm/i);await hidden('#tray');
  await key('j');await panel('Crew');const command=await prefix('command'),id=command.split(':')[1],release='release:'+id;
  await choose(release);await hidden(row(release));await helm();await key('Tab');await panel('Chart');
  await key('Shift+Tab');await key('Shift+Tab');await key('ArrowUp');const ore=await p.locator('#choices :focus').getAttribute('data-key');
  assert.match(ore,/^target:/);await choose(ore);await p.waitForFunction(()=>parseFloat(document.querySelector('#dist').innerText)>1000);
  await helm();await key('j');const order=await prefix('command');assert.notEqual(order,command);await see(row(order),/order/i);await choose(order,'Enter','order');await p.waitForSelector(row(release));
  await choose('target:'+id,'Space');await see(row(command),/recall/i);
  await p.waitForFunction(()=>parseFloat(document.querySelector('#dist').innerText)>205,undefined,{timeout:18000});
  const before=parseFloat(await read('#dist'));await choose(command,'Enter','recall');
  await p.waitForFunction(d=>parseFloat(document.querySelector('#dist').innerText)<d-80,before,{timeout:23000});
  assert.match(await read('#pilot'),/set course/i);assert.match(await read('#speeds'),/ 0\.0 m\/s/);
  pass('Escort closing on stationary flagship, no course leak',{before,after:await read('#dist')});
}
try{
  await start();await setup();if(mode==='raid')await raid();else await voyage();
  await key('Escape');await key('Shift+Tab');assert(await matches('#leave'));await key('Space');await hidden('#game');
  pass('Leave via Options');assert.deepEqual(audit.errors,[]);audit.complete=true;
}catch(e){audit.failure=String(e);if(p&&!p.isClosed())await shot('failure').catch(()=>{});throw e;}
finally{
  try{await browser?.close();}finally{
    if(child?.pid&&child.exitCode===null&&child.signalCode===null){const stopped=once(child,'exit');child.kill();await stopped;}
    await available();audit.released=true;writeFileSync(join(out,'audit.json'),JSON.stringify(audit,null,2)+'\n');rmSync(temp,{recursive:true,force:true});
  }
}
