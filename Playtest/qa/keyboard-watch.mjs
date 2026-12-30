// Run from project root. Never attaches to an existing server or browser profile.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {createServer} from 'node:net';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {mkdirSync, mkdtempSync, writeFileSync,readFileSync} from 'node:fs';
import {chromium} from 'playwright-core';
import {installKeys} from '../../Tests/KeyboardWatch/panel-keys.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const stage=join(root,'Evidence','Builds','Stage-L');
const evidence=join(root,'Evidence','KeyboardWatch');
const port=39468, host='127.0.0.1', origin=`http://${host}:${port}`;
const mode=process.argv[2]||'stock';
assert(['stock','proposal','raid','raid-proposal','raid-assisted','cancel','cancel-proposal'].includes(mode));
const proposed=mode.endsWith('proposal'),assisted=mode==='raid-assisted';
mkdirSync(evidence,{recursive:true});
const folder=mkdtempSync(join(evidence,mode+'-'));
const saves=join(folder,'saves');mkdirSync(saves);
const proof={mode,origin,stage,folder,keys:[],frames:[],checks:[],errors:[]};
console.log(folder);
const save=()=>writeFileSync(join(folder,'audit.json'),JSON.stringify(proof,null,2)+'\n');
let child,browser,page,overlay;
async function toggleOverlay(enabled){
  if(enabled){assert(!overlay);overlay=await page.evaluateHandle(installKeys);}
  else{await overlay.evaluate(undo=>undo());await overlay.dispose();overlay=null;}
  (proof.changes??=[]).push({afterKey:proof.keys.length,proposal:enabled});
}
async function available(){
  const reservation=createServer().listen({port,host,exclusive:true});
  await once(reservation,'listening');
  await new Promise(done=>reservation.close(done));
}
async function start(){
  await available();
  child=spawn('dotnet',[join(stage,'SolarCutthroats.dll'),'--no-browser','--port',String(port),'--site',join(stage,'Flight'),'--saves',saves],{cwd:root,windowsHide:true,stdio:['ignore','pipe','pipe']});
  proof.pid=child.pid;let log='';
  await new Promise((accept,reject)=>{
    const timer=setTimeout(()=>reject(Error('Dedicated host startup timeout: '+log)),20000);
    child.on('error',reject);
    child.on('exit',code=>{clearTimeout(timer);reject(Error(`Host exit ${code}: ${log}`));});
    child.stderr.on('data',d=>{log+=d;});
    child.stdout.on('data',d=>{log+=d;if(log.includes('SOLAR CUTTHROATS   /   '+origin)){clearTimeout(timer);accept();}});
  });
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:[
    '--mute-audio','--disable-audio-input','--use-fake-device-for-media-stream','--disable-background-networking','--no-proxy-server',
    '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--enable-webgl','--ignore-gpu-blocklist','--disable-renderer-backgrounding','--disable-background-timer-throttling']});
  proof.chrome=browser.version();
  const context=await browser.newContext({permissions:[],serviceWorkers:'block',viewport:{width:1280,height:720}});
  await context.route('**/*',route=>{
    if(new URL(route.request().url()).origin===origin)return route.continue();
    proof.errors.push('Non-local request blocked');return route.abort();
  });
  page=await context.newPage();page.setDefaultTimeout(9000);
  page.on('pageerror',error=>proof.errors.push(String(error)));
  page.on('console',msg=>{if(msg.type()==='error')proof.errors.push(msg.text().slice(0,400));});
  page.on('response',r=>{if(r.status()>=400)proof.errors.push(`${r.status()} ${new URL(r.url()).pathname}`);});
  await page.goto(origin+'/');await page.waitForSelector('#launch:enabled');await page.evaluate(async()=>{
    await document.fonts.ready;await document.querySelector('#portrait').decode();
    await Promise.all(document.getAnimations().map(a=>a.finished));
  });
}
async function stop(){
  try{await browser?.close();}finally{
    if(child?.pid&&child.exitCode===null&&child.signalCode===null){const exit=once(child,'exit');child.kill();await exit;}
    await available();proof.released=true;save();
  }
}
const read=selector=>page.locator(selector).first().innerText();
const see=(selector,hasText,timeout=9000)=>page.locator(selector).filter({hasText}).first().waitFor({state:'visible',timeout});
const pause=ms=>page.waitForTimeout(ms);
const focus=()=>page.evaluate(()=>{
  const el=document.activeElement;
  return [el.tagName,el.id,el.dataset.key||el.dataset.ui||el.dataset.mode||el.dataset.raid||el.dataset.design||el.dataset.count,el.getAttribute('aria-label')||(el===document.body?'':el.innerText.slice(0,38))].filter(Boolean).join(':');
});
async function press(key,delay=0){
  assert(!/^v$/i.test(key));await page.keyboard.press(key,{delay});proof.keys.push({key,delay,focus:await focus()});
}
async function tabTo(selector,reverse=false,limit=28){
  const visited=[];
  while(!(await page.evaluate(sel=>document.activeElement.matches(sel),selector))){
    if(visited.length>=limit)throw Error(`Cannot Tab to ${selector}: ${visited.join(' → ')}`);
    await press(reverse?'Shift+Tab':'Tab');visited.push(proof.keys.at(-1).focus);
  }
  return visited;
}
async function snap(name,shot=true){
  const frame=await page.evaluate(()=>{
    const el=document.activeElement, box=el.getBoundingClientRect();
    const ids='vesselName callsign count action note loadTitle progress ownCode ownName health suit target dist detail wallet readiness guide pilot radarcap primary secondary sector berth alarm advice speeds toast log sheet pauseTitle pauseTip'.split(' ');
    const view=Object.fromEntries(ids.map(id=>document.getElementById(id)).filter(e=>e.getClientRects().length).map(e=>[e.id,e.value||e.textContent.trim().replace(/\s+/g,' ')]));
    const scrollers=[...document.querySelectorAll('body,*')].filter(e=>e.clientHeight&&e.scrollHeight>e.clientHeight+2&&['auto','scroll'].includes(getComputedStyle(e).overflowY)).map(e=>[e.id||e.className,e.scrollTop,e.clientHeight,e.scrollHeight]);
    const rows=[...document.querySelectorAll('#choices .row')].filter(e=>e.getClientRects().length).map(e=>[e.dataset.key,e.textContent.slice(0,110),e.className,e.disabled]);
    return {view,scrollers,rows,focusVisible:el.matches(':focus-visible'),focusRect:[box.x,box.y,box.width,box.height].map(Math.round),docFocus:document.hasFocus()};
  });
  frame.proposal=!!overlay;frame.name=name;frame.focus=await focus();frame.keyCount=proof.keys.length;
  if(shot){frame.image=name+'.jpg';await page.screenshot({path:join(folder,frame.image),quality:86,timeout:18000});}
  proof.frames.push(frame);save();console.log(name,frame.focus,frame.view.sheet||frame.view.pauseTitle||frame.view.berth||frame.view.vesselName,JSON.stringify(frame.scrollers));return frame;
}
async function setup(raid=false){
  await tabTo('#menu .sound');await press('Space');await see('#menu .sound',/Sound off/i);
  await tabTo('#menu .quality');await press('Enter');await press('Enter');await see('#menu .quality',/Lean/i);
  await tabTo('[data-mode=host]');await sampleFocus('host');await press('Tab');await sampleFocus('join');await press('Shift+Tab');
  compareFocus('host','join');await press('Enter');await see('#action',/Open match/i);
  await tabTo('[data-mode=join]');await press('Space');await see('#action',/Join voyage/i);
  await tabTo('[data-mode=solo]',true);await press('Enter');await see('#action',/Set sail/i);
  await tabTo('#callsign');await press('Control+a');await page.keyboard.type('Wasp42');proof.keys.push({type:'Wasp42',focus:await focus()});
  await tabTo('[data-count="-1"]');await sampleFocus('remove');await tabTo('[data-count="1"]');await sampleFocus('add');compareFocus('remove','add');await press('Space');await see('#count',/5 \/ 12/);
  await tabTo('[data-count="-1"]',true);await press('Enter');await see('#count',/4 \/ 12/);
  await tabTo(`[data-raid="${Number(raid)}"]`);await press('Enter');
  await tabTo('[data-design="5"]');await press('Enter');await see('#vesselName',/Silk Knife/i);
  await tabTo('[data-design="2"]',true);await press('Space');await see('#vesselName',/Keelwing/i);
  await tabTo('#launch',true);await pause(550);await snap('01-setup');await press('Enter');
  if(mode.startsWith('cancel'))return cancelLaunch();
  if(await page.isVisible('#loading')){
    await press('Tab');
    if(await page.isVisible('#loading')){
      const loading=await snap('01b-loading');
      if(loading.view.loadTitle)check('Loading Tab reaches visible Cancel',loading.focus.includes('CANCEL'),loading.focus);
    }
  }
  await page.waitForSelector('#game:visible, #note.bad:visible',{timeout:70000});
  assert(await page.locator('#game').isVisible(),await read('#note'));
  await see('#health',/Wasp42/i);await see('#berth',/helm/i);await page.waitForFunction(()=>document.getElementById('sky').dataset.craft);
  const helm=await snap('02-helm');assert.match(helm.focus,/CANVAS:sky/);
  assert.match(helm.view.ownCode,/Hull 02/);check('Solo setup, crew, hull, callsign, launch and helm focus',true,helm.view.health); 
}
function compareFocus(a,b){
  const samples=[a,b].map(key=>readFileSync(join(folder,`focus-${key}.png`)));
  check(`Visible focus change: ${a} → ${b}`,!samples[0].equals(samples[1]),[a,b].map(k=>proof.focusSamples[k]));
}
async function sampleFocus(name){
  await pause(230);
  const box=await page.locator(name==='add'||name==='remove'?'#stepper':'#modes').boundingBox();
  await page.screenshot({path:join(folder,`focus-${name}.png`),clip:box});
  const marker=await page.evaluate(()=>{
    const el=document.activeElement,s=getComputedStyle(el);
    return {outline:s.outline,border:s.borderBottom,background:s.backgroundColor,color:s.color,visible:el.matches(':focus-visible')};
  });
  (proof.focusSamples??={})[name]=marker;
}
function check(test,pass,detail){
  proof.checks.push({test,pass,detail});console.log(pass?'PASS':'FAIL',test,JSON.stringify(detail));save();
}
const panel=name=>see('#sheet',new RegExp('^'+name+'$','i'));
const hidden=selector=>page.locator(selector).waitFor({state:'hidden'});
const focused=selector=>page.evaluate(sel=>document.activeElement.matches(sel),selector);
const row=key=>`#choices button[data-key="${key}"]`;
const scrollTop=()=>page.locator('#choices').evaluate(el=>el.scrollTop);
async function cancelLaunch(){
  await page.waitForSelector('#loading:visible',{timeout:1300});
  const tabPath=[await focus()];
  await press('Escape');
  if(!await page.isVisible('#loading')){await page.waitForSelector('#menu:not([hidden])');check('Escape cancels load',true);return;}
  for(let i=0;i<8&&!await focused('#loading button')&&await page.isVisible('#loading');i++){
    await press('Tab');tabPath.push(await focus());
  }
  proof.cancelPath=tabPath;console.log('Cancel path',tabPath);
  assert(await focused('#loading button'),'Cancel not reached while loading');
  await press('Enter');await hidden('#loading');await pause(1050);await hidden('#game');await page.waitForSelector('#menu:visible');await snap('01c-cancelled');
  check('Enter on Cancel returns to menu without launching',true,tabPath);
}
async function pauseMenu(){
  await press('3');await see('#berth',/top deck/i);await pause(450);
  const before=await snap('03-evatimer',false);
  await press('Escape');await see('#pauseTip',/Solo simulation paused/i);
  assert(await focused('#pause [data-ui="pause"]'));
  await press('Shift+Tab');assert(await focused('#leave'));
  await press('Tab');assert(await focused('#pause [data-ui="pause"]'));
  const cycle=[];
  for(const target of ['quality','sound','screen','leave','pause']){
    await press('Tab');assert(await focused(`#pause [data-ui="${target}"]`));cycle.push(await focus());
  }
  await press('1');await press('w',280);await pause(1070);
  const paused=await snap('04-paused');await press('Enter');await hidden('#pause');await pause(250);
  const after=await snap('05-resume',false);assert.match(after.focus,/CANVAS:sky/);
  assert.match(after.view.berth,/top deck/i);
  assert(parseFloat(before.view.suit)-parseFloat(after.view.suit)<1,'EVA kept draining through pause');
  await pause(1150);const ticking=await snap('06-running',false);assert(parseFloat(after.view.suit)-parseFloat(ticking.view.suit)>.7);
  check('Esc traps and wraps both directions, pauses EVA, blocks helm keys; Enter resumes',true,{cycle,tank:[before,paused,after,ticking].map(f=>f.view.suit)});
  await press('1');await see('#berth',/helm/i);await press('w',275);await see('#readiness',/[1-9]\d*% sail/i);
  await press('c');await see('#readiness',/\s0% sail/i);await press('F2');await hidden('#hud');await press('F2');await see('#berth',/helm/i);
  check('Helm W/C, F2 hide/restore',true,await read('#readiness'));
}
async function leave(){
  await press('Escape');await see('#pauseTip',/paused/i);await press('Shift+Tab');assert(await focused('#leave'));
  await snap('97-leave');await press('Space');await page.waitForSelector('#menu:visible');await hidden('#game');await pause(220);
  const f=await snap('98-menu');check('Space on Leave returns to menu',true,f.view.action);
  const sequence=[f.focus];for(let i=0;i<3;i++){await press('Tab');sequence.push(await focus());if(await focused('#menu button'))break;}
  check('First Tab after Leave reaches menu',sequence[1].startsWith('BUTTON:'),sequence);assert(await focused('#menu button'));
}
async function tryFocus(name){
  await press('Shift+Tab');await pause(230);const moved=await snap(name);
  return {ok:await focused('#tray button'),focus:moved.focus,sheet:moved.view.sheet};
}
async function openIfNeeded(key,title){
  if(!await page.locator('#sheet').isVisible()||(await read('#sheet')).toLowerCase()!==title.toLowerCase())await press(key);
  await panel(title);
}
async function choose(key,action='Enter',name){
  if(!await focused('#tray button'))await press('Shift+Tab');
  assert(await focused('#tray button'),'Keyboard cannot enter tray');
  await tabTo(row(key),false,50);assert(await focused(row(key)));
  if(name){await pause(170);await snap(name);assert(await focused(row(key)),'Target changed before activation');}
  if(action==='held-Enter'){
    for(let i=0;i<3;i++)await page.keyboard.down('Enter');await page.keyboard.up('Enter');
    proof.keys.push({key:action,repeats:2,focus:await focus()});
  }else await press(action);
}
async function menus(){
  for(const [k,name] of [['i','Stations'],['k','Gunnery'],['h','Repairs'],['j','Crew'],['u','Trade'],['Tab','Chart'],['F1','Guide']]){
    await press(k);await panel(name);await snap(`07-${name}`,['Guide','Chart'].includes(name));await press(k);await hidden('#tray');
  }
  check('All seven advertised panels open/close by shortcut',true);
  await press('F1');await panel('Guide');
  const start=await snap('08-guide-top',false);
  const scroller=start.scrollers.find(r=>r[0]==='choices');assert(scroller&&scroller[3]>scroller[2]);
  await press('PageDown');await pause(300);const pg=await scrollTop();await press('End');await pause(240);const bottom=await snap('09-guide-end');
  const end=await scrollTop();await press('PageUp');await pause(220);const up=await scrollTop();await press('Home');await pause(220);
  check('Guide PageDown, End, PageUp and Home expose full text',pg>0&&Math.abs(end+scroller[2]-scroller[3])<2&&up<end&&await scrollTop()===0,{scroller,pg,end,up,home:await scrollTop(),focus:bottom.focus});
  await press('ArrowDown',300);await see('#readiness',/AIM/i);const aim=await snap('10-arrow-aim');await press('Backspace');
  check('Arrow from canvas still trims aim, not panel selection',/AIM/.test(aim.view.readiness),aim.view.readiness);
  const entered=await tryFocus('11-guide-tab');check('Guide actions reachable via Shift+Tab',entered.ok,entered);
  if(entered.ok){
    await choose('tab:8','Enter');await see('#sheet',/log/i);await snap('12-log');
  }
  await openIfNeeded('i','Stations');await press('PageDown');await pause(260);const stations=await snap('13-stations');
  check('Stations PageDown scrolls',await scrollTop()>0,stations.scrollers);
  await press('Escape');await see('#pauseTip',/paused/i);await press('Escape');await hidden('#pause');await panel('Stations');
  check('Esc opens options over Stations, Esc restores it',true,await focus());
  const stationFocus=await tryFocus('13b-stations-focus');check('Exact station reachable from Stations',stationFocus.ok,stationFocus);
  if(stationFocus.ok){
    await press('Shift+Tab');assert(await focused('#tray .cap button'));
    await press('ArrowUp');assert(await focused(row('look:3')));assert(await scrollTop()>0);
    await choose('look:3','Enter','13c-last-lookout');await see('#berth',/lookout|watch/i);await snap('13d-watch');
    await press('1');await see('#berth',/helm/i);
  }
  await openIfNeeded('h','Repairs');const assist=await tryFocus('13e-repairs-focus');check('Can access repair watch',assist.ok,assist);
  if(assist.ok){
    await choose('assist','Space');await see(row('assist'),/standby|off|manual/i);await snap('13f-standby');
    await choose('assist','Enter');await see(row('assist'),/auto/i);
  }
  await openIfNeeded('k','Gunnery');const gun=await tryFocus('13g-gun-focus');check('Can access gunnery choices',gun.ok,gun);
  if(gun.ok){await choose('area:4','Enter','13h-drive');await see('#sector',/ion drive/i);await snap('13i-gunnery');}
  if(await page.isVisible('#tray')){await openIfNeeded('k','Gunnery');await press('k');await hidden('#tray');}
  await press('Tab');await panel('Chart');await press('End');await pause(250);
  const chart=await snap('14-chart-end');check('Chart End scrolls',await scrollTop()>0,chart.scrollers);
  const f=await tryFocus('15-chart-tab');check('Chart targets keyboard reachable',f.ok,f);
  if(f.ok){
    await choose('target:-1','Space','16-chart-anchorage');await see('#target',/Anchorage/i);
    check('Space selects chart target instead of primary',true,await read('#target'));
  }
  if(await page.isVisible('#tray')){await press('Tab');await hidden('#tray');}
}
async function market(){
  await press('o');await see('#alarm',/serviced/i);await press('g');await see('#berth',/Anchorage/i);await press('w',690);
  await page.waitForSelector(row('buy:4'));await press('e');await pause(200);await openIfNeeded('u','Trade');
  const ready=await snap('17-armourer');assert.match(ready.view.wallet,/250 cr/i);
  await press('Tab');await panel('Chart');const tab=await snap('18-trade-tab',false);await press('u');await panel('Trade');
  const shift=await tryFocus('19-trade-shift-tab');check('Armourer purchases reachable',shift.ok,{tab:[tab.focus,tab.view.sheet],shift,guide:ready.view.guide});
  if(shift.ok){
    await tabTo(row('buy:4'));await press('Escape');await see('#pauseTip',/paused/i);await press('Escape');await hidden('#pause');assert(await focused(row('buy:4')));
    await choose('buy:4','held-Enter','20-suit-focus');await see('#wallet',/165 cr/i);await see(row('buy:4'),/suit\s+1/i);
    const bought=await snap('21-purchase');assert(!bought.view.toast.includes('Take the helm'));check('Held Enter buys one suit, Esc restores row',true,bought.view.wallet);
  }else{
    await openIfNeeded('u','Trade');
    for(const key of ['ArrowDown','Enter','Space','e']){
      await press(key);await pause(230);const f=await snap('20-attempt-'+key,key==='Enter');console.log(key,f.view.wallet,f.view.sheet,f.view.toast,f.view.berth);
    }
    const last=await snap('21-no-sale');assert.match(last.view.wallet,/250 cr/);check('Enter/Space buys an item',!/250 cr/.test(last.view.wallet),last.view.wallet);
  }
  await press('d',820);await pause(250);await openIfNeeded('u','Trade');const factor=await snap('22-factor');console.log('Factor',factor.view.guide,factor.rows);
  const iron=factor.rows.find(r=>r[0]&&/iron run/i.test(r[1]));assert(iron,'No Iron run offered');
  const f=await tryFocus('23-factor-focus');check('Iron run contract reachable',f.ok,f);
  if(f.ok){await choose(iron[0],'Space','24-iron');await pause(380);const signed=await snap('25-signed');console.log(signed.rows);assert(!signed.rows.some(r=>r[1]==='No contract'));check('Space accepts Iron run',true,signed.rows[1]);}
  await press('o');await see('#berth',/helm/i);await press('n');await press('Enter');await see('#pilot',/Cancel/i);await press('Enter');await see('#pilot',/Set course/i);
  check('Undock, N, Enter pilot course/cancel',true,await read('#target'));
}
async function raid(){
  const zones=[];
  for(let i=0;i<10&&!/Ion drive/i.test(await read('#sector'));i++){
    const prev=await read('#sector');zones.push(prev);await press('z');await page.waitForFunction(txt=>document.querySelector('#sector').innerText!==txt,prev);
  }
  await see('#sector',/Ion drive/i);await press('Space');await see('#detail',/disabled/i);await press('Enter');
  await page.waitForFunction(()=>parseFloat(document.querySelector('#dist').textContent)<62,undefined,{timeout:15000});
  await press('b');await see('#berth',/Boarding/i);await snap('30-boarding');
  for(let i=0;i<10&&!/Review terms/i.test(await read('#primary'));i++){await press('f');await pause(745);}
  await see('#primary',/Review terms/i,3300);await press('Space');await page.waitForSelector(row('accept'));const terms=await snap('31-terms');console.log(terms.rows);
  check('Raid: Z to drive, Space disable, Enter approach, B board, F duel and Space review',true,zones);
  const f=await tryFocus('32-terms-focus');check('Can choose terms to unlock prize orders',f.ok,f);
  if(!f.ok){
    for(const k of ['j','ArrowDown','Enter','Space']){await press(k);await pause(210);const s=await snap('33-terms-'+k,k==='Space');console.log(s.view.wallet,s.view.primary,s.view.sheet,s.rows.map(r=>r[0]));}
    await page.waitForSelector(row('accept'));assert.match(await read('#wallet'),/0 hold/i);
    if(!assisted){await press('b');await see('#berth',/helm|deck/i);const withdrew=await snap('33-withdrew');check('B lets player withdraw without claiming prize',true,withdrew.view.berth);return;}
    await toggleOverlay(true);
  }
  await choose('accept','Enter','34-accept');await see('#primary',/Assign captain/i);await see('#wallet',/160 hold/i);await snap('35-prize');
  if(assisted){
    await toggleOverlay(false);await press('Space');await pause(280);await openIfNeeded('j','Crew');await page.waitForSelector(row('appoint'));
    const appointment=await tryFocus('35b-no-appointment');check('Stock appointment focus after assisted prize',appointment.ok,appointment);
    await openIfNeeded('j','Crew');await toggleOverlay(true);
  }
  await choose('appoint','Space','36-appoint');await see('#detail',/Under sail/i);await see('#berth',/helm/i);await openIfNeeded('j','Crew');
  const command=await page.locator('#choices button[data-key^="command:"]').first().getAttribute('data-key');const escort=command.split(':')[1];
  if(assisted)await toggleOverlay(false);
  await see(row(command),/Recall/i);const release=`release:${escort}`;const fleet=await snap('37-fleet');console.log(fleet.rows);
  if(assisted){
    await press('n');await see(row(command),/Order/i);await snap('37b-order-row');
    await press('ArrowDown',210);await press('Enter');await see('#pilot',/Cancel/i);const unintended=await snap('37c-own-course');
    check('Enter sends an escort order rather than piloting the flagship',!/cancel/i.test(unintended.view.pilot),{focus:unintended.focus,pilot:unintended.view.pilot,order:unintended.rows.find(r=>r[0]===command)});
    await press('Enter');await see('#pilot',/Set course/i);
    const blocked=await tryFocus('37d-orders-blocked');check('Stock fleet order focus after assisted capture',blocked.ok,blocked);
    await openIfNeeded('j','Crew');await toggleOverlay(true);await choose('target:'+escort,'Space');await see(row(command),/Recall/i);
  }
  await choose(release,'Enter','38-release');await hidden(row(release));
  // The nearest ore may already be inside the escort's stopping distance. Pick a distant
  // chart row to distinguish a real recall from an escort simply stopping at the rock.
  await press('Tab');await panel('Chart');await press('Shift+Tab');await press('Shift+Tab');await press('Shift+Tab');
  assert(await focused('#choices button[data-key^="target:"]'));await pause(180);await snap('38b-distant-ore');await press('Enter');
  await page.waitForFunction(()=>parseFloat(document.querySelector('#dist').innerText)>1000);
  await press('j');await see(row(command),/Order/i);
  await choose(command,'Enter','39-order');await page.waitForSelector(row(release));await snap('40-ordered');
  await choose('target:'+escort,'Space');await see(row(command),/Recall/i);await see('#primary',/Fleet orders/i);
  await page.waitForFunction(()=>parseFloat(document.querySelector('#dist').innerText)>205,undefined,{timeout:16000});
  const outward=await snap('40b-escort-outbound');await choose(command,'Enter','41-recall');
  // Recall is a formation order, not a request to dock. Verify actual closing range.
  await page.waitForFunction(d=>parseFloat(document.querySelector('#dist').innerText)<d-80,parseFloat(outward.view.dist),{timeout:21000});
  const returned=await snap('42-recalled');assert.equal(outward.view.target,returned.view.target);assert.match(returned.view.pilot,/set course/i);
  for(const frame of [outward,returned])assert.match(frame.view.speeds,/ 0\.0 m\/s/);
  check('Escort moved away, then approached the stationary flagship on recall',true,[outward.view.target,outward.view.dist,returned.view.dist]);
  check('Accept, appoint captain, release helm, order to ore, target escort and recall',true,{command,escort});
}
try{
  await start();
  if(proposed)await toggleOverlay(true);
  await setup(mode.startsWith('raid'));
  if(!mode.startsWith('cancel')){
    if(mode.startsWith('raid'))await raid();else{await pauseMenu();await menus();await market();}
    await leave();
  }
  assert.deepEqual(proof.errors,[]);
  proof.complete=true;
  const failures=proof.checks.filter(c=>!c.pass).map(c=>c.test);console.log('Failed checks:',failures);
  if(failures.length)process.exitCode=1;
}catch(error){
  proof.failure=String(error);if(page&&!page.isClosed())console.log(await snap('investigation').catch(()=>null));throw error;
}finally{await stop();}