// Replay unmodified World snapshots against both clients, including every
// uploaded vertex. Unity's binary stream stores XYZUV, before X reflection.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {Scene,Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
import {Wreckage} from '../../Playtest/src/wreckage.js';
const out=new URL('../../Evidence/Wreckage/',import.meta.url);
const rows=readFileSync(new URL('trace.jsonl',out),'utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
const managed=readFileSync(new URL('obj/geometry.bin',import.meta.url));
const scene=new Scene(),fx=new Wreckage(scene),pool=fx.pool.map(b=>b.parts.slice());
const {mesh,pos,uv}=fx,map=mesh.material.map.image;
assert.ok(mesh.material.depthTest&&!mesh.material.depthWrite&&mesh.material.transparent&&mesh.material.forceSinglePass);
assert.equal(scene.children.length,1);
function draw(w,dt=1/30,h=w.h,viewer=w.ships[0]){
  fx.draw(w,viewer,h,dt);
  assert.equal(mesh.visible,fx.count>0);
  assert.equal(mesh.geometry.drawRange.count,fx.count*1.5);
  return fx.count;
}
const summary={frames:0,vertices:0,positionErrorM:0,uvError:0,rgbaByteError:0,designs:[],checks:[]};
for(const [i,value] of map.data.entries())summary.rgbaByteError=Math.max(summary.rgbaByteError,Math.abs(value-managed[i]));
assert.ok(summary.rgbaByteError<=1);
let cursor=map.data.length;
for(const w of rows){
  const s=w.ships[0];
  if(!summary.designs.includes(s.design)){fx.reset();summary.designs.push(s.design);}
  if(s.mode===4)fx.reset(); // air trial is a new World
  const json=JSON.stringify(w);
  assert.equal(draw(w),w.count,`design ${s.design} frame ${w.frame}`);
  assert.equal(JSON.stringify(w),json,'presentation mutated simulation');
  if(s.mode!==3)assert.equal(fx.count,0,'non-structural loss');
  summary.frames++;summary.vertices+=fx.count;
  for(let i=0;i<fx.count;i++,cursor+=20){
    const dx=pos.getX(i)+managed.readFloatLE(cursor),dy=pos.getY(i)-managed.readFloatLE(cursor+4),dz=pos.getZ(i)-managed.readFloatLE(cursor+8);
    const du=uv.getX(i)-managed.readFloatLE(cursor+12),dv=uv.getY(i)-managed.readFloatLE(cursor+16);
    summary.positionErrorM=Math.max(summary.positionErrorM,Math.hypot(dx,dy,dz));
    summary.uvError=Math.max(summary.uvError,Math.abs(du),Math.abs(dv));
  }
}
assert.deepEqual(summary.designs,[24,2,5,10]);assert.equal(cursor,managed.length);
assert.ok(summary.positionErrorM<.001&&summary.uvError<.0001,JSON.stringify(summary));
summary.checks.push('managed XYZUV / linear palette parity','no state mutation','four hulls: sailing, disabled, split, relaunch, air loss');
const frames=rows.filter(w=>w.ships[0].design===24);
assert.deepEqual(frames.slice(0,3).map(w=>w.ships[0].mode),[0,1,3]);
const [sailing,disabled,split]=frames,air=frames.at(-1);
assert.equal(air.ships[0].mode,4);
fx.reset();assert.equal(draw(sailing),0);assert.equal(draw(disabled),0);
const peak=draw(split);assert.ok(peak>0);
// White-hot edges must lie on an actual facet, not run through a notch.
const edge=(i,j)=>[i,j].map(k=>[pos.getX(k),pos.getY(k),pos.getZ(k)].join(',')).sort().join(';');
const key=i=>Math.round(uv.getX(i)*map.width-.5);
const solid=new Set(),molten=new Set();
for(let i=0;i<fx.count;i+=4){
  const face=[i,i+1,i+2,i+3];
  const cool=face.every(v=>key(v)<64||key(v)>127);
  for(const [index,v] of face.entries()){
    const next=face[(index+1)%4];
    if(cool)solid.add(edge(v,next));
    if([v,next].every(n=>key(n)===127&&uv.getY(n)>.95))molten.add(edge(v,next));
  }
}
assert.ok(molten.size>0);assert.equal([...molten].filter(e=>!solid.has(e)).length,0,'floating incandescent chords');
const burst=fx.pool.find(b=>b.ship),parts=burst.parts;
const v=new Vector3().copy(split.ships[0].v),drift=new Vector3();
for(let i=0;i<parts.length;i+=2){
  drift.addVectors(parts[i].velocity,parts[i+1].velocity).multiplyScalar(.5);
  assert.ok(drift.distanceTo(v)<1e-6,'pair momentum');
  const joint=parts[i].origin.clone().sub(burst.center).dot(burst.bow);
  assert.ok(Math.abs(Math.abs(joint)-7)<.00001,'off seam');
}
const point=i=>new Vector3().fromBufferAttribute(pos,i),first=point(1).sub(point(0));
const born=pos.array.slice(0,peak*3);assert.equal(draw(split,0),peak);assert.deepEqual(pos.array.slice(0,peak*3),born);
assert.equal(draw(split,.5),peak);const spun=point(1).sub(point(0));
assert.ok(first.angleTo(spun)>.1&&Math.abs(first.length()-spun.length())<.001,'spin without scaling');
assert.ok(Math.max(...Array.from({length:fx.count},(_,i)=>key(i)).filter(k=>k>=64&&k<=127))<127,'edges must cool');
assert.ok(draw(frames[125],0)>0&&fx.count<peak,'short-lived chips go first');
assert.ok(uv.getY(0)<.6&&uv.getY(0)>0,'heavy fragments fade before expiry');
assert.equal(draw(frames[140],0),0,'skip to TTL');assert.equal(draw(split,0),0,'out-of-order replay');
fx.reset();draw(split);assert.equal(draw(split,5),0);
for(let i=0;i<300;i++)assert.equal(draw(split),0,'frozen packet resurrected burst');
fx.reset();assert.equal(draw(frames[20]),0,'late join');assert.equal(draw(frames.at(-2)),0,'relaunch');
summary.checks.push('no detached hot chords','paired momentum at bow/stern joints','rigid spin','heat decay, fade and TTL','packet replay, stall, frame jump and late join');
// The 10 Hz packet following impact has zero velocity in Navigate. Verify
// inheritance both at full tick rate and when the single hit tick was missed.
fx.reset();draw(disabled);const delayed=frames[5];assert.equal(draw(delayed),peak);
assert.ok(Math.abs(burst.age-.1)<1e-6);assert.deepEqual(delayed.ships[0].v,{x:0,y:0,z:0});
drift.addVectors(parts[0].velocity,parts[1].velocity).multiplyScalar(.5);
assert.ok(drift.distanceTo(disabled.ships[0].v)<1e-6,'delayed velocity fallback');
const delayedPositions=pos.array.slice(0,peak*3);
fx.reset();draw(split);draw(delayed,.1);
const shift=v.sub(disabled.ships[0].v).multiplyScalar(.1);shift.x*=-1;
for(let i=0;i<fx.count;i++)assert.ok(point(i).sub(new Vector3().fromArray(delayedPositions,3*i)).distanceTo(shift)<.001);
// A stationary split ON the impact tick is authoritative. Only a later
// snapshot needs the cached velocity; never carry drift across a true stop.
fx.reset();draw(disabled);
const stopped={...split,ships:[{...split.ships[0],v:delayed.ships[0].v}]};
draw(stopped);drift.addVectors(parts[0].velocity,parts[1].velocity).multiplyScalar(.5);
assert.ok(drift.length()<1e-6,'zero impact velocity must override previous motion');
for(const room of [0,5]){
  fx.reset();assert.equal(draw(split,0,{...split.h,room}),0);assert.equal(draw(frames[3]),0,'room switch re-fired explosion');
}
fx.reset();const far={...sailing.ships[0],id:1001,p:{x:680,y:1250,z:0}};
assert.equal(draw(split,0,split.h,far),0);assert.equal(draw(frames[3]),0,'range re-entry re-fired explosion');
// Negative controls use the real signal with deliberately contradictory modes.
for(const w of [air,disabled]){
  fx.reset();assert.equal(draw({...w,frame:split.frame,events:split.events}),0,'signal alone must not split a hull');
}
summary.checks.push('10 Hz lost-tick velocity fallback','stationary impact overrides prior motion','interior and distance suppression','mode gate even with an explosion signal');
// Production order: a neighbouring hull runs out of air while a lance is
// in flight. The struck ship's explosion precedes the attacker's ore/impact.
const production=readFileSync(new URL('production.jsonl',out),'utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
const [before,hit,rolled,expired]=production.slice(-4);
assert.deepEqual(hit.ships.map(s=>s.mode),[0,3,4]);
assert.deepEqual(hit.events.slice(-3).map(e=>e.kind),['explosion','ore','impact']);
assert.equal(rolled.events.length,24);assert.ok(!rolled.events.some(e=>e.kind==='explosion'));
fx.reset();let onTime;
for(const w of production){
  assert.equal(draw(w,0),w.count,'mixed production losses');
  assert.deepEqual(fx.pool.filter(b=>b.ship).map(b=>b.ship),w.count?[hit.ships[1].id]:[]);
  if(w===rolled)onTime=pos.array.slice(0,fx.count*3);
}
fx.reset();draw(before,0);assert.equal(draw(rolled,0),peak);
assert.deepEqual(pos.array.slice(0,peak*3),onTime,'evicted explosion must recover the impact tick');
assert.equal(draw(expired,0),0);fx.reset();assert.equal(draw(rolled,0),0,'no witnessed transition');
summary.checks.push('production lance + air loss, target identity and missed explosion after log rollover');
const fleet=Array.from({length:12},(_,i)=>({...split.ships[0],id:100+i*17}));
const stress={...split,ships:fleet,events:fleet.map((s,i)=>({...split.events.at(-1),ship:s.id,id:500+i}))};
fx.reset();assert.equal(draw(stress),peak*3);assert.ok(fx.pool.some(b=>b.ship===fleet[0].id),'own split priority');
for(let i=0;i<128;i++)fx.draw(stress,fleet[0],stress.h,0);
const samples=2048,start=performance.now();
for(let i=0;i<samples;i++)fx.draw(stress,fleet[0],stress.h,0);
summary.stress={samples,composeUs:(performance.now()-start)*1000/samples,peakVertices:fx.count,
  poolSize:fx.pool.reduce((n,b)=>n+b.parts.length,0),sceneMeshes:scene.children.length};
assert.equal(scene.children.length,1);assert.equal(fx.mesh,mesh);assert.equal(fx.pos,pos);assert.equal(fx.uv,uv);
for(const [i,bank] of fx.pool.entries())for(const [j,part] of bank.parts.entries())assert.equal(part,pool[i][j]);
fx.reset();assert.equal(mesh.visible,false);assert.equal(mesh.geometry.drawRange.count,0);
const disposed=[];for(const asset of [mesh.geometry,mesh.material.map,mesh.material])asset.addEventListener('dispose',()=>disposed.push(asset));
fx.dispose();assert.equal(scene.children.length,0);assert.equal(disposed.length,3);
summary.checks.push('12 concurrent losses capped at three, own ship retained','reuse, reset and disposal');
writeFileSync(new URL('lifecycle.json',out),JSON.stringify(summary,null,2)+'\n');console.log(summary);
