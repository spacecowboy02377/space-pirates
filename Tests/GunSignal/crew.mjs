// Four isolated players; commands use the actual UI. Observe, never inject, packets.
import { chromium } from 'playwright-core';
import { createServer } from 'node:net';
import { randomUUID } from 'node:crypto';
import { writeFileSync, mkdirSync } from 'node:fs';
import assert from 'node:assert/strict';

const origin=process.argv[2], dir='Evidence/QA/';
assert.equal(origin,'http://127.0.0.1:39494/');
assert.equal(process.env.GUN_SIGNAL_OWNED,'yes','Use check.py --private with a disposable server');
mkdirSync(dir,{recursive:true});
const reserve=createServer();
await new Promise(done=>reserve.listen(0,'127.0.0.1',done));
const port=reserve.address().port;
await new Promise(done=>reserve.close(done));
const code=randomUUID(), errors=[], players=[], stages=[], sizes=[];
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER,
 args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling',
 '--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--mute-audio']});
const text=(q,sel,re,timeout=9000)=>q.page.waitForFunction(([sel,r])=>new RegExp(r,'i').test(document.querySelector(sel)?.textContent||''),[sel,re.source],{timeout});
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function until(condition,name,ms=9000){
 const stop=Date.now()+ms;
 while(!condition()){if(Date.now()>stop)throw Error(name);await delay(20);}
}
async function join(name,role,design){
 const page=await browser.newPage({viewport:{width:1440,height:810}});page.setDefaultTimeout(12000);
 const q={name,page,orders:[],view:null,launches:new Set()};players.push(q);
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
   for(const b of w.shots)if(b.owner===a.id)q.launches.add(b.id);
   q.view={tick:w.frame,ship:a.id,id,focus:a.focus,aim:a.aim,ammo:a.ammo,zone:u.zone,kind:u.kind,
    lock:u.locked,explicit:u.targetChoice,station:u.roomName,crew:w.people.filter(p=>p.ship===a.id&&!p.bot).map(p=>p.id),
    crewTotal:w.people.filter(p=>p.ship===a.id).length,protection:a.protection,
    wounds:w.holes.filter(b=>b.ship===a.id).map(b=>[b.id,b.zone,b.loss])};
  });
 });
 await page.goto(origin);await page.waitForSelector('#launch:enabled');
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
 stages.push({step,views:Object.fromEntries(players.map(q=>[q.name,q.view]))});
 console.log('PASS',step);
}
const match='#choices button[data-key^="match:"]';
async function focusOrder(g){
 await g.key('Shift+Tab');
 for(let i=0;i<6;i++){
  if(await g.page.locator(match+':focus').count())return;
  await g.key('ArrowDown');
 }
 throw Error('Match not reachable with panel keys');
}
async function sizeCheck(g,width,height){
 await g.page.setViewportSize({width,height});
 const row=g.page.locator(match);await row.scrollIntoViewIfNeeded();
 const audit=await row.evaluate(b=>{
  const box=e=>e.getBoundingClientRect(), r=box(b), p=box(document.querySelector('#guide'));
  const [a,d]=[...b.children].map(box);
  const visible=t=>t.top>=0&&t.bottom<=innerHeight&&t.left>=0&&t.right<=innerWidth;
  return {fit:b.scrollWidth<=b.clientWidth+1&&b.scrollHeight<=b.clientHeight+1&&a.right<=d.left+1,
   visible:visible(r)&&visible(p),hit:b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)),
   label:b.innerText.replace(/\s+/g,' '),tip:document.querySelector('#guide').innerText};
 });
 sizes.push({width,height,...audit});assert(audit.fit&&audit.visible&&audit.hit,JSON.stringify(sizes.at(-1)));
}
try{
 const host=await join('Cirrus','host',2), g=await join('Bishop','crew',5), l=await join('Wick','crew',10), rival=await join('Rime','rival',24);
 const id=rival.view.ship,team=[host,g,l];
 await text(host,'#radio',/3 link/);await text(rival,'#ownName',/Secondhand Ghost/);
 await g.key('4');await text(g,'#berth',/port 1/);await l.key('5');await text(l,'#berth',/bow watch/);
 await host.key('t');await text(host,'#target',/Secondhand Ghost/);
 await host.key('k');await host.page.click('#choices [data-key="area:5"]');await host.key('k');await text(host,'#sector',/Fore curtain/);
 await g.key('k');await g.page.waitForSelector('#choices [data-key="area:1"]');
 await until(()=>rival.view.protection<=0,'spawn protection');
 for(const q of team){assert.equal(q.view.crewTotal,3);assert.deepEqual([...q.view.crew].sort(),team.map(t=>t.view.id).sort());}
 const lock=g.view.lock;assert.equal(g.view.zone,1);assert.equal(await g.page.locator(match).count(),0);
 save('Three humans at helm, port gun and bow watch; fourth captains the rival');
 await host.key('f');await text(host,'#secondary',/Hold fire/);
 await text(host,'#guide',/Players fire with Space/);await text(l,'#guide',/K match.*L intercept/);
 await g.page.waitForSelector(match);await text(g,'#guide',/Fore curtain.*Choose Match/);
 const start=host.view.tick;
 for(const q of team){assert.equal(q.view.focus,id);assert.equal(q.view.aim,5);}
 assert.equal(g.view.lock,lock);assert.equal(g.view.zone,1);
 await host.shot('01-Helm');await l.shot('02-Lookout');
 for(const [w,h] of [[800,520],[960,600],[1280,720],[1920,1080],[1440,810]])await sizeCheck(g,w,h);
 await focusOrder(g);await g.shot('03-Match');
 save('Signal visible at both posts without changing gunner selection');
 const sent=g.orders.length;
 await g.page.keyboard.down('Space');await host.key('f');await text(host,'#secondary',/Order volley/);
 await g.page.locator(match).waitFor({state:'detached'});await g.page.bringToFront();await g.page.keyboard.up('Space');
 await until(()=>!l.view.focus,'lookout ignored hold');
 assert.equal(g.orders.length,sent,'a removed action activated another command');assert.equal(g.view.zone,1);
 assert.equal(await g.page.evaluate(()=>document.activeElement.id),'tray');
 await g.shot('04-Withdrawn');save('Hold while Space held removed the focused row; no command escaped');
 await host.key('f');await g.page.waitForSelector(match);await text(host,'#secondary',/Hold fire/);
 await g.key('ArrowLeft');await focusOrder(g);await g.key('Enter');
 await text(g,'#guide',/Matched.*Fore curtain.*K close/);await text(g,'#sector',/Fore curtain/);await g.shot('05-Aligned');
 assert.equal(g.view.lock,id);assert.equal(g.view.explicit,id);assert.equal(g.view.zone,5);assert.equal(g.view.kind,0);
 await g.key('k');await g.page.locator('#tray').waitFor({state:'hidden'});
 await l.key('k');await l.page.click(match);await text(l,'#guide',/Matched.*K close.*L intercept/);await l.key('k');
 assert.equal(l.view.zone,5);assert.equal(l.view.explicit,id);
 await until(()=>host.view.tick-start>=90,'three seconds silent');
 for(const q of team){assert.equal(q.view.ammo,70);assert.equal(q.launches.size,0);assert(!q.orders.includes('primary'));}
 assert.equal(rival.view.wounds.length,0);save('Keyboard and pointer accepted the order. Neither spent ammunition or fired');
 await g.key('Space');await text(g,'#readiness',/69 rounds/);await text(rival,'#log',/damaged/);
 await text(host,'#log',/hit/);await g.shot('06-Fired');await rival.shot('07-Torn');
 for(const q of team)assert.equal(q.view.ammo,69);
 assert.equal(g.orders.filter(x=>x==='primary').length,1);assert.equal(host.launches.size,1);
 assert.equal(rival.view.wounds.length,1);assert.equal(rival.view.wounds[0][1],5);
 save('One Space, one round and one real fore-curtain wound');
 await host.key('f');await text(host,'#secondary',/Order volley/);await text(g,'#guide',/Arrows trim/);
 assert.equal(g.view.lock,id);assert.equal(g.view.zone,5);assert.equal(g.view.focus,0);
 await host.key('Escape');await host.page.click('#leave');await Promise.all(players.map(q=>q.page.waitForSelector('#menu:visible')));
 assert.deepEqual(errors,[]);save('Hold preserved manual lock; host left; all four back at menu');
}catch(e){
 for(const q of players)if(await q.page.locator('#game').isVisible()){
  await q.shot('Fault-'+q.name);console.log(q.name,q.view,await q.page.locator('#guide').textContent());
 }
 errors.push(e.message);throw e;
}finally{
 writeFileSync(dir+'watch.json',JSON.stringify({errors,stages,sizes,orders:Object.fromEntries(players.map(p=>[p.name,p.orders]))},null,2));
 await browser.close();
}
