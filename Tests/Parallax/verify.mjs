import assert from 'node:assert/strict';
import { Readout } from '../../Playtest/src/hud.js';
import { Ocean } from '../../Playtest/src/stage.js';
import { Vessel } from '../../Playtest/src/ships.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import { surface, cameraProbe } from './sink.mjs';

const v=p=>new T.Vector3(p.x,p.y,p.z);
const fix=n=>Number(n.toFixed(3));
const len=p=>fix(Math.hypot(p.x,p.y));
const close=(a,b,t=.002)=>Math.abs(a-b)<t;
const side=(x,t=.001)=>Math.abs(x)<t?0:Math.sign(x);
const angle=(a,b)=>Math.atan2(Math.sin(a-b),Math.cos(a-b));
const toDeg=180/Math.PI;
const faction=s=>s.leader||s.id;
// Check the public hull id and the exact, available name for each display width.
function plate(s,width=20){
 const tag=`#${s.id}`,room=width-tag.length-1;
 if(room<1)return tag;
 const name=s.name==='Secondhand Ghost'&&s.name.length>room?'Ghost':s.name;
 const cells=t=>[...t].reduce((n,ch)=>n+(/[DHMNQWmw]/.test(ch)||ch.charCodeAt(0)>127?2:1),0);
 if(cells(name)<=room)return tag+' '+name;
 let cut=name;while(cut.length&&cells(cut)>=room)cut=cut.slice(0,-1);
 return cut?tag+' '+cut.trimEnd()+'…':tag;
}

function chart(check,w,u,home,display,info,hand){
 const distance=s=>v(s.p).distanceTo(v(home.p));
 const nearest=(a,b)=>distance(a)-distance(b);
 const vessels=w.ships.filter(s=>s!==home&&!s.docked&&![3,4].includes(s.mode)).sort(nearest);
 const ores=w.nodes.filter(n=>n.cool<=0).sort(nearest);
 const expected=[{id:-1,p:u.port,name:'Anchorage'},...vessels,...ores];
 const rows=display.rows.filter(r=>r.key.startsWith('target:'));
 check('chart order, eligibility and IDs',rows.length===expected.length&&rows.every((r,i)=>r.key===`target:${expected[i].id}`),info);
 check('chart highlight follows lock',rows.filter(r=>r.selected).length===(u.spent?0:1)&&rows.every(r=>r.selected===(r.key===`target:${u.locked}`)),info);
 check('chart name, affiliation and slant range',rows.every((r,i)=>{
  const target=expected[i];if(!target)return false;
  const title=target.id===-1?'Anchorage':target.design?plate(target):`${target.gold?'Gold':'Iron'} · ${target.id} / ${target.duration}s`;
  return r.text===title&&r.sub.startsWith('Ally')===!!(target.design&&faction(target)===faction(home))&&Math.abs(parseInt(r.sub.replace('Ally',''))-distance(target))<=.501;
 }),info);
 const course=display.rows.find(r=>r.key.startsWith('course:'));
 const pilot=hand.rank===2&&hand.room===1&&hand.hp>0&&!hand.exiled&&home.mode===0&&!home.docked&&!(home.leader&&home.order)&&!u.spent;
 check('helm authority is required to chart a course',pilot===u.canPilot,info);
 check('course action matches lock, not earlier route',!pilot?!course:course?.text===(home.nav===u.locked?'Disengage pilot':'Sail to '+(w.ships.some(s=>s.id===u.locked)?plate(w.ships.find(s=>s.id===u.locked),13):u.target)),info);
}

function radar(check,w,u,home,display,native,info,expected){
 const ring=display.ring,nativeRing=native.pins.find(b=>b.width===14);
 if(u.spent){check('spent deposit no false pin',!ring&&!nativeRing,info);return;}
 const locked=w.ships.find(b=>b.id===u.locked), ore=w.nodes.find(n=>n.id===u.locked);
 const ally=locked&&faction(locked)===faction(home);
 const color=locked?(ally?'#68fcda':'#ff836c'):ore?(ore.gold?'#f5bd5c':'#9fbcca'):'#72deb9';
 const tint=locked?(ally?'aqua':'danger'):ore?(ore.gold?'gold':'muted'):'aqua';
 check('one ring, correct friendly/hostile/neutral colors',display.rings===1&&ring.color===color&&nativeRing?.color===tint&&!!u.friendly===!!ally,info);
 const horizontal=Math.hypot(info.x,info.z);
 for(const [client,b,scale] of [['Flight',ring,.136],['Native',nativeRing,.13]]){
  if(horizontal>.05)check(`${client} bow-up pin bearing`,!!b&&Math.abs(angle(Math.atan2(b.x,-b.y),expected))*toDeg<.05,{...info,b});
  if(info.range<=600)check(`${client} local pin radius`,!!b&&close(len(b),Math.min(74,horizontal*scale),.005),{...info,b});
  else check(`${client} distant lock stays on rim`,!!b&&close(len(b),74,.01),{...info,radius:b&&len(b)});
 }
 const port=display.pins.find(b=>b.color==='#72deb9'),nativePort=native.pins.find(b=>b.width===8);
 if(v(home.p).distanceTo(v(u.port))>600&&u.locked!==-1){
  check('Flight distant port stays on rim',!!port&&close(len(port),74,.01),{...info,radius:port&&len(port)});
  check('Native distant port stays on rim',!!nativePort&&close(len(nativePort),74,.01),{...info,radius:nativePort&&len(nativePort)});
 }
}

export function verify(packets){
 const hud=surface(Readout), lens=cameraProbe(Ocean,Vessel,T);
 const faults=new Map(), counts={}, samples=[], turns=[], transitions=[], drag=[];
 function check(contract,ok,example){
   counts[contract]=(counts[contract]??0)+1;
   if(ok)return;
   if(!faults.has(contract))faults.set(contract,{contract,count:0,example});
   faults.get(contract).count++;
 }
 for(const p of packets){
  const {ui:u,world:w,name,native}=p, hand=w.people.find(x=>x.id===p.id), home=w.ships.find(x=>x.id===hand.ship);
  const lock=w.ships.find(x=>x.id===u.locked),ore=w.nodes.find(x=>x.id===u.locked),point=lock?.p??ore?.p??u.port;
  const observed=hud.paint(p,home,hand), nativeRing=native.pins.find(b=>b.width===14), ring=observed.ring;
  const forward=v(home.f),up=v(home.p).normalize(),right=up.clone().cross(forward).normalize(), d=v(point).sub(v(home.p));
  const x=d.dot(right),z=d.dot(forward),range=d.length(), id=`${home.design}/${name}`;
  const expected=Math.atan2(x,z), info={id,lock:u.locked,range:fix(range),x:fix(x),z:fix(z)};
  check('sample point',v(u.point).distanceTo(v(point))<.001&&u.ship===home.id,info);
  check('lock range',close(u.distance,range)&&observed.distance===`${Math.round(range)} m`,info);
  check('bearing',Math.abs(angle(u.bearing/toDeg,expected))*toDeg<.02,{...info,bearing:u.bearing});
  const height=v(point).length()-v(home.p).length();
  check('radial altitude and HUD sign',close(u.height,height)&&observed.details.endsWith(Math.abs(height)>4?`${height<0?'−':'+'}${Math.round(Math.abs(height))} m`:u.details),info);
  if(Math.abs(x)>1)check('port/starboard text',observed.bearing.startsWith(x<0?'Port':'Starboard')&&observed.bearing.endsWith(Math.round(Math.abs(u.bearing))+'°'),info);
  check('lock identity on HUD',observed.target===(lock?plate(lock):(ore?`${ore.gold?'Gold':'Iron'} · ${ore.id}`:'Anchorage'))&&observed.own===home.name,info);
  check('wind sign',close(observed.wind[0],33*v(u.wind).dot(right))&&close(observed.wind[1],-33*v(u.wind).dot(forward)),info);
  if(u.tab===1)chart(check,w,u,home,observed,info,hand);
  radar(check,w,u,home,observed,native,info,expected);
  if(name==='retarget-while-sailing')check('lock changed without redirecting pilot',home.nav!==0&&home.nav!==u.locked&&observed.caption==='Pilot engaged',info);
  if(name==='replot')check('pilot course moved to new selection',home.nav===u.locked&&observed.caption==='Pilot engaged',info);
  if(name.startsWith('range-')){
   const count=range=>range<=600?1:0,r=+name.slice(6);
   const contact=observed.pins.filter(b=>b.color==='#ff836c').length,resource=observed.pins.filter(b=>b.color==='#9fbcca').length;
   check('Flight 600 m limit',contact===count(r)&&resource===count(r),{r,contact,resource,caption:observed.caption});
   check('Native 600 m limit',native.pins.filter(b=>b.width===6.4).length===count(r)&&native.pins.filter(b=>b.width===3.6).length===count(r),{r,pins:native.pins});
  }
  const projected=hand.room===1&&p.visible&&native.clear;
  if(hand.room===1)check('Native diamond requires hull and camera sight',!!native.marker===projected,info);
  if(projected&&native.marker&&native.loc.z<-.1&&Math.abs(x)>1){
   check('Native behind-camera tag',side(native.marker.x-800)===-side(x),{...info,depth:fix(native.loc.z),screenX:native.marker.x,expectedSide:-side(x)});
  }
  if(projected&&native.marker&&native.loc.z>.1&&Math.abs(x)>1)check('Native in-front projection',side(native.marker.x-800)===-side(x),info);
  const holder=lens.load(p,home,hand);
  check('camera follows occupied ship',holder===(hand.aboard||hand.ship),info);
  const scope=lens.view(88,30,false);
  const occupied=w.ships.find(s=>s.id===(hand.aboard||hand.ship));
  const cabin=hand.room===0&&![3,4].includes(occupied.mode);
  check('home HUD air and pressure',observed.air===`${Math.ceil(home.air)}% / ${Math.ceil(home.pressure)} kPa`,{...info,air:observed.air});
  check('manometer only in occupied cabin',!!scope.dial===cabin,info);
  if(cabin){
   const kPa=occupied.pressure,dial=scope.dial;
   check('occupied pressure needle and alarm',dial?.alarm===(kPa<=28)&&close(dial.angle*toDeg,125-2.5*kPa,.001),{...info,kPa,dial});
  }
  if(hand.aboard){
   const foe=w.people.find(person=>person.id===u.foe);
   check('boarded: duel stays distinct from hull lock',!!foe&&foe.ship===hand.aboard&&observed.readiness.includes(foe.name)&&!scope.arrow&&!scope.marker&&u.ship===hand.ship,info);
   const {letters,ink,masks}=scope.deck;
   const title=`P501 Defender  ${Math.ceil(foe?.hp)} HP`;
   const corners=ink.filter(r=>r.color==='#ffce81'&&((r.width===2&&r.height===8)||(r.width===8&&r.height===2)));
   check('duel strip uses public pirate identity',observed.readiness.includes('P501 Defender'),{...info,readiness:observed.readiness});
   if(hand.room===6){
    check('boarded: defender identity, HP and gold lock corners',letters.filter(t=>t.str==='› '+title&&t.color==='#ffce81').length===1&&corners.length===8,{...info,letters,corners});
    check('boarded: all deck ink clears visible HUD',ink.length>0&&ink.every(r=>r.x>=0&&r.y>=0&&r.x+r.width<=1600&&r.y+r.height<=900&&
      masks.every(m=>r.x+r.width<=m.left||r.y+r.height<=m.top||r.x>=m.left+m.width||r.y>=m.top+m.height)),{...info,ink,masks});
   }else check('boarded: no cross-deck focus or stale corners',!letters.some(t=>t.str.includes('P501')||t.str.startsWith('› '))&&!corners.length,{...info,letters,corners});
   const aim=new T.Vector3(...scope.axis);aim.x*=-1;
   check('boarded: deck camera reversed vs home heading',aim.dot(forward)<-.45,info);
  }
  if(name==='yaw-starboard')check('starboard turn moves fixed contact to port',home.f.x>0&&x<0&&ring.x<0&&nativeRing.x<0&&u.bearing<0,info);
  if(name==='yaw-back')check('reciprocal helm restores bearing',close(home.f.x,0)&&x>0&&ring.x>0&&nativeRing.x>0&&u.bearing>0,info);
  if(name==='board')check('boarding selects defender and closes chart',u.tab===0&&hand.room===6&&u.locked===hand.aboard&&u.foe===501,info);
  if(name==='back-home')check('return clears duel',!u.foe&&!u.duel&&hand.room===1&&holder===hand.ship,info);
  if(name==='far-watch'||name==='far-gun'||name==='neutral-watch'){
   const note=name==='neutral-watch'?'NO HOSTILE LOCK':'BEYOND THE HORIZON';
   check('parked station shows reason, not a false reticle',scope.labels.some(s=>s.includes(note))&&!scope.reticle&&!scope.arrow,info);
   const axis=new T.Vector3(...scope.axis);axis.x*=-1;
   check('starboard post looks out to starboard',axis.dot(right)>.98,info);
  }
  if(name==='raid-gun')check('rival starboard gun acquisition',hand.slot%2===1&&u.mount.x>0&&!u.sightNote&&!!scope.reticle,info);
  samples.push({...info,frame:w.frame,visible:p.visible,angle:fix(u.bearing),flightRadius:ring&&len(ring),nativeRadius:nativeRing&&len(nativeRing),note:u.sightNote,
    ...(hand.aboard&&{air:observed.air,pressure:occupied.pressure,dial:scope.dial,labels:scope.labels,ink:scope.deck.ink.length}),
    target:observed.target,caption:observed.caption,chart:observed.rows.find(r=>r.selected&&r.key.startsWith('target:'))?.sub,holder,home:home.id,foe:u.foe});
  if(['right','left','neutral-iron','neutral-gold','neutral-port'].includes(name)&&home.design===2){
   for(let az=0;az<360;az+=15){
    const a=lens.view(az,0,false); turns.push({id,az,...a});
    const rad=az/toDeg;
    check('camera vs known hull directions',close(a.cameraX,Math.cos(rad)*x-Math.sin(rad)*z)&&close(a.depth,72+Math.cos(rad)*z+Math.sin(rad)*x),{id,az,...a});
    check('radar does not rotate with camera',JSON.stringify(hud.paint(p,home,hand).ring)===JSON.stringify(ring),{id,az});
    check('scope target type',a.color===(lock?'#ff947a':'#ffce81'),{id,az,...a});
    if(a.marker)check('visible diamond follows projected lock',!a.arrow&&a.depth>0&&close(a.marker[0],800*(a.ndcX+1),.5)&&close(a.marker[1],450*(1-a.ndcY),.5),{id,az,...a});
    if(a.arrow&&Math.abs(a.cameraX)>1)check('Flight camera-relative arrow',a.arrow===side(a.cameraX),{id,az,...a});
   }
   if(['right','neutral-gold'].includes(name)){
    lens.view(0,10,false);
    for(let step=0;step<36;step++){
     const a=lens.drag(step<18?40:-40,step<18?4:-4);
     drag.push({id,step,...a});
     check('drag changes requested azimuth',close(a.az,10.4*(step<18?step+1:35-step)),{id,step,...a});
     if(a.arrow&&Math.abs(a.cameraX)>1)check('Flight arrow during actual camera drag',a.arrow===side(a.cameraX),{id,step,...a});
     if(a.marker)check('dragging diamond stays on target',close(a.marker[0],800*(a.ndcX+1),.5)&&close(a.marker[1],450*(1-a.ndcY),.5),{id,step,...a});
    }
   }
  }
  if(home.design===2&&['raid-start','raid-next','raid-third','raid-wrap','right','left','fleet'].includes(name)){
   const tracked=lens.view(88,30,true);
   check('tracking label switches to new target',tracked.labels.includes(observed.distance)&&tracked.color===(u.friendly?'#8af3ea':'#ff947a'),{id,...tracked});
   const next=packets[packets.indexOf(p)+1],target=next.world.ships.find(t=>t.id===next.ui.locked);
   if(!target||next.ui.room!==1)continue;
   const me=next.world.people.find(t=>t.id===next.id);
   lens.load(next,next.world.ships.find(t=>t.id===me.ship),me);
   for(const dt of [1/60,1/60,1/30,.1,.25]){
    const a=lens.view(88,30,true,dt);
    transitions.push({id,destination:next.name,dt,...a});
    check('retarget updates tag color and range immediately',a.color===(next.ui.friendly?'#8af3ea':'#ff947a')&&(!!a.arrow||a.labels.includes(`${Math.round(next.ui.distance)} m`)),{id,destination:next.name,...a});
    if(a.arrow&&Math.abs(a.cameraX)>1)check('Flight tracking transition arrow',a.arrow===side(a.cameraX),{id,destination:next.name,...a});
   }
  }
 }
 lens.dispose();
 assert.ok(turns.length>0&&samples.length===packets.length);
 assert.ok(counts['occupied pressure needle and alarm']>=3&&counts['boarded: defender identity, HP and gold lock corners']>=3);
 return {checks:Object.values(counts).reduce((a,b)=>a+b,0),counts,failures:[...faults.values()],samples,turns,transitions,drag};
}
