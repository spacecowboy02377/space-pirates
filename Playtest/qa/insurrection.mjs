// node Playtest/qa/insurrection.mjs [--stage Q | --release <folder> | --exe <path>]
// No game hooks or scripted orders: four Chrome contexts, one real numbered crew.
import assert from 'node:assert/strict';
import {existsSync} from 'node:fs';
import {join} from 'node:path';
import {chromium} from 'playwright-core';
import {address, candidate, hash, matchPort, origin, privateMatch} from '../../Tests/Insurrection/private.mjs';
import {crew, duel, hp, humanId, verify} from '../../Tests/Insurrection/verify.mjs';
import {writeReplay} from '../../Tests/Insurrection/replay.mjs';

const chrome=process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
assert(existsSync(chrome),'Use installed Chrome or set GAME_BROWSER');
const {run,code,folder,open,close,clean,state,flush}=privateMatch(candidate(process.argv.slice(2)));
console.log('Evidence:',folder);
const start=performance.now(), ms=()=>Math.round(performance.now()-start);
const record=(who,input)=>run.inputs.push({ms:ms(),who,input});
const pages={};
let browser;

async function hud(who) {
  return pages[who].evaluate(()=>{
    const view={};
    for (const id of ['ownCode','ownName','berth','health','radio','suit','target','dist','pilot',
      'radarcap','speeds','guide','alarm','log','toast','readiness','primary','secondary','sheet','choices']) {
      const el=document.getElementById(id);
      if (el?.getClientRects().length) view[id]=el.innerText.trim().replace(/\s+/g,' ');
    }
    if (view.pilot) view.pilotEnabled=!document.getElementById('pilot').disabled;
    if (view.sheet) view.rows=[...document.querySelectorAll('#choices .row')].map(el=>({
      key:el.dataset.key, text:el.firstElementChild.textContent, sub:el.lastElementChild.textContent,
      selected:el.classList.contains('on')
    }));
    return view;
  });
}
async function frame(stage,...photos) {
  const f=run.frames[stage]={ms:ms(),photos:{},hud:{}};
  // Sample the authority and the four HUDs together, before PNG encoding can outlast a course.
  await Promise.all([state().then(server=>{f.server=server;}), ...Object.keys(pages).map(async who=>{
    if (await pages[who].isVisible('#game')) f.hud[who]=await hud(who);
  })]);
  await Promise.all(photos.filter(who=>f.hud[who]).map(async who=>{
    const png=await pages[who].screenshot({path:join(folder,`${stage}-${who}.png`),timeout:20000});
    f.photos[who]=hash(png);
  }));
  flush();
  console.log(stage,...crew.map(who=>`${who}: ${f.hud[who]?.berth} ${hp(f.hud[who]||{})}`));
}
const see=(who,id,re,timeout=12000)=>pages[who].locator('#'+id).filter({hasText:re}).waitFor({state:'visible',timeout});
const agree=(id,re,timeout)=>Promise.all(crew.map(who=>see(who,id,re,timeout)));
const row=(who,key)=>pages[who].locator(`#choices button[data-key="${key}"]`);
const idOf=who=>run.players[who].id;
async function key(who,k,delay=0) {
  assert(!/^v$/i.test(k));
  await pages[who].bringToFront();
  record(who,k);
  await pages[who].keyboard.press(k,{delay});
}
async function click(who,what,locator=row(who,what)) {
  await pages[who].bringToFront();
  record(who,`click ${what}`);
  await locator.click();
}
async function sheet(who) {
  await key(who,'j');
  await see(who,'sheet',/^crew$/i);
}
async function pick(who,target) {
  const id=idOf(target), tag=`P${id} ${target}`;
  // Bind to both the public placard and the actual button, not a name substring or list index.
  const button=row(who,`pick:${id}`).filter({hasText:new RegExp(`^${tag}\\s*•`,'i')});
  await click(who,`pick ${target}`,button);
  await pages[who].locator(`#choices button.on[data-key="pick:${id}"]`).waitFor();
  await see(who,'readiness',new RegExp(`^${tag}\\s*/`,'i'));
}
async function rosters(who,rank,value,timeout=12000) {
  const living=value===0?crew.filter(name=>name!==who):crew;
  await Promise.all(living.map(observer=>row(observer,`pick:${idOf(who)}`).locator('em')
    .filter({hasText:new RegExp(`^${rank}\\s+${value}$`,'i')}).waitFor({timeout})));
}

// Passive observer: preserve what the unmodified controls sent, never the private code or tickets.
function observe(who,p,entry) {
  const error=text=>run.errors.push(`${who}: ${clean(text).slice(0,400)}`);
  p.on('pageerror',error);
  p.on('console',msg=>{if (msg.type()==='error') error(msg.text());});
  p.on('requestfailed',req=>error(`${req.url()}: ${req.failure()?.errorText}`));
  p.on('response',res=>{if (res.status()>=400) error(`${res.status()} ${new URL(res.url()).pathname}`);});
  p.on('websocket',ws=>{
    entry.sockets.push(ws.url());
    ws.on('socketerror',error);
    ws.on('framesent',({payload})=>{
      if (typeof payload!=='string') return error('Unexpected binary input');
      const m=JSON.parse(payload);
      if (m.op==='start') {
        if (entry.start) error('Unexpected restart');
        const {mode,name,address,port,join,design,crew,raid}=m;
        entry.start={mode,name,address,port,join,design,crew,raid,matchingCode:m.code===code};
      } else if (m.op==='press') entry.presses.push({ms:ms(),key:m.key});
      else if (m.op==='stop') entry.stop=ms();
      else if (m.op!=='move') error(`Unexpected input ${m.op}`);
    });
    ws.on('framereceived',({payload})=>{
      if (typeof payload!=='string') return error('Unexpected audio');
      if (entry.admitted && !entry.stop) return;
      const {id,online,host,world}=JSON.parse(payload);
      const me=world?.people.find(h=>h.id===id);
      if (me && !entry.admitted) {
        const {name,bot,relief,ship,rank,room,hp}=me;
        entry.admitted={id,name,online,host,bot,relief,ship,rank,room,hp};
      }
      if (entry.stop && !world && !id && !online) entry.idle=true;
    });
  });
}
async function joinCrew(who) {
  const captain=who==='Gale';
  const context=await browser.newContext({viewport:run.viewport,permissions:[],serviceWorkers:'block',acceptDownloads:false});
  await context.route('**/*',route=>{
    if (new URL(route.request().url()).origin===origin) return route.continue();
    run.errors.push(`${who}: blocked external request`);return route.abort();
  });
  const p=pages[who]=await context.newPage();
  p.setDefaultTimeout(15000);
  const entry=run.players[who]={sockets:[],presses:[]};
  observe(who,p,entry);
  const [script,style,doc]=await Promise.all([p.waitForResponse(origin+'/flight.js'),p.waitForResponse(origin+'/style.css'),p.goto(origin+'/')]);
  entry.served={};
  for (const [file,res] of [['Flight/index.html',doc],['Flight/flight.js',script],['Flight/style.css',style]]) {
    entry.served[file]=hash(await res.body());
    assert.equal(entry.served[file],run.build[file],`${who}: wrong ${file}`);
  }
  await p.waitForSelector('#launch:enabled');
  if (/sound on/i.test(await p.innerText('#menu .sound'))) await p.click('#menu .sound');
  for (let i=0;i<3 && !/lean/i.test(await p.innerText('#menu .quality'));i++) await p.click('#menu .quality');
  await see(who,'menu',/Sound off/i);await see(who,'menu',/Graphics · Lean/i);
  entry.sound=await p.innerText('#menu .sound');entry.quality=await p.innerText('#menu .quality');
  await p.click('[data-mode="solo"]'); // Make the crew stepper and waters visible. Never launch solo.
  await p.click('[data-design="2"]');await p.click('[data-raid="0"]');
  const count=parseInt(await p.innerText('#count'));
  for (let i=0;i<Math.abs(crew.length-count);i++) await p.click(`[data-count="${count>crew.length?-1:1}"]`);
  await see(who,'count',/^4 \/ 12$/);
  await p.click('[data-mode="join"]');
  await p.fill('#address',address);await p.fill('#callsign',who);
  await p.fill('#port',String(matchPort));await p.fill('#code',code);
  entry.berth=captain?'Captain a rival ship':'Join by ship number';
  await p.selectOption('#join',{label:entry.berth});
  if (!captain) await p.fill('#joinId',String(run.ship));
  assert.equal(await p.locator('#menu [data-mode].chosen').getAttribute('data-mode'),'join');
  assert.equal(await p.inputValue('#address'),address);assert.equal(await p.inputValue('#port'),String(matchPort));
  await click(who,entry.berth,p.locator('#launch'));
  await p.waitForSelector('#game:visible, #note.bad:visible',{timeout:120000});
  assert(await p.isVisible('#game'),clean(await p.innerText('#note')));
  await see(who,'health',new RegExp(`P[1-9]\\d* ${who}$`,'i'));
  const view=await hud(who);
  entry.id=humanId(view.health,who);
  const ship=Number(view.ownCode.match(/#(\d+)$/)?.[1]);
  if (captain) run.ship=ship;
  assert(ship>0 && ship===run.ship && entry.admitted.id===entry.id && !entry.admitted.bot && !entry.admitted.relief);
  entry.allocation=await state();
  assert.equal(entry.allocation.connections,Object.keys(pages).length);
  console.log('Joined',who,view.health,view.ownCode,view.berth);
}
async function strike(who,target,action) {
  const before=hp(await hud(target));
  assert(before>0);
  // The victim can repaint one snapshot before the shooter. Never use an old Ready.
  await see(who,'readiness',duel(idOf(target),target,before));
  const view=await hud(who), selected=view.rows.find(r=>r.key===`pick:${idOf(target)}`);
  assert(selected?.selected,`${who} must explicitly select ${target}`);
  if (action==='sidearm') await click(who,action);
  else await key(who,action);
  await pages[target].waitForFunction(value=>parseInt(document.querySelector('#health').innerText)<value,before,{timeout:5000});
  const victim=await hud(target), after=hp(victim);
  run.hits.push({ms:ms(),who,target,action,before,after,selected:selected.key,ready:view.readiness,berth:view.berth,victim:victim.health});
  console.log(who,action,target,before,'->',after);
  return after;
}
async function medbay(who,rank,full,stage) {
  await see(who,'alarm',/medbay/i);
  const page=pages[who];
  await page.locator('#tray').waitFor({state:'hidden'});
  if (who==='Gale') {
    await key(who,'j');await key(who,'Space');
    await frame('05-medbay',who);
  }
  await see(who,'health',new RegExp(`^${full} HP`),23000);
  await page.locator('#navigation').waitFor();
  await sheet(who); // Recovery now closes Crew; only living players have a roster.
  await rosters(who,rank,full);
  await key(who,'1');
  await see(who,'toast',/only the captain steers/i);
  await frame(stage,who,'Rook');
}
async function combat() {
  for (const who of crew) await joinCrew(who);
  run.contexts=browser.contexts().length;
  for (const who of crew) await sheet(who);
  await rosters('Pip','Deckhand',120);
  await key('Rook','1');await see('Rook','toast',/only the captain steers/i);
  await frame('01-crew','Gale','Rook');
  await key('Pip','d',330); // Step off the grating; prove an on-foot move, not four coincident spawns.
  await click('Rook','mutiny');await agree('log',/Rook.*mutiny/i);
  await pick('Rook','Gale');await see('Rook','readiness',/Gale.*Helm/i);
  await frame('02-declared','Rook','Gale');
  await key('Rook','f');await see('Rook','toast',/target on another deck/i);
  await frame('02-hatch','Rook');
  await click('Vale','mutiny');await agree('log',/Vale.*mutiny/i);
  await key('Rook','3');await see('Rook','berth',/top deck/i);
  await pick('Gale','Rook');await pick('Rook','Gale');
  await pick('Pip','Vale');await pick('Vale','Pip');
  await see('Rook','secondary',/sidearm/i);
  await frame('03-duel',...crew);
  await strike('Pip','Vale','Space');
  await strike('Gale','Rook','sidearm');
  let health=await strike('Rook','Gale','f');
  await agree('log',/Rook hit Gale/i);
  await frame('04-return-fire','Gale','Rook','Vale');
  // Disambiguate world geometry from UI obstruction. Leave the selection intact.
  for (const who of ['Gale','Rook']) {
    await key(who,'j');await pages[who].locator('#tray').waitFor({state:'hidden'});
  }
  await frame('04-sight','Rook','Gale');
  for (const who of ['Gale','Rook']) await sheet(who);
  for (let n=0;n<7 && health>0;n++) health=await strike('Rook','Gale','f');
  assert.equal(health,0,'Captain survived the eighth confirmed shot');
  await agree('log',/Gale down/i);
  await see('Gale','berth',/deckhand/i);await see('Rook','berth',/captain.*helm/i);
  await rosters('Gale','Deckhand',0);
  await frame('05-takeover','Gale','Rook','Pip');
  await medbay('Gale','Deckhand',120,'06-recovered');
}
async function helm() {
  for (const who of crew) {
    await key(who,'n');await see(who,'target',/^(iron|gold) · \d+$/i);
  }
  await see('Gale','pilot',/helm only/i);await see('Rook','pilot',/set course/i);
  await key('Gale','Enter');await see('Gale','toast',/only the captain can set a course or brake/i);
  await frame('06-refused','Gale','Rook');
  await key('Rook','Enter');
  await agree('radarcap',/pilot engaged/i);
  await Promise.all(crew.map(who=>pages[who].waitForFunction(from=>parseFloat(document.querySelector('#dist').innerText)<=from-25,
    parseFloat(run.frames['06-refused'].hud[who].dist),{timeout:25000})));
  await frame('07-underway','Rook','Gale');
  await see('Rook','pilot',/set course/i,35000);
  await agree('speeds',/\/\s+0\.0 m\/s$/i);
}
async function suppress() {
  await click('Vale','mutiny');await agree('log',/Vale.*mutiny/i);
  await key('Vale','3');await see('Vale','berth',/top deck/i);
  await pick('Vale','Rook');await pick('Rook','Vale');
  await frame('08-challenge','Rook','Vale','Gale');
  await strike('Vale','Rook','f');
  await agree('log',/Vale hit Rook/i);
  await frame('08-wounded','Rook','Vale');
  // Separate the two loyal defenders. Vale must select the farther one by identity.
  await key('Gale','a',850);
  await key('Vale','2');await see('Vale','berth',/lower deck/i);
  await pick('Gale','Vale');await pick('Pip','Vale');await pick('Vale','Gale');
  await frame('08-intercept','Gale','Vale','Pip');
  await strike('Vale','Gale','f');await strike('Gale','Vale','Space');
  await agree('log',/Gale hit Vale/i);
  await frame('09-defence','Gale','Rook','Pip');
  await strike('Pip','Vale','Space');await strike('Gale','Vale','Space');
  await see('Vale','alarm',/medbay/i);await agree('log',/Vale down/i);
  await rosters('Vale','Officer',0);
  await frame('10-suppressed','Vale','Rook');
  await medbay('Vale','Officer',160,'11-watch');
}
async function leave() {
  run.returnedToMenu=[];
  for (const who of ['Pip','Vale','Gale','Rook']) {
    const page=pages[who];
    await key(who,'Escape');await see(who,'leave',/^leave voyage$/i);
    await click(who,'leave voyage',page.locator('#leave'));
    await page.locator('#menu').waitFor();run.returnedToMenu.push(who);
  }
  const limit=performance.now()+6000;
  do {
    run.final=await state();
    if (!run.final.connections && crew.every(who=>run.players[who].idle)) return;
    await pages.Rook.waitForTimeout(80);
  } while (performance.now()<limit);
  assert.fail('Guests still connected after Leave voyage');
}
const fail=e=>{run.failure=clean(e.stack||e);console.error(run.failure);};
try {
  await open();
  browser=await chromium.launch({executablePath:chrome,headless:true,args:[
    '--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling',
    '--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows',
    '--mute-audio','--disable-audio-input','--disable-audio-output','--disable-background-networking',
    '--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1'
  ]});
  run.browser=browser.version();
  await combat();await helm();await suppress();await leave();
} catch (e) {
  fail(e);
  if (Object.keys(pages).length) await frame('fault',...crew).catch(err=>run.errors.push(clean(err)));
  for (const [who,{rows,...v}] of Object.entries(run.frames.fault?.hud||{})) console.error(who,v);
} finally {
  try {await browser?.close();run.browserClosed=!!browser && !browser.isConnected();}
  catch(e) {run.errors.push(clean(e));}
  try {await close();} catch(e) {run.errors.push(clean(e));}
  run.elapsedMs=ms();
  if (!run.failure) {
    try {
      run.receipt=verify(run,folder);
      writeReplay(run,folder);
      run.result='PASS';
    } catch(e) {fail(e);}
  }
  if (run.result!=='PASS') process.exitCode=1;
  flush();console.log(run.result,run.receipt||run.errors,'closed:',run.closed,'released:',run.released);
}
