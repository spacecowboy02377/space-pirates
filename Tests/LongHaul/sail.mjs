// Real Playwright gestures against the fresh 04.5 executable. No page or socket writes.
import assert from 'node:assert/strict';
import {existsSync,writeFileSync} from 'node:fs';
import {join,dirname,basename} from 'node:path';
import {fileURLToPath} from 'node:url';
import {setTimeout as wait} from 'node:timers/promises';
import {gzipSync} from 'node:zlib';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
import switches from '../../Playtest/node_modules/playwright-core/lib/server/chromium/chromiumSwitches.js';

const phase=process.argv[2], profile=process.cwd(), root=dirname(dirname(profile)), out=join(root,phase);
assert.equal(dirname(root),fileURLToPath(new URL('../../Evidence/LongHaul',import.meta.url)));
assert.equal(basename(profile),phase);assert.equal(process.env.TEMP,join(profile,'tmp'));assert.equal(process.env.USERPROFILE,join(profile,'home'));
assert(['iron','gold','quiet','crew'].includes(phase));
const origin='http://127.0.0.1:39751', bridge='ws://127.0.0.1:39751/flight';
const report={phase,ok:false,errors:[],warnings:[],sockets:0,starts:[],keys:[],actions:[],photos:[],rosters:[],events:[],shots:[],cuts:[],purchases:[]};
const trace=[],start=performance.now(),now=()=>Math.round(performance.now()-start);
const fault=e=>{if(report.errors.length<8)report.errors.push(String(e).slice(0,650));};
const clean=()=>assert.equal(report.errors.length,0,report.errors.join('; '));
let page,v=null,seq=0,round=0;
const args=['--mute-audio','--use-fake-device-for-media-stream','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--no-pings','--disable-sync'];
// Keep the browser's sandbox and protections, including defaults that Playwright otherwise turns off.
const keep=['--disable-background-networking','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows','--disable-component-update','--disable-renderer-backgrounding','--disable-dev-shm-usage'];
const ignoreDefaultArgs=switches.chromiumSwitches(false).filter(s=>(s.startsWith('--disable-')&&!keep.includes(s))||s.startsWith('--unsafely-')||s.startsWith('--password-store=')||s==='--use-mock-keychain');
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER,headless:true,chromiumSandbox:true,ignoreDefaultArgs,args});
const unique=new Set();
const select=(o,keys)=>Object.fromEntries(keys.split(' ').map(k=>[k,o[k]]));
const speed=s=>Math.hypot(s.v.x,s.v.y,s.v.z);
const dist=(a,b)=>Math.hypot(a.p.x-b.p.x,a.p.y-b.p.y,a.p.z-b.p.z);
const bank=()=>({...select(v.h,'credits contract'),...select(v.s,'design level rig plates crawl')});
const team=(id=v.s.id)=>v.w.people.filter(p=>p.ship===id&&!p.exiled);
const ship=id=>v.w.ships.find(s=>s.id===id);
const node=id=>v.w.nodes.find(n=>n.id===id);
const compact=(s)=>select(s,'id design leader order mode nav focus throttle pitch special protection hull air pressure ammo combat docked cargo gold p v f rig level plates crawl claims ai');
function observe(ws){
  report.sockets++;
  if(ws.url()!==bridge)fault(ws.url());
  ws.on('socketerror',fault);
  ws.on('framereceived',({payload})=>{
    try{
      const x=JSON.parse(payload),w=x.world,u=x.ui;
      if(!w){v=null;return;}
      assert(!x.online&&!x.channels&&w.people.filter(p=>!p.bot).length===1);
      const h=w.people.find(p=>p.id===x.id),s=w.ships.find(s=>s.id===h.ship);
      v={w,u,h,s,f:w.frame,paused:x.paused,notice:x.notice,ms:now(),seq:++seq};
      for(const [type,rows] of [['shots',w.shots],['events',w.events]])for(const row of rows){
        const k=`${round}:${type}:${row.id}`;
        if(!unique.has(k)){unique.add(k);report[type].push({round,seen:v.f,...row});}
      }
      trace.push({r:round,f:v.f,ms:v.ms,paused:v.paused,notice:v.notice,s:compact(s),h:select(h,'room x z aboard mine hp credits contract progress rank gun delay'),
        ui:select(u,'tab locked distance bearingLabel canPilot windZ speed sail warning activity fraction readiness advice route primary secondary details target'),
        fleet:w.ships.filter(t=>t.id!==s.id).map(t=>({...compact(t),range:dist(s,t)})),
        crew:team().map(p=>[p.id,p.room,p.slot,p.walk,p.job,p.delay]),
        seams:w.nodes.filter(n=>n.id===h.mine||n.id===u.locked||n.owner||n.cool>0).map(n=>select(n,'id owner progress cool gold worth duration p')),
        holes:w.holes.map(b=>select(b,'ship id zone loss done worker install open inside')),shots:w.shots.map(b=>b.id)});
    }catch(e){fault(e);}
  });
}
function input(what){report.keys.push({r:round,f:v?.f,ms:now(),what});}
async function key(k){assert.notEqual(k.toLowerCase(),'v');input(k);await page.keyboard.press(k);}
async function button(k){input('click '+k);await page.locator(`#choices button[data-key="${k}"]`).click();}
async function until(check,label,ms=8500){
  const end=performance.now()+ms;
  while(!check()){clean();if(performance.now()>end)throw Error('Timeout: '+label+' at '+v?.f);await wait(15);}
  clean();
}
const ticks=async n=>{const f=v.f;await until(()=>v.f>=f+n,`+${n} ticks`,Math.max(6500,n*45));};
const see=(selector,hasText)=>page.locator(selector).filter({hasText}).first().waitFor({state:'visible'});
async function hold(k,fn,label){input('down '+k);await page.keyboard.down(k);try{await until(fn,label,5000);}finally{input('up '+k);await page.keyboard.up(k);}}
async function snap(name,photo=true){
  const p={name,ms:now(),r:round,f:v?.f,...(v?{bank:bank(),h:select(v.h,'room x z aboard mine hp progress'),ship:compact(v.s),lock:v.u.locked,notice:v.notice,activity:v.u.activity,advice:v.u.advice,route:v.u.route}:{}),photo};
  p.visible=await page.evaluate(()=>Object.fromEntries(['crewLabel','count','note','wallet','berth','advice','detail','target','dist','pilot','speeds','meterText','alarm','readiness','log','toast','guide','primary','secondary','sheet','choices','pauseTip'].map(k=>[k,document.getElementById(k)]).filter(([_,e])=>e&&e.getClientRects().length).map(([k,e])=>[k,e.innerText])));
  if(photo){const f=join(out,name+'.png');assert(!existsSync(f));await page.screenshot({path:f,timeout:12000});report.photos.push(name+'.png');}
  p.after=v?.f;report.actions.push(p);console.log(name,p.f,p.visible.wallet??p.visible.count,p.visible.target??'',p.visible.advice??'');
  return p;
}
async function launch(n,raid,photo=true){
  round++;
  await page.click('[data-mode="solo"]');await page.click('[data-design="2"]');await page.click(`[data-raid="${+raid}"]`);
  const count=async()=>parseInt(await page.innerText('#count'));
  const old=await count(),step=n>=old?1:-1;
  for(let i=old;i!==n;i+=step)await page.click(`[data-count="${step}"]`);
  if(n===3||n===12)await page.click(`[data-count="${n===3?-1:1}"]`);
  assert.equal(await count(),n);
  if(photo)await snap('01-crew-'+n);
  input('launch '+n);await page.click('#launch');
  await page.locator('#game:visible, #note.bad:visible').first().waitFor({timeout:60000});
  assert(await page.isVisible('#game'),await page.innerText('#note'));
  await see('#berth',/helm/i);await until(()=>v?.f>0,'live world');
  await page.waitForFunction(()=>Number(document.querySelector('#sky').dataset.calls)>0);
  const render=await page.evaluate(()=>{const c=document.querySelector('#sky'),gl=c.getContext('webgl2');return {live:!!gl&&!gl.isContextLost(),calls:+c.dataset.calls,tris:+c.dataset.tris,craft:+c.dataset.craft,size:[c.width,c.height]};});
  assert(render.live&&render.tris>0&&render.craft>0);
  assert.equal(v.s.design,2);assert.equal(v.w.raiders,raid);assert.equal(v.h.room,1);
  const roster=team().map(p=>select(p,'id rank bot name room slot'));
  assert.equal(roster.length,n);assert.equal(roster.filter(p=>p.bot).length,n-1);assert.equal(roster.filter(p=>p.rank===1).length,2);
  report.starts.push({round,n,raid,render,roster,bank:bank(),cargo:v.s.cargo,gold:v.s.gold,progress:v.h.progress,ship:v.s.id,ships:v.w.ships.map(compact)});
  console.log('Solo launch',n,raid,bank());
}
async function leave(){
  report.final=bank();await key('Escape');await until(()=>v?.paused,'pause');await page.click('#leave');await page.locator('#menu').waitFor();await until(()=>!v,'released');
}
async function crew(){
  for(let n=4;n<=11;n++){
    await launch(n,true,false);
    await key('j');await see('#sheet',/Crew/i);await until(()=>v.u.tab===5,'crew tab');
    const rows=await page.locator('#choices button[data-key^="pick:"]').allTextContents();assert.equal(rows.length,n);
    if(n===4||n===11)await snap(`crew-${n}`);
    await key('j');await key('2');await until(()=>v.h.room===0,'lower deck');await key('p');await until(()=>/helm/i.test(v.notice),'P blocked below');
    assert.equal(v.s.nav,0);assert.equal(v.u.canPilot,false);const denied=v.notice;
    if(n===11){await see('#toast',/take the helm/i);await snap('helm-only');}
    await key('1');await until(()=>v.h.room===1,'back at helm');
    const rival=v.u.locked;await key('f');await until(()=>v.s.focus===rival&&v.s.ammo<70,'hired hands fire');
    await ticks(28);
    const seats=team().filter(p=>p.bot&&p.room===3).map(p=>[p.id,p.slot]);
    const rounds=70-v.s.ammo;await key('f');await until(()=>v.s.focus===0,'hold');
    await key('n');await until(()=>!!node(v.u.locked),'ore selected');await key('Enter');await until(()=>v.s.nav===v.u.locked&&v.s.throttle>.2,'course');
    await hold('a',()=>v.s.nav===0,'manual helm cancels');const persists=v.s.throttle;
    await key('c');await until(()=>v.s.throttle===0,'brake');
    report.rosters.push({n,rows,denied,seats,rounds,persists,braked:v.s.throttle});console.log('Crew total',n,'seats',seats.length,'rounds',rounds);
    await leave();
  }
}
async function stall(which){
  if(v.h.room!==5){
    await key('g');await until(()=>v.h.room===5,'market');
    await hold('w',()=>v.h.z>=3.1,'approach stalls');
  }
  const right=which==='factor';
  await hold(right?'d':'a',()=>right?v.h.x>5.55:v.h.x< -5.55,'walk to '+which);
  await until(()=>v.u.useLabel.toLowerCase()===which,'stall label');
  await see('#readiness',new RegExp(which,'i'));
}
async function sign(id){
  const prior=bank();await button('quest:'+id);await until(()=>v.h.contract===id,'contract signed');
  assert.equal(v.h.progress,0);assert.equal(v.h.credits,prior.credits);await see('#choices',/Signed/i);
}
async function buy(id){
  const before=bank(),field=['crawl','plates','rig','level'][id],cost=[155,110,135,165][id];
  await button('buy:'+id);await until(()=>Number(v.s[field])===Number(before[field])+1,'fitted '+field);
  assert.equal(v.h.credits,before.credits-cost);await see('#wallet',new RegExp('^'+v.h.credits+' cr','i'));
  report.purchases.push({frame:v.f,field,cost,before,after:bank()});
}
async function cast(){await key('o');await until(()=>!v.s.docked&&v.h.room===1&&v.u.tab===0,'cast off');}
async function dock(){await key('o');await until(()=>v.s.docked&&v.u.tab===6,'docked');await see('#alarm',/serviced/i);}
async function logBook(name){
  await key('F1');await button('tab:8');await see('#sheet',/Voyage log/i);
  await see('#choices',/Your share/i);
  await page.locator('#choices .row').filter({hasText:/Your share/i}).scrollIntoViewIfNeeded();
  const log=await snap(name);await key('u');await until(()=>v.u.tab===6,'Trade');return log.visible.choices;
}
async function cut(id,pause=false){
  const n=node(id),before=bank(),cargo=v.s.cargo,gold=v.s.gold,job=n.gold?2:1;
  assert.equal(before.contract,job);assert.equal(v.u.locked,id);
  await until(()=>v.u.distance<=54&&speed(v.s)<=6&&v.s.nav===0,'braked inside tether',26000);
  const startedAt=now();await key('m');await until(()=>v.h.mine===id&&node(id).progress>0,'mining');
  const firstFrame=v.f-Math.round(node(id).progress*30),startRange=v.u.distance, startSpeed=speed(v.s);
  await see('#meterText',n.gold?/extract gold/i:/extract iron/i);
  await until(()=>node(id).progress>=n.duration*.29,'cutter advancing',24000);
  await snap(n.gold?'08-gold-cut':'04-iron-cut');
  let pauseMs=0;
  if(pause){
    await key('Escape');await until(()=>v.paused,'paused mid-cut');const f=v.f,progress=node(id).progress,seq=v.seq,t=now();
    await until(()=>v.seq>seq&&now()-t>900,'new paused snapshot',4300);assert.equal(v.f,f);assert.equal(node(id).progress,progress);
    pauseMs=now()-t;report.pause={f,progress,pauseMs,afterFrame:v.f,afterProgress:node(id).progress};
    await key('Escape');await until(()=>!v.paused,'resume');
  }
  await until(()=>v.h.mine===0,'cut complete',n.duration*1200);
  assert.equal(v.h.progress,1);assert.equal(v.h.credits,before.credits);assert.equal(v.s.cargo,cargo+(n.gold?0:n.worth));assert.equal(v.s.gold,gold+(n.gold?n.worth:0));
  const event=v.w.events.find(e=>e.ship===v.s.id&&e.text.includes('secured')&&e.text.includes(n.worth+' cr'));
  assert(event);assert.equal(event.frame-firstFrame,n.duration*30);assert(node(id).cool>88);assert.equal(v.s.nav,0);assert.equal(v.s.throttle,0);
  report.cuts.push({id,worth:n.worth,seconds:n.duration,firstFrame,paidToHoldAt:event.frame,ticks:event.frame-firstFrame,pauseMs,elapsedMs:now()-startedAt,startRange,startSpeed,cargo,gold,credits:before.credits,afterOre:v.s.cargo,afterGold:v.s.gold});
  await see('#wallet',new RegExp((v.s.cargo+v.s.gold)+' hold','i'));await snap(n.gold?'09-gold-secured':'05-iron-secured');
}
async function returnHome(){await key('p');await until(()=>v.u.locked===-1&&v.u.distance<=98,'inside port',26000);}
async function settle(name){
  const before=bank(),sale=v.s.cargo+v.s.gold,combat=v.s.combat;
  assert.equal(v.h.progress,1);assert.equal(combat,0);assert(sale>0);
  await dock();assert.equal(v.s.cargo+v.s.gold,0);assert.equal(v.h.contract,0);assert.equal(v.h.progress,0);assert.equal(v.h.credits,before.credits+sale+175);
  assert.equal(v.s.ammo,70);assert.equal(v.s.hull,100);assert.equal(v.s.air,100);assert.equal(v.s.pressure,100);assert.equal(v.s.flares,6);
  const paidAt=v.f,after=bank();await see('#wallet',new RegExp('^'+after.credits+' cr','i'));
  const receipt=await logBook(name);report.settlement={before,sale,paidAt,after,receipt};
  assert.match(receipt,new RegExp('Your share '+sale+' · Contract 175 cr','i'));
}
async function fightHome(){
  await until(()=>v.s.combat>0,'rival interrupted homeward run',18000);
  await key('o');await until(()=>/combat/i.test(v.notice),'dock refusal');
  assert(!v.s.docked);assert.equal(v.h.progress,1);await see('#detail',/lockout/i);await snap('06-port-locked');
  await key('c');await key('t');await until(()=>!!ship(v.u.locked)&&v.u.distance<500,'nearby raider');
  const target=v.u.locked,enemy=()=>ship(target);const hp=enemy().hull;
  assert(report.shots.some(b=>b.owner===target&&b.target===v.s.id));
  await key('f');await until(()=>v.s.focus===target,'signal gunners');
  if(v.s.special===0){await key('Space');await until(()=>v.s.special>0,'lance fired');}
  await ticks(12);await snap('07-return-fire');
  const deadline=v.f+1800;let manual=0;
  while(enemy()&&enemy().mode<3&&v.f<deadline){
    if(v.s.mode!==0){await ticks(10);continue;}
    if(v.u.locked!==target)break;
    if(v.h.room!==1){await key('1');await until(()=>v.h.room===1,'helm');}
    if(v.s.special===0){await key('Space');await ticks(4);continue;}
    const side=Math.abs(Math.sin(v.u.bearing*Math.PI/180));
    if(side<.45){
      await hold('a',()=>v.u.locked!==target||Math.abs(Math.sin(v.u.bearing*Math.PI/180))>.83,'present broadside');continue;
    }
    if(enemy().mode===0&&v.s.focus!==target){await key('f');await ticks(4);continue;}
    if(enemy().mode===1||v.w.holes.filter(b=>b.ship===v.s.id&&b.open).length>=1){
      await key('4');await until(()=>v.h.room===3,'captain battery');
      for(let i=0;i<4&&v.u.locked===target;i++){
        if(v.s.postReady[v.h.slot]<=v.f&&v.h.delay===0&&!v.u.sightNote&&!v.u.sightWarning){
          const ammo=v.s.ammo;await key('Space');await ticks(4);if(v.s.ammo<ammo)manual++;break;
        }
        await key('4');await ticks(3);
      }
      await key('1');await until(()=>v.h.room===1,'back at helm');
    }
    await ticks(10);
  }
  console.log('Return battle',target,enemy()?.mode,enemy()?.hull,v.s.cargo,manual);
  assert(enemy()&&[3,4].includes(enemy().mode));assert.equal(v.s.cargo,84+Math.floor((105+55)/4));
  report.fight={target,hp,mode:enemy().mode,manual,ship:compact(v.s),end:v.f};
  await key('p');await until(()=>v.u.locked===-1&&v.u.distance<=99,'port again');await key('h');await see('#sheet',/Repairs/i);await snap('08-watch-repair');
  await key('u');await see('#sheet',/Trade/i);await snap('09-lockout-after-salvage');
  await until(()=>v.s.combat<=0,'combat lock expires',45000);report.fight.clearedAt=v.f;
}
async function contest(id){
  await until(()=>v.u.distance<=54&&speed(v.s)<5&&v.s.nav===0,'arrive at claimed seam');
  const who=node(id).owner;assert(who>0&&who!==v.s.id);
  await key('m');await until(()=>/already claimed/i.test(v.notice),'claim refusal');
  await see('#toast',/already claimed/i);await snap('03a-claim-refused');
  assert.equal(v.h.mine,0);assert.equal(v.h.credits,250);
  await key('n');await until(()=>v.u.locked!==id,'next ore');await key('Tab');await see('#sheet',/Chart/i);
  const next=v.u.locked;await snap('03b-next-ore');await key('Tab');
  await key('t');await until(()=>v.u.locked===who,'rival at seam');await until(()=>node(id).progress>=7,'late claim',10000);
  const firedAt=v.f,abandoned=node(id).progress;await key('Space');await until(()=>v.s.special>0,'stock lance');
  await until(()=>node(id).owner===0,'rival left the cutter');assert.equal(node(id).cool,0);
  report.contest={id,who,next,gold:node(next).gold,firedAt,abandoned,released:v.f,progress:node(id).progress,enemy:compact(ship(who))};
  await key('n');await until(()=>v.u.locked===id,'reacquire freed seam');await snap('03c-reclaimed');
}
async function iron(){
  const raid=phase==='iron';await launch(3,raid);assert.equal(v.h.credits,250);await dock();await stall('factor');await sign(1);await snap('02-factor');
  await cast();await key('n');await until(()=>node(v.u.locked)?.worth===84,'closest iron');const iron=v.u.locked;
  await key('Enter');await until(()=>v.s.nav===iron,'on course');await snap('03-outbound',false);
  if(raid)await contest(iron);
  await cut(iron,true);await returnHome();if(raid)await fightHome();
  await settle('10-iron-receipt');await stall('shipwright');await snap('11-shipwright');
  await buy(3);await buy(3);await buy(2);await snap('12-coils-weave');
  await stall('factor');await sign(2);await snap('13-gold-signed');await leave();
}
async function capture(){
  const id=v.u.locked,target=()=>ship(id);
  const initial=target();assert.equal(initial.design,5);
  const roster=()=>v.w.people.filter(p=>!p.exiled&&(p.ship===id||p.ship===v.s.id)).map(p=>select(p,'id name rank ship hp bot'));
  const before=roster();
  await key('k');await button('area:4');await see('#sector',/ion drive/i);await key('k');
  await key('Space');await until(()=>target().mode===1,'rival disabled');await see('#detail',/disabled/i);
  const impact=v.w.holes.find(b=>b.ship===id&&b.zone===4),bolt=report.shots.find(b=>b.kind===4&&b.owner===v.s.id&&b.target===id);
  assert(bolt&&Math.abs(bolt.damage-42*(1+.08*v.s.level))<.001);assert(impact&&Math.abs(impact.loss-bolt.damage)<.001);
  await snap('03-coils-disable-drive');await key('Enter');await until(()=>v.u.distance<61,'boarding distance',16000);
  const land=performance.now();await key('b');await until(()=>v.h.aboard===id,'board');
  const fired=[];
  await wait(Math.max(0,420-(performance.now()-land)));
  for(let i=0;i<7&&target().mode!==2;i++){
    const t=performance.now();fired.push(Math.round(t-land));await key('f');
    await wait(Math.max(0,745-(performance.now()-t)));assert(v.h.hp>0,'captain down');
  }
  await see('#primary',/Review terms/i);await key('Space');await see('#choices [data-key="accept"]',/Accept/i);
  const decision=await snap('04-accept-full-crew');await button('accept');await until(()=>target().mode===5,'accepted');
  await see('#primary',/Assign captain/i);assert.equal(v.s.cargo,initial.cargo+105);assert.equal(v.h.progress,0);
  const after=roster(),appoint=page.locator('#choices button[data-key^="appoint:"]');
  await appoint.waitFor();const pin=await appoint.getAttribute('data-key'),[,who,prize]=pin.split(':').map(Number);
  assert.equal(prize,id);assert(who<0);const hire=team().find(p=>p.id===who);assert(hire.bot&&hire.rank===1);
  await snap('05-nominee');await button(pin);await until(()=>target().leader===v.s.id&&target().mode===0&&target().order===v.s.id,'appointed');
  assert(team(id).find(p=>p.id===who&&p.rank===2&&p.room===1));
  report.capture={id,initial,impact,bolt,fired,before,decision:decision.visible.choices,after,who,appointed:roster(),at:v.f,hold:v.s.cargo};
  await key('j');await see('#sheet',/Crew/i);await see(`#choices button[data-key^="command:${id}:"]`,/Recall/i);
  await snap('06-fleet-recall');await button('release:'+id);await until(()=>target().order===0&&target().nav===0,'release');
  assert.equal(target().leader,v.s.id);await key('j');return id;
}
async function order(escort,to){
  if(v.u.tab!==5){await key('j');await until(()=>v.u.tab===5,'crew');}
  const row=`command:${escort}:${to}:${v.s.id}`;await button(row);await until(()=>ship(escort).order===to,'fleet order');
  assert.equal(ship(escort).nav,to);assert.equal(ship(escort).leader,v.s.id);
}
async function gold(){
  await launch(12,true);assert.equal(v.h.contract,2);assert.equal(v.s.level,2);assert.equal(v.s.rig,1);assert.equal(v.h.progress,0);
  await key('u');await see('#choices',/Gold run/i);await snap('02-restored');await key('u');
  const escort=await capture();const ally=()=>ship(escort);
  await key('Tab');await see('#sheet',/Chart/i);
  const deposits=page.locator('#choices button[data-key^="target:"]').filter({hasText:/Gold.*20s/i});
  const id=Number((await deposits.first().getAttribute('data-key')).split(':')[1]);
  await button('target:'+id);await until(()=>v.u.locked===id,'gold on chart');await see('#target',/Gold/i);
  assert(node(id).gold&&node(id).worth===185);
  await order(escort,id);const start={order:v.f,range:dist(ally(),node(id)),s:compact(ally())};
  await snap('07-order-gold');await key('j');await key('Enter');await until(()=>v.s.nav===id,'pilot to gold');
  await ticks(24);await key('2');await until(()=>v.h.room===0,'lower deck while sailing');
  await key('p');await until(()=>/helm/i.test(v.notice),'reject course below deck');
  await see('#toast',/helm/i);assert.equal(v.s.nav,id);assert.equal(v.u.canPilot,false);
  const off=await snap('07b-pilot-continues');await ticks(27);assert.equal(v.s.nav,id);assert(v.u.distance<Number.parseFloat(off.visible.dist));
  await key('1');await until(()=>v.h.room===1,'helm');
  await cut(id);
  const arrival={frame:v.f,range:dist(ally(),node(id)),s:compact(ally())};
  assert(arrival.range<55);assert.equal(ally().order,0);assert.equal(ally().nav,0);
  await key('p');await until(()=>v.u.locked===-1&&v.s.nav===-1,'set home course');await order(escort,-1);
  await snap('10-order-home');await key('j');
  await until(()=>v.u.distance<=98&&v.s.combat===0,'flagship home',32000);
  await until(()=>ally().order===0&&ally().nav===0&&v.w.events.some(e=>e.ship===escort&&/Clear of Anchorage/i.test(e.text)),'escort serviced',22000);
  const home={frame:v.f,range:dist(ally(),{p:v.u.port}),s:compact(ally())};
  assert(home.range<=99);assert.equal(ally().leader,v.s.id);assert.equal(ally().docked,false);
  report.escort={escort,id,start,arrival,home};
  await settle('11-gold-receipt');const balance=v.h.credits;
  await cast();await dock();assert.equal(v.h.credits,balance);assert.equal(v.s.cargo+v.s.gold,0);
  await stall('shipwright');await buy(3);await buy(2);await buy(0);if(v.h.credits>=110)await buy(1);
  await see('#choices',/Fitted/i);await snap('12-mature-fittings');
  assert.equal(await page.locator('#choices [data-key="buy:3"]').count(),0);
  assert.equal(await page.locator('#choices [data-key="buy:0"]').count(),0);
  await leave();
}
async function play(){
  if(phase==='crew')return crew();
  if(phase==='iron'||phase==='quiet')return iron();
  if(phase==='gold')return gold();
  throw Error('Unknown route');
}
try{
  report.browser=browser.version();
  const ctx=await browser.newContext({viewport:{width:1600,height:900},permissions:[],serviceWorkers:'block',acceptDownloads:false});
  await ctx.route('**/*',route=>{const req=route.request();if(new URL(req.url()).origin===origin&&req.method()==='GET')return route.continue();fault(req.url());return route.abort();});
  await ctx.routeWebSocket(url=>url.href!==bridge,ws=>{fault(ws.url());return ws.close();});
  page=await ctx.newPage();page.setDefaultTimeout(7200);
  page.on('websocket',observe);page.on('pageerror',fault);page.on('requestfailed',r=>fault(r.url()));
  page.on('response',r=>{if(!r.ok())fault(r.status()+' '+r.url());});
  page.on('console',m=>{if(m.type()==='error')fault(m.text());else if(m.type()==='warning'&&report.warnings.length<5)report.warnings.push(m.text().slice(0,300));});
  await page.goto(origin+'/');await page.locator('#launch:enabled').waitFor();await page.click('#menu .sound');
  await play();clean();assert.equal(report.sockets,1);report.ok=true;
}catch(e){fault(e);console.log(e.stack);if(page&&!page.isClosed()){await snap('investigation').catch(fault);console.log((await page.locator('body').innerText()).slice(0,2100));}process.exitCode=1;}
finally{
  await browser.close();report.frames=trace.length;report.elapsedMs=now();
  writeFileSync(join(out,'play.json'),JSON.stringify(report,null,2)+'\n',{flag:'wx'});
  writeFileSync(join(out,'frames.json.gz'),gzipSync(JSON.stringify(trace)),{flag:'wx'});
}
