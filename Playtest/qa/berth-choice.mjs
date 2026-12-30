// From D:/space pirates: node Playtest/qa/berth-choice.mjs
// No player URL, live saves, simulated browser submissions or game-script injection.
import assert from 'node:assert/strict';
import { EventEmitter, once } from 'node:events';
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { fixture, origin, hash, pin } from '../../Tests/BerthChoice/fixture.mjs';
import { evaluate } from '../../Tests/BerthChoice/check.mjs';

assert.equal(process.argv.length,2,'This runs only the frozen Stage-M player with disposable saves');
const executablePath = process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
assert(existsSync(executablePath),'Use an installed Chrome or set GAME_BROWSER');
const f = fixture(), {run,code,state,flush} = f;
const viewport = run.viewport = {width:1366,height:768};
console.log('Evidence:',run.dir);
let browser, context, page, log, current, last, timeline;
const clock = performance.now(), ms = () => Math.round(performance.now()-clock);
const web = new EventEmitter();
async function observed(predicate) {
  const signal = AbortSignal.timeout(65000);
  while (!predicate()) await once(web,'change',{signal});
}
const short = ({id,name,ship,rank,room,slot,hp,aboard,bot,relief,x,z}) => ({id,name,ship,rank,room,slot,hp,aboard,bot,relief,x,z});
function monitor(p, entry) {
  let attempt;
  p.on('pageerror',e=>entry.exceptions.push(e.message));
  p.on('console',m=>{if (m.type()==='error') entry.console.push(m.text().slice(0,300));});
  p.on('requestfailed',r=>entry.exceptions.push(r.url()+' '+r.failure()?.errorText));
  p.on('response',r=>{
    if (!r.ok() && r.status()!==304) entry.exceptions.push(`${r.status()} ${r.url()}`);
  });
  p.on('framenavigated',frame=>{if (frame===p.mainFrame()) entry.navigations.push(frame.url());});
  p.on('websocket',ws=>{
    entry.sockets.push(ws.url());
    ws.on('socketerror',e=>entry.exceptions.push(String(e)));
    ws.on('framesent',({payload})=>{
      if (typeof payload!=='string') {entry.binary++; return;}
      const m=JSON.parse(payload);
      if (m.op==='start') {
        const {mode,name,address,port,join,design} = m;
        attempt = {label:timeline,at:ms(),mode,name,address,port,join,design,matchingCode:m.code===code,press:[]};
        entry.attempts.push(attempt);
      } else if (m.op==='stop' && attempt) attempt.stop=ms();
      else if (m.op==='press' && attempt) attempt.press.push(m.key);
      web.emit('change');
    });
    ws.on('framereceived',({payload})=>{
      if (typeof payload!=='string') {entry.binary++;return;}
      const {online,host,id,ui,world,status,notice,version}=JSON.parse(payload);
      const me=world?.people.find(h=>h.id===id);
      const frame={id,online,host,status,notice,version,world:!!world,ui:!!ui};
      if (me) Object.assign(frame,{frame:world.frame,hand:short(me),ship:ui.ship,rank:ui.rank,room:ui.room,speed:ui.speed,
        namesakes:world.people.filter(h=>h.name===me.name && h.ship===me.ship).map(short)});
      if (attempt && !attempt.stop) {
        if (me) attempt.admission ??= frame;
        else if (notice || (status && status!=='Joining the crew…')) attempt.refusal ??= frame;
      } else if (attempt?.stop && !world && !ui && !online && id===0) attempt.idle ??= frame;
      if (p===page) last=frame;
      web.emit('change');
    });
  });
}
async function guest(name, sameProfile=false) {
  if (!sameProfile) {
    await context?.close();
    context = await browser.newContext({viewport,serviceWorkers:'block',permissions:[],acceptDownloads:false});
    await context.route('**/*',route=>{
      const url=route.request().url();
      if (url.startsWith(origin+'/') || url.startsWith('blob:'+origin+'/')) return route.continue();
      run.blocked.push(url); return route.abort();
    });
  }
  page=await context.newPage(); page.setDefaultTimeout(15000);
  log={name,sameProfile,attempts:[],console:[],exceptions:[],navigations:[],sockets:[],binary:0};
  run.players.push(log); current=null; last=null; monitor(page,log);
  // #launch initially has no disabled attribute even if flight.js never loaded.
  const [script] = await Promise.all([page.waitForResponse(origin+'/flight.js'),
    page.waitForEvent('websocket'),page.goto(origin+'/')]);
  log.bundle=hash(await script.body());
  await page.waitForSelector('#launch:enabled');
  assert.equal(log.bundle,pin['Flight/flight.js']);
  if (/sound on/i.test(await page.innerText('#menu .sound'))) await page.click('#menu .sound');
  for (let i=0;i<2 && !/lean/i.test(await page.innerText('#menu .quality'));i++) await page.click('#menu .quality');
  assert.match(await page.innerText('#menu .quality'),/lean/i);
  await page.click('[data-mode="join"]');
  log.initial={callsign:await page.inputValue('#callsign'),numberShown:await page.isVisible('#joinId'),
    selected:await page.inputValue('#join'),labels:await page.locator('#join option').allTextContents()};
  await page.fill('#callsign',name);
  assert.equal(await page.inputValue('#address'),'127.0.0.1');
  await page.fill('#port',String(run.tcp)); await page.fill('#code',code);
  await page.selectOption('#join',{label:'Join by ship number'});
  await page.waitForSelector('#joinId'); log.defaultNumber=await page.inputValue('#joinId');
  assert.match(await page.innerText('#action'),/join voyage/i);
}
const number = n => page.fill('#joinId',String(n));
async function shot(label) {
  const view=await page.evaluate(async()=>{
    await document.fonts.ready;
    const q=id=>document.getElementById(id), visible=id=>!!q(id)?.getClientRects().length;
    if (visible('portrait')) {
      await q('portrait').decode();
      await Promise.all(q('portrait').getAnimations().map(a=>a.finished));
    }
    const text=id=>visible(id)?q(id).textContent.replace(/\s+/g,' ').trim():'';
    const hit=id=>{
      const el=q(id), b=el.getBoundingClientRect();
      return !!(b.width && b.height && !el.disabled && el.contains(document.elementFromPoint(b.x+b.width/2,b.y+b.height/2)));
    };
    const field=q('joinId');
    return {menu:visible('menu'),game:visible('game'),loading:visible('loading'),pause:visible('pause'),
      launch:hit('launch'),edit:hit('joinId'),select:hit('join'),bad:q('note').classList.contains('bad'),
      note:text('note'),focus:document.activeElement.id,number:field.value,numberVisible:visible('joinId'),
      validation:field.validationMessage,valid:field.validity.valid,required:field.required,
      berth:q('join').selectedOptions[0].text, callsign:q('callsign').value, address:q('address').value,
      port:+q('port').value,design:document.querySelector('[data-design].chosen')?.dataset.design,
      ownCode:text('ownCode'),rankRoom:text('berth'),shipName:text('ownName'),health:text('health'),
      toast:text('toast'),log:text('log'),sheet:text('sheet'),leave:text('leave'),pauseTitle:text('pauseTitle'),
      speed:text('speeds'),
      rows:visible('choices')?[...q('choices').children].map(row=>({key:row.dataset.key,
        label:row.innerText.replace(/\s+/g,' ').trim(),aria:row.getAttribute('aria-label'),chosen:row.classList.contains('on')})):[]};
  });
  const matchingCode = (await page.inputValue('#code'))===code;
  const file=String(Object.keys(run.shots).length+1).padStart(2,'0')+'-'+label+'.jpg';
  const wire=last, owner=await state(label);
  const bytes=await page.screenshot({path:join(run.dir,file),type:'jpeg',quality:90});
  run.shots[label]={file,sha256:hash(bytes),ms:ms(),player:run.players.indexOf(log),matchingCode,view,wire,
    starts:log.attempts.length,errors:log.console.length};
  flush(); console.log(file,view.game?`${view.ownCode} ${view.rankRoom} hand=${wire?.id}`:
    `#${view.number} ${view.validation||view.note}`,`[${owner.frame}]`);
  return view;
}
async function submit(label) {
  timeline=label;
  const before=log.attempts.length;
  const invalid=await page.locator('#commission :invalid').count();
  await page.click('#launch');
  if (invalid) { current=null; return shot(label); }
  await observed(()=>log.attempts.length>before && (log.attempts.at(-1).admission || log.attempts.at(-1).idle));
  assert.equal(log.attempts.length,before+1);
  current=log.attempts.at(-1);
  if (current.admission) {
    await page.waitForFunction(ship=>!document.querySelector('#game').hidden &&
      document.querySelector('#ownCode').textContent.endsWith('#'+ship) && +document.querySelector('#sky').dataset.craft>0,
      current.admission.hand.ship,{timeout:45000});
    if (label==='last-seat' || label==='drop-in') await page.waitForFunction(()=>
      Number(document.querySelector('#speeds').textContent.match(/([\d.]+) m\/s$/)?.[1])>1);
  } else {
    assert(current.refusal,'Returned to idle without an explanation');
    await page.waitForSelector('#menu #note.bad');
  }
  return shot(label);
}
async function leave(proof) {
  await page.keyboard.press('Escape'); await page.waitForSelector('#pause #leave');
  assert.match(await page.innerText('#leave'),/leave voyage/i);
  if (proof) await shot(proof);
  await page.click('#leave'); await page.waitForSelector('#menu');
  await observed(()=>current.idle);
}
async function exercise() {
  const {flagship,busy,prize,dead}=await f.boot();
  const {chromium}=await import('playwright-core');
  browser=await chromium.launch({executablePath,headless:true,args:[
    '--disable-background-networking','--disable-component-update','--disable-sync','--no-proxy-server',
    '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--disable-audio-input','--disable-audio-output',
    '--mute-audio','--use-fake-device-for-media-stream','--enable-webgl','--ignore-gpu-blocklist',
    '--disable-background-timer-throttling','--disable-renderer-backgrounding']});
  run.browser=browser.version(); run.blocked=[];

  // A design number is not a live ship number. Before submitting the next choice,
  // a capture consumes the last seat. No second browser or fake rejection involved.
  await guest('Lantern'); await page.click('[data-design="24"]'); await number(24);
  await shot('design-card'); await submit('wrong-number');
  await number(busy); await shot('last-opening');
  await state('captured','capture'); await submit('full-rival');
  await number(prize); await submit('unassigned-prize');
  await number(busy); await state('reopened','appoint'); await submit('last-seat');
  // Resolve the physical spawn separately from the callsign: move just this hand clear.
  await page.keyboard.down('d');
  try { await observed(()=>last?.hand?.x>1.2); } finally { await page.keyboard.up('d'); }
  const release=last.frame;
  await observed(()=>last.frame>release+12);
  await shot('step-clear');
  await leave();

  // A second officer with the very same callsign. Do not infer identity from a label.
  await guest('Wren'); await number(busy); await state('held-before'); await submit('held-berth');
  await number(prize); await submit('drop-in');
  await page.keyboard.press('j'); await page.waitForSelector('#choices [data-key^="pick:"]');
  await shot('twins');
  await page.keyboard.press('i'); await page.waitForSelector('#choices [data-key="gun:1"]');
  await page.click('#choices [data-key="gun:1"]');
  await page.waitForFunction(()=>/YOU/.test(document.querySelector('#choices [data-key="gun:1"] em')?.textContent));
  await shot('my-station'); await leave();

  // A lost vessel and the obsolete number after the captain's relaunch are different states.
  await guest('Kite'); await number(dead); await submit('split-hull');
  const {replacement}=await state('rescue','relaunch');
  await submit('retired-number'); await number(replacement); await submit('replacement'); await leave();

  // A plausible but VALID wrong number, then explicitly request a DIFFERENT exact number.
  await guest('Drift'); await number(flagship); await submit('valid-mistake');
  await leave('options'); await number(prize); await shot('correction'); await submit('correction-result');
  if (current.admission?.hand.ship!==prize) {
    if (current.admission) await leave();
    // Keep the original tab open. A new tab, not an app restart or a new match.
    await guest('Drift',true); await number(prize); await submit('new-tab');
  }
  await leave();

  // Number constraints: invalid visible field, invalid hidden field, integer overflow, blank.
  await guest('Gale'); await number(0); await submit('zero');
  await page.selectOption('#join','-1'); await submit('hidden-invalid');
  if (current?.admission) { await leave(); await guest('Gale'); }
  await page.selectOption('#join','1'); await number(1.5); await submit('fraction');
  await number('2147483648'); await submit('overflow');
  await number(replacement); await submit('number-fixed'); await leave();
  await guest('Skein');
  await number(''); await shot('cleared'); await submit('blank-result');
  if (current?.admission) await leave();
}
try {
  await exercise(); run.complete=true;
} catch(e) {
  run.failure=f.redact(e.stack||String(e)); console.error(run.failure);
  await page?.screenshot({path:join(run.dir,'problem.jpg'),timeout:4000}).catch(()=>{});
  process.exitCode=1;
} finally {
  try {await browser?.close(); run.browserClosed=!!browser && !browser.isConnected();}
  finally {await f.close();}
}
if (run.complete) {
  run.result=evaluate(run,run.dir);
  console.log(JSON.stringify(run.result,null,2)); flush();
  if (run.result.open.length) process.exitCode=2;
}
