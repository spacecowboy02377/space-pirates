// Three isolated players; commands use the actual UI. Observe, never inject, packets.
import { chromium } from 'playwright-core';
import { createServer } from 'node:net';
import { randomUUID } from 'node:crypto';
import { writeFileSync, mkdirSync } from 'node:fs';
import assert from 'node:assert/strict';

const origin=process.argv[2], dir='Evidence/QA/';
assert.equal(origin,'http://127.0.0.1:39494/');
assert.equal(process.env.TRIGGER_GUARD_OWNED,'yes','Use check.py --private with a disposable server');
mkdirSync(dir,{recursive:true});
const reserve=createServer();
await new Promise(done=>reserve.listen(0,'127.0.0.1',done));
const port=reserve.address().port;
await new Promise(done=>reserve.close(done));
const code=randomUUID(), errors=[], players=[], stages=[], gesture=process.argv[3];
assert(['click','row'].includes(gesture));
let outcome='unverified';
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER,
 args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling',
 '--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--mute-audio','--disable-audio-input','--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']});
const text=(q,sel,re,timeout=9000)=>q.page.waitForFunction(([sel,r])=>new RegExp(r,'i').test(document.querySelector(sel)?.textContent||''),[sel,re.source],{timeout});
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function until(condition,name,ms=9000){
 const stop=Date.now()+ms;
 while(!condition()){if(Date.now()>stop)throw Error(name);await delay(20);}
}
async function join(name,role,design){
 const page=await browser.newPage({viewport:{width:1440,height:810}});page.setDefaultTimeout(12000);
 const q={name,page,orders:[],view:null,launches:new Map()};players.push(q);
 q.key=async k=>{await page.bringToFront();await page.keyboard.press(k);};
 q.shot=async id=>{await page.bringToFront();assert(await page.locator('#game').isVisible());await page.screenshot({path:dir+id+'.png'});};
 page.on('pageerror',e=>errors.push(name+': '+e.message));
 page.on('console',e=>{if(e.type()==='error')errors.push(name+': '+e.text().slice(0,200));});
 page.on('websocket',s=>{
  s.on('framesent',({payload})=>{
   if(typeof payload!=='string')return;
   const message=JSON.parse(payload);
   if(message.op==='press')q.orders.push(message.key);
  });
  s.on('framereceived',({payload})=>{
   if(typeof payload!=='string')return;
   const {world:w,ui:u,id}=JSON.parse(payload);
   if(!u||!w)return;
   const h=w.people.find(p=>p.id===id),a=w.ships.find(p=>p.id===h?.ship);
   if(!a)return;
   for(const b of w.shots)if(b.owner===a.id)q.launches.set(b.id,{target:b.target,kind:b.kind,area:b.area});
   q.view={tick:w.frame,ship:a.id,id,focus:a.focus,aim:a.aim,ammo:a.ammo,zone:u.zone,kind:u.kind,
    docked:a.docked,nav:a.nav,range:u.distance,target:u.target,primary:u.primary,wait:a.special,lock:u.locked,explicit:u.targetChoice,station:u.roomName,crew:w.people.filter(p=>p.ship===a.id&&!p.bot).map(p=>p.id),
    crewTotal:w.people.filter(p=>p.ship===a.id).length,protection:a.protection,
    wounds:w.holes.filter(b=>b.ship===a.id).map(b=>[b.id,b.zone,b.loss])};
  });
 });
 await page.goto(origin);await page.waitForSelector('#launch:enabled');
 await page.click('#menu .sound');await text(q,'#menu .sound',/sound off/);
 await page.click(`[data-design="${design}"]`); await page.click('[data-raid="0"]');
 await page.locator('#menu .quality').dblclick({delay:115});await text(q,'#menu .quality',/Lean/);
 await page.click(`[data-mode="${role==='host'?'host':'join'}"]`);
 await page.fill('#callsign',name);await page.fill('#port',String(port));await page.fill('#code',code);
 if(role==='host'){await page.click('[data-count="-1"]');await text(q,'#count',/3\s*\/\s*12/);}
 else {await page.fill('#address','127.0.0.1');await page.selectOption('#join',role==='rival'?'0':'-1');}
 await page.click('#launch');await page.waitForSelector('#game:visible',{timeout:50000});
 await text(q,'#berth',role==='crew'?/officer/:/captain/);
 return q;
}
function save(step){
 stages.push({step,orders:players[0].orders.slice(),launches:[...players[0].launches],views:Object.fromEntries(players.map(q=>[q.name,q.view]))});
 console.log(step);
}
const focus=p=>p.evaluate(()=>document.activeElement?.dataset?.key||document.activeElement?.id);
try{
 const host=await join('Meridian','host',2),old=await join('Reef','rival',5),second=await join('Gale','rival',5);
 const p=host.page,first=old.view.ship,next=second.view.ship;
 assert.notEqual(first,next);
 await text(host,'#radio',/2 link/);
 await old.key('p');
 await until(()=>old.view.lock===-1&&old.view.range<98&&old.view.nav===0,'ready to dock');
 await until(()=>[old,second].every(q=>q.view.protection<=0),'spawn protection',13000);
 await host.key('Tab');await p.click(`#choices button[data-key="target:${first}"]`);
 await host.key('Tab');await until(()=>host.view.lock===first,'first rival');
 await text(host,'#target',new RegExp('#'+first+' Silk Knife'));
 await text(host,'#primary',/storm lance/);
 if(gesture==='row'){
  await host.key('k');await p.waitForSelector('#choices button:has-text("Storm lance")');
  await p.keyboard.press('Shift+Tab');
  assert.match(await p.locator(':focus').innerText(),/Storm lance/i);
 }else{
  const rect=await p.locator('#primary').boundingBox();
  await p.mouse.move(rect.x+rect.width/2,rect.y+rect.height/2);
 }
 await host.shot('01-Locked');
 save('Same-design rivals, first locked, captain ready');
 assert.equal(host.launches.size,0);assert.equal(host.view.wait,0);
 const stop=host.orders.length;
 if(gesture==='row')await p.keyboard.down('Space');else await p.mouse.down();
 // Do not focus a different tab or release the pilot's gesture until the new rival is drawn.
 await old.page.keyboard.press('o');
 await until(()=>old.view.docked&&host.view.lock===next,'fallback after docking');
 await text(host,'#target',new RegExp('#'+next+' Silk Knife'));
 await text(host,'#primary',/storm lance/);
 await p.screenshot({path:dir+'02-Fallback.png'});
 assert.equal(host.view.wait,0);assert.equal(host.launches.size,0);
 console.log('Held',gesture,first,'->',next,'focus',await focus(p));
 save('First rival docked. Replacement visible before release');
 if(gesture==='row')await p.keyboard.up('Space');else await p.mouse.up();
 const start=host.view.tick;
 await until(()=>host.view.tick>=start+18,'release verdict');
 console.log('Release',host.orders.slice(stop),[...host.launches],host.view.wait);
 await host.shot('03-Released');
 if(host.view.wait>0||host.launches.size){
  assert.deepEqual([...host.launches.values()],[{target:next,kind:4,area:1}]);assert(host.view.wait>0);
  outcome='stale shot at replacement'; save('FAIL: a stale release fired at the other Silk Knife');
 }else{
  assert.equal(host.orders.length,stop);
  assert.equal(second.view.wounds.length,0);
  save('No command sent by stale release, no cooldown, no hit');
  if(gesture==='row'){
   if(await focus(p)==='tray')await p.keyboard.press('Tab');
   assert.match(await p.locator(':focus').innerText(),/Storm lance/i);
   await p.keyboard.press('Space');
  }else await p.click('#primary');
  await until(()=>host.view.wait>0&&second.view.wounds.length>0,'fresh shot and hit');
  assert.deepEqual([...host.launches.values()],[{target:next,kind:4,area:1}]);assert.equal(host.orders.length,stop+1);
  assert.equal(old.view.wounds.length,0);assert.equal(second.view.wounds.length,1);
  assert.equal(second.view.wounds[0][2],42);
  save('One fresh trigger, one launch, one real wound on the newly selected rival');
  await host.shot('04-Fresh');outcome='pass';
 }
 await host.key('Escape');await host.page.click('#leave');await Promise.all(players.map(q=>q.page.waitForSelector('#menu:visible')));
 assert.deepEqual(errors,[]);save('All three left');
}catch(e){
 for(const q of players)if(await q.page.locator('#game').isVisible()){
  await q.shot('Fault-'+q.name);console.log(q.name,q.view,await q.page.locator('#guide').textContent());
 }
 errors.push(e.message);throw e;
}finally{
 writeFileSync(dir+'watch.json',JSON.stringify({errors,stages,outcome,orders:Object.fromEntries(players.map(p=>[p.name,p.orders]))},null,2));
 await browser.close();
}
