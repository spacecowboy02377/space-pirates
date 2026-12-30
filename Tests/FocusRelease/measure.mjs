import {register} from 'node:module';
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync} from 'node:fs';
import {createInterface} from 'node:readline';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {recordingOcean} from '../Parallax/sink.mjs';
register('../Sightline/loader.mjs',import.meta.url);
const {Ocean}=await import('../../Playtest/src/stage.js');
const recorded=JSON.parse(readFileSync(process.argv[2],'utf8')).samples.filter(x=>x.view==='tracked');
let clock=0;
Object.defineProperty(globalThis,'performance',{value:{now:()=>clock},configurable:true});
const {o,reset}=recordingOcean(Ocean,T,{},16/9);
const vec=({x,y,z})=>new T.Vector3(x,y,z),reflect=({x,y,z})=>({x:-x,y,z});
const angle=(a,b)=>T.MathUtils.radToDeg(vec(a).angleTo(vec(b)));
function inside(p,{axis,up,pos,fov}){
 const ray=vec(p).sub(vec(pos)),depth=ray.dot(vec(axis)),h=depth*Math.tan(T.MathUtils.degToRad(fov/2));
 return depth>.14&&depth<12000&&Math.abs(ray.dot(vec(up)))<h&&Math.abs(ray.dot(vec(up).cross(vec(axis))))<h*16/9;
}
function flight(p,h,s){
 clock+=p.dt*1000;
 if(p.reset){reset();o.az=117;o.el=12;o.zoom=80;}
 o.snapshot(p,s,h);
 for(const [key,b] of o.fleet){
  const own=key===s.id;
  b.frame(p.world,p.dt,own&&(h.room===3||h.room===4),false,own);
 }
 if(p.dx===1)o.canvas.onpointerdown({button:2,pointerId:1,clientX:0,clientY:0});
 else if(p.dx)o.canvas.onpointermove({pointerId:1,clientX:p.dx,clientY:0});
 else o.canvas.onpointerup();
 if(p.wheel)o.canvas.onwheel({deltaY:p.wheel*5/.043,preventDefault(){}});
 o.observe(p.dt,p.focus);
 const c=o.camera;
 return {axis:reflect(c.getWorldDirection(new T.Vector3())),up:reflect(new T.Vector3(0,1,0).applyQuaternion(c.quaternion)),
    pos:reflect(c.position),fov:c.fov,goal:reflect(o.targetPoint(h.room===3||h.room===4)),zoom:o.zoom};
}
const hash=()=>createHash('sha256'),stimulus=hash(),controls=hash(),rows=new Map();
const result={frames:0,loss:{},checks:0,controlFrames:0,actions:{},failures:[]};
function check(ok,msg){result.checks++;if(!ok)result.failures.push(msg);}
for await(const line of createInterface({input:process.stdin,crlfDelay:Infinity})){
 const packet=JSON.parse(line),{scenario,tag,world,id,ui,victim,control,managed}=packet;
 const hand=world.people.find(q=>q.id===id),ship=world.ships.find(q=>q.id===hand.ship),original=world.ships.find(q=>q.id===victim);
 const before=JSON.stringify([world,ui]);
 // The archived observer tape predates camera-intent metadata.
 if(scenario.endsWith('/legacy')){packet.ui=packet.legacy;delete packet.ui.targetChoice;}
 const js=flight(packet,hand,ship);
 assert.equal(JSON.stringify([world,ui]),before,'Flight camera wrote to world/readout');
 const {targetChoice,...hud}=ui;
 stimulus.update(JSON.stringify([scenario,tag,world,hud,id,packet.focus,packet.dt]));
 // Three's lerp(...,1) can retain sub-ulp residuals of the camera pose before reset.
 if(control){
  result.controlFrames++;
  controls.update(JSON.stringify([scenario,tag,js,managed],(_,v)=>typeof v==='number'?+v.toFixed(8):v));
 }
 for(const pose of [js,managed]){
  assert.ok(Math.abs(vec(pose.axis).length()-1)<.00001 && vec(pose.pos).length()>=992.49);
  assert.ok(Math.abs(vec(pose.up).dot(vec(pose.axis)))<.00001);
 }
 if(!rows.has(scenario))rows.set(scenario,new Map());
 const serie=rows.get(scenario);assert.ok(!serie.has(tag));
 serie.set(tag,{Flight:js,Managed:managed,lock:ui.locked,gun:ship.focus,subject:original?.p,frame:world.frame,room:hand.room,bow:ship.f,shots:world.shots.map(b=>b.target)});
 result.frames++;
}
reset();
for(const client of ['Flight','Managed']){
 const loss=result.loss[client]={};
 for(const name of ['hit','air']){
  const run=rows.get(name+'/Y'),pre=run.get('approach18'),at=run.get('lost'),post=run.get('age9');
  assert.equal(pre.lock,1);assert.equal(at.lock,38);assert.equal(post.lock,38);assert.equal(post.gun,0);
  assert.equal(post.frame-at.frame,9);
  const change=seq=>angle(seq.get('approach18')[client].axis,seq.get('age9')[client].axis);
  const pan=change(run),free=change(rows.get(name+'/free')),pinned=change(rows.get(name+'/pin'));
  const visible=inside(post.subject,post[client]),onLoss=inside(at.subject,at[client]);
  const archived=tag=>recorded.find(q=>q.name===name&&q.tag===tag);
  const old=tag=>reflect(new T.Vector3(...archived(tag).look));
  const originalPan=angle(old('approach18'),old('age9'));
  const alignment=angle(old('approach18'),pre[client].axis);
  // Stage P predates Sightline's scaled shoulder; the archived direction need not be identical.
  assert.ok(free<1&&pinned<1&&alignment<3&&originalPan>145&&originalPan<147,JSON.stringify({name,client,free,pinned,alignment}));
  assert.ok(inside(pre.subject,pre[client]));
  assert.ok(vec(post[client].goal).distanceTo(vec(post.subject))>100,'HUD must still point at the new target');
  const window=[...run.values()].filter(r=>r.frame>=pre.frame);
  const peak=Math.max(...window.map(r=>angle(pre[client].axis,r[client].axis)));
  const inFrame=window.every(r=>inside(r.subject,r[client]));
  loss[name]={tick:at.frame,lock:[pre.lock,post.lock],gunFocus:post.gun,originalPan,pan,free,pinned,visible,onLoss,peak,inFrame,
    atLoss:angle(pre[client].axis,at[client].axis)};
  check(peak<1&&inFrame,`${client}/${name}: ${pan.toFixed(3)} deg, on loss=${onLoss}, +0.3 s=${visible}`);
  if(client==='Flight')check(change(rows.get(name+'/legacy'))<1,`old packets: ${name}`);
 }
 const r=(s,t)=>rows.get(s).get(t),pose=(s,t)=>r(s,t)[client],turn=(s,t,u)=>angle(pose(s,t).axis,pose(s,u).axis);
 const actions=result.actions[client]={};
 actions.cycle=turn('live','initial','cycle15');actions.follow=turn('turn','initial','turn99');
 actions.drag=turn('orbit','initial','drag');actions.coalesced=turn('coalesced','initial','chosen');
 check(actions.cycle>135&&turn('live','initial','chart')<.01,client+' deliberate live cycle');
 check(actions.follow>5&&[...rows.get('turn').values()].every(x=>x.gun===x.lock&&inside(x.subject,x[client])),client+' follow live target');
 check(actions.drag>90&&pose('orbit','drag').zoom===105,client+' free orbit drag and wheel');
 check(actions.coalesced>135,client+' T at split, same fallback');
 for(const station of ['gun','look']){
  const at=pose(station,'acquired'),gun=station==='gun';
  check(at.fov===(gun?34:47)&&inside(at.goal,at)&&turn(station,'parked','cycle')>5,client+' '+station+' station');
 }
 actions.reacquire={};
 for(const key of ['next','chart','stale','ore','home','toggle','to-gun','to-look','steer','removed','volley']){
  check(turn(key,'initial','held')<.01,client+' '+key+' did not hold through non-target keys');
  if(key==='volley'){
   const shot=r(key,'fire');
   check(shot.gun===shot.lock&&shot.shots[0]===shot.lock&&turn(key,'initial','fire')<.01,client+' gameplay shot / camera separation');
  }else if(key==='steer'||key==='removed'){
   const yaw=angle(r(key,'zoom').bow,r(key,'yaw').bow),actual=turn(key,'zoom','yaw');
   actions[key]={yaw,actual};
   check(yaw>25&&Math.abs(yaw-actual)<5&&pose(key,'zoom').zoom===105,client+' '+key+' helm turn');
  }else{
   const a=pose(key,'chosen'),b=pose('reference-'+key,'fresh');
   const error=angle(a.axis,b.axis);actions.reacquire[key]=error;
   check(error<.01&&vec(a.pos).distanceTo(vec(b.pos))<.01&&a.fov===b.fov,client+' '+key+' choice missed by '+error.toFixed(3)+' deg');
  }
 }
}
console.log(JSON.stringify({...result,stimulus:stimulus.digest('hex'),controls:controls.digest('hex')}));
