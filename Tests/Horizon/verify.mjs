import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {EARTH_RADIUS,CLOUD_RADIUS,HAZE_RADIUS} from '../../Playtest/src/globe-pose.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Readout} from '../../Playtest/src/hud.js';
import {surface} from '../Parallax/sink.mjs';

const v=p=>new T.Vector3(p.x,p.y,p.z), reflect=p=>v(p).multiply(new T.Vector3(-1,1,1));
const round=n=>+n.toFixed(3);
// Independent finite-segment distance: endpoint Voronoi regions, or twice the
// origin/endpoint triangle area divided by base length. Never test an infinite ray.
function clearance(a,b){
 const d=b.clone().sub(a);
 if(a.dot(d)>=0)return a.length();if(b.dot(d)<=0)return b.length();
 return a.clone().cross(b).length()/d.length();
}
function lens(Ocean){
 globalThis.innerWidth=1600;globalThis.innerHeight=900;
 const tex=Object.fromEntries(['Earth','Night','Clouds','Moon'].map(k=>[k,new T.Texture()]));
 const system=new Orrery(new T.Scene(),{tex,sky:new T.Texture(),ibl:{texture:new T.Texture()},clone:()=>new T.Group()});
 const cast=new T.Raycaster();
 const ctx={clearRect(){this.text=[];this.circle=false;this.arrow=false;},save(){},restore(){},beginPath(){},closePath(){},
  translate(){},moveTo(){},lineTo(){},fillRect(){},fill(){this.arrow=true;},stroke(){},measureText(t){return {width:7*t.length};},
  arc(x,y,r){if(r===21)this.circle=true;},fillText(t){this.text.push(t);}};
 // Do not call Ocean's WebGL constructor. The real snapshot, pose conversion,
 // camera, target projection and Canvas decisions run against empty art groups.
 const o=Object.assign(Object.create(Ocean.prototype),{camera:new T.PerspectiveCamera(51,1600/900,.14,12000),pose:new T.Quaternion(),look:new T.Matrix4(),
  ctx,scope:{hidden:false},cabin:new T.Group(),market:new T.Group(),fleet:new Map(),people:new Map(),post:{step:0},zoom:72,level:1,
  fx:{sync(){},scars:new Map()},yard:{clone:()=>new T.Group()}});
 return (p,s,h)=>{
  for(const a of p.world.ships)if(!o.fleet.has(a.id))o.fleet.set(a.id,Object.assign(Object.create(Vessel.prototype),{
   design:a.design,root:new T.Group(),next:new T.Vector3(),rotation:new T.Quaternion(),axis:new T.Matrix4(),dispose(){}}));
  // Each paired capture starts from a settled pose (no clock or prior-run drift).
  for(const a of p.world.ships)o.fleet.get(a.id).design=a.design;
  o.snapshot(p,s,h);
  for(const boat of o.fleet.values()){boat.root.position.copy(boat.next);boat.root.quaternion.copy(boat.rotation);boat.root.updateMatrixWorld();}
  o.lastRoom=-1;o.az=p.az;o.el=p.el;o.observe(1/30,p.track);
  const gun=h.room===3||h.room===4,goal=o.targetPoint(gun),eye=o.camera.position;
  system.frame(p,s,o.fleet.get(s.id).root.position,o.camera,false);
  system.earth.updateMatrixWorld(true);
  const rock=system.nodes.get(p.ui.locked);
  if(rock?.visible)assert.ok(rock.position.distanceTo(goal)<.001);
  if(p.ui.locked===-1)assert.ok(system.home.position.distanceTo(goal)<.001);
  // Finite CPU ray against the actual opaque rendered mesh (not cloud/haze).
  cast.set(eye,goal.clone().sub(eye).normalize());cast.far=eye.distanceTo(goal);
  const hit=cast.intersectObject(system.earth,false)[0]?.distance;
  o.scopePaint(p.world,s,h,{x:p.trim,y:0},o.fleet.get(s.id).root);
  const marker=ctx.text.some(t=>t.endsWith(' m')),cross=ctx.circle,arrow=ctx.arrow;
  const ndc=goal.clone().project(o.camera);
  const inFrame=ndc.z>-1&&ndc.z<1&&Math.abs(ndc.x)<.94&&Math.abs(ndc.y)<.86;
  return {inFrame,eye:reflect(eye),axis:reflect(o.camera.getWorldDirection(new T.Vector3())),goal:reflect(goal),marker,cross,arrow,hit,
   refusal:!!p.ui.sightWarning&&ctx.text.includes(p.ui.sightWarning.toUpperCase()+'  /  '+p.ui.sightMetres.toUpperCase()),
   note:ctx.text.includes(p.ui.sightNote.toUpperCase())};
 };
}
export function verify(Ocean,sim,packets){
 assert.equal(sim.Earth,EARTH_RADIUS);assert.equal(CLOUD_RADIUS,sim.Earth+8);assert.equal(HAZE_RADIUS,sim.Earth+27);
 const safety=sim.Earth+2,watch=surface(Readout),observe=lens(Ocean),errors=new Map(),counts={},cases={},witness={};
 let failed=0,checks=0;
 const check=(key,ok,example)=>{
  checks++;counts[key]=(counts[key]??0)+1;if(ok)return;
  failed++;if(!errors.has(key))errors.set(key,{key,count:0,example});errors.get(key).count++;
 };
 for(const p of packets){
  const {world:w,ui:u,native:n}=p,h=w.people.find(a=>a.id===p.id),s=w.ships.find(a=>a.id===h.ship),ship=w.ships.find(a=>a.id===u.locked);
  const hud=watch.paint(p,s,h),js=observe(p,s,h),station=h.room===3||h.room===4;
  const from=v(s.p),up=from.clone().normalize(),f=v(s.f),right=up.clone().cross(f).normalize(),center=v(u.point),goal=v(station?u.aimPoint:u.point);
  const mountPos=station?u.mount:p.lance;
  const pos=from.clone().addScaledVector(right,mountPos.x).addScaledVector(up,mountPos.y).addScaledVector(f,mountPos.z);
  const gap=clearance(from,center),mount=clearance(pos,center),aim=clearance(pos,v(u.aimPoint)),eye=clearance(js.eye,goal);
  const what=ship?'ship':u.locked===-1?'port':'deposit';
  const sample={name:p.name,frame:w.frame,what,zone:u.zoneName,range:round(u.distance),gap:round(gap),eye:round(eye),...(ship?{mount:round(mount),aim:round(aim)}:{})};
  const blocked=gap<=safety,section=station&&!blocked&&mount>safety&&aim<=safety;
  const lanceMasked=ship&&!u.friendly&&!station&&!blocked&&(mount<=safety||aim<=safety);
  const physical=blocked||station&&(mount<=safety||aim<=safety);
  const category=blocked?`shadow ${what}`:section?'section':physical?'station origin':eye<=safety?'camera only':lanceMasked?'lance only':'clear';
  cases[category]=(cases[category]??0)+1;
  check('same physical anchor',js.goal.distanceTo(goal)<.002&&v(n.goal).distanceTo(goal)<.002,sample);
  if(Math.abs(eye-sim.Earth)>.5)check('opaque earth triangles agree away from tessellated limb',!!js.hit===(eye<sim.Earth),sample);
  if(js.hit)check('no projected sight behind actual Earth mesh',!js.marker&&!js.cross,{...sample,firstHit:round(js.hit)});
  check('reflected cameras agree',js.eye.distanceTo(v(n.eye))<.003&&js.axis.distanceTo(v(n.axis))<.001&&eye>=0,sample);
  check('flight & native chart identity',hud.target===u.target&&hud.distance===`${Math.round(u.distance)} m`&&n.caption&&hud.caption===(s.nav?'Pilot engaged':'Tactical  /  600 m'),sample);
  const x=center.dot(right),y=-center.dot(f),d=Math.hypot(x,y);
  for(const [client,b,scale] of [['Flight',hud.ring,.136],['Native',n,.13]]){
   const r=u.distance>600?74:Math.min(74,d*scale);
   check(client+' retains nav rim',b&&Math.abs(Math.hypot(b.x,b.y)-r)<.006&&
       (d<.01?u.distance<600||b.y<0:Math.hypot(b.x-x*r/d,b.y-y*r/d)<.02),sample);
  }
  check('no extra far rival blips',hud.pins.filter(b=>b.color==='#ff836c').length===w.ships.filter(a=>(a.leader||a.id)!==(s.leader||s.id)&&(u.locked===a.id||from.distanceTo(v(a.p))<=600)).length,sample);
  check('native contacts exclude far unselected ships',n.pins===w.ships.filter(a=>a!==s&&(u.locked===a.id||from.distanceTo(v(a.p))<=600)).length,sample);
  check('physical details displayed in both HUDs',n.details&&hud.details.startsWith(u.details),sample);
  if(p.name==='route-risk')check('route warning not a hostile pin',n.advice&&u.advice.includes('risk')&&document.getElementById('advice').textContent===u.advice&&n.pins===0&&w.ships.length>1,sample);
  if(blocked&&ship&&!u.friendly){
   check('no through-Earth solution',!p.solution.includes('Lead')&&u.secondaryKey!=='spot'&&(h.room===4||p.solution.includes('Earth')),sample);
   if(station)check('blocked station parked',/horizon/i.test(u.sightNote)&&v(u.watchAxis).length()>.9,sample);
  }
  if(section)check('park when section, not centre, eclipsed',/horizon/i.test(u.sightNote)&&v(u.watchAxis).length()>.9,sample);
  if(category==='clear'&&(!station||ship&&!u.friendly))check('clear view reacquired',u.sightNote==='',sample);
  if(ship)check('only obscure hidden hostile hull readout',u.details.includes('% hull')===(!blocked||u.friendly),{...sample,detail:u.details});
  if(lanceMasked||section&&h.room===3)check('identify Earth-masked section, not lead or range',p.solution.includes('Earth')&&!p.solution.includes('Lead'),{...sample,solution:p.solution});
  for(const [client,b] of [['Flight',js],['Native',n]]){
   const c=clearance(v(b.eye),v(b.goal));
   const tag=!!b.marker,trim=!!b.cross,arrow=!!b.arrow;
   const info={...sample,tag,trim,arrow,note:u.sightNote};
   if(physical||c<=safety){
    check(client+' suppress '+category,!tag&&!trim&&!arrow,info);
   }else if(lanceMasked){
    check(client+' no trim for eclipsed lance aim',!trim,info);
   }else if(!u.sightNote&&!b.inFrame){
    check(client+' clear offscreen bearing',arrow&&!tag&&!trim,info);
   }else if(!u.sightNote&&station&&u.sightWarning){
    // A clear line of sight restores range, not a live reticle for a refused shot.
    check(client+' clear but refused: exact warning and distance',b.refusal&&!trim&&!arrow,{...info,warning:u.sightWarning,metres:u.sightMetres});
   }else if(!u.sightNote){
    const canTrim=station||!!(ship&&!u.friendly&&p.trim);
    check(client+' clear cues return',!arrow&&trim===canTrim&&(tag===(client==='Native'||!station)),info);
   }
   if(u.sightNote)check(client+' park without crosshair',b.note&&!tag&&!trim&&!arrow,info);
  }
  if((p.name.startsWith('route-')||section&&aim<sim.Earth||category==='lance only'&&aim<sim.Earth||category==='camera only'&&eye<sim.Earth||category==='clear'&&p.name==='visible-fire-0')&&!witness[category])
   witness[category]={...sample,from:s.p,to:u.point,eyePosition:n.eye,aimPoint:u.aimPoint,firstEarthHit:js.hit?round(js.hit):null,flight:{marker:js.marker,trim:js.cross,arrow:js.arrow},native:{marker:n.marker,trim:!!n.cross},note:u.sightNote};
 }
 for(const key of ['clear','camera only','section','lance only','shadow ship','shadow port','shadow deposit'])assert.ok(witness[key],`no physical witness: ${key}`);
 for(const key of ['shadow ship','shadow port','shadow deposit'])assert.ok(witness[key].firstEarthHit>0,`no mesh witness: ${key}`);
 return {pairedViews:packets.length,cases,checks,failed,counts,failures:[...errors.values()],witness};
}
