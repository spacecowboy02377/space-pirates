// Load actual GLBs. Drive the production snapshot -> frame -> Debris/Wreckage order with managed casualty packets.
import assert from 'node:assert/strict';
import test from 'node:test';
import {readFileSync} from 'node:fs';
import {gunzipSync} from 'node:zlib';
import {Group,MeshStandardMaterial,Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Debris,Vessel} from '../../Playtest/src/ships.js';
import {Wreckage} from '../../Playtest/src/wreckage.js';
import {point} from '../../Playtest/src/assets.js';
import {pointOnCloth} from '../../Playtest/src/cloth-hit.js';

const read=path=>readFileSync(new URL('../../'+path,import.meta.url));
const tape=gunzipSync(read('Evidence/Breakup/tape.jsonl.gz')).toString().trim().split('\n').map(JSON.parse);
const packet=(n,t)=>structuredClone(tape.find(row=>row.name===n&&row.tag===t).home.world);
const glb=new GLTFLoader().register(()=>({name:'Geometry',loadMaterial:async()=>new MeshStandardMaterial()}));
const models={};
for(const prefix of ['','lod/']){
 const data=read('Art/'+(prefix?'ShipLOD':'Shipyard')+'/Web/24.glb');
 models[prefix+'24']=(await glb.parseAsync(data.buffer.slice(data.byteOffset,data.byteOffset+data.length),'')).scene;
}
const yard={hasLOD:()=>true,clone:k=>models[k].clone(true)};
const close=(a,b,label,limit=1e-5)=>assert.ok(a.distanceTo(b)<limit,`${label}: ${a.distanceTo(b)} m`);
const xyz=node=>node.getWorldPosition(new Vector3());
function rig(){
 const scene=new Group(),fx=new Debris(scene,new Group()),wr=new Wreckage(scene),fleet=new Map();
 let ship;
 return {fx,wr,draw(w,range=40,dt=0,hidden=false,room=1){
  const before=JSON.stringify(w),s=w.ships[0],h={room};
  if(ship?.id!==s.id){ship?.dispose();fleet.clear();ship=new Vessel(scene,yard,s,range>290,wr.witness(s));fleet.set(s.id,ship);}else ship.snap(s);
  fx.sync(w,s,h,fleet,new Group());ship.frame(w,dt,hidden,false,false,range);fx.draw(dt);wr.draw(w,s,h,dt);scene.updateMatrixWorld(true);
  assert.equal(JSON.stringify(w),before,'renderer changed authoritative packet');return ship;
 },cull(){ship.dispose();ship=null;fleet.clear();},dispose(){ship.dispose();fx.reset();wr.dispose();}};
}
const vertex=section=>{
 let mesh;section.traverse(m=>{if(!mesh&&m.isMesh&&m.geometry.attributes.position)mesh=m;});
 return new Vector3().fromBufferAttribute(mesh.geometry.attributes.position,0).applyMatrix4(mesh.matrixWorld);
};
function relative(a,b,expected,label){
 for(const [i,part] of a.sections.entries()){
  const other=b.sections[i];
  close(xyz(part).sub(xyz(other)),expected,`${label} ${part.name} pivot`);
  close(vertex(part).sub(vertex(other)),expected,`${label} ${part.name} vertex`);
 }
}
for(const [label,first] of [['impact','lost'],['missed impact','age2'],['evicted signal','age2'],['rotated trajectory','lost'],['true stop','lost']])test(`all seven inherit Wreckage momentum: ${label}`,()=>{
 const moving=rig(),stationary=rig();let velocity,age=0;
 const launch=packet('coast','lost').frame;
 for(const [tag,range,dt] of [['approach21',40,1/30],[first,40,1/30],[first,320,1/60],[first,120,1/60],['age6',320,0],['age30',225,0],['age135',310,0],['age153',110,0]]){
  const w=packet('coast',tag),s=w.ships[0];
  if(label==='rotated trajectory')for(const v of [s.p,s.f,s.v])[v.x,v.z]=[v.z,-v.x];
  if(label==='true stop'&&tag==='lost')s.v={x:0,y:0,z:0};
  if(label==='evicted signal'&&s.mode===3)w.events=Array.from({length:24},(_,i)=>({...w.events.at(-1),id:1000+i}));
  if(tag==='approach21'||tag==='lost')velocity=point(s.v);
  const still=structuredClone(w);still.ships[0].v={x:0,y:0,z:0};
  const a=moving.draw(w,range,dt),b=stationary.draw(still,range,dt);
  if(tag==='approach21')continue;
  const burst=moving.wr.pool.find(row=>row.ship===s.id);
  if(tag==='age135'||tag==='age153')assert.ok(!burst,'fragments expired');
  else {
   const mean=new Vector3().addVectors(burst.parts[0].velocity,burst.parts[1].velocity).multiplyScalar(.5);
   close(point(mean),velocity,'paired plate momentum');
  }
  age=burst?.age??(w.frame-launch)/30;
  relative(a,b,velocity.clone().multiplyScalar(age),tag);
  if(dt===0)close(xyz(a.sections[1]),point(s.p).addScaledVector(velocity,age).add(new Vector3(Math.sin(7)*1.7,-1,0).multiplyScalar(30-s.wreck).applyQuaternion(a.root.quaternion)),'absolute hull pivot');
 }
 moving.dispose();stationary.dispose();
});
for(const n of ['hit','air'])test(`${n}: keep only witnessed cosmetic tears through near/far; relaunch clean`,()=>{
 const live=packet(n,'boarded'),cut=live.holes.find(b=>b.zone===5),r=rig(),cold=rig();
 const ship=r.draw(live);assert.ok(ship.damage.holes[0][0].w>1);const anchor=ship.damage.anchor.get(cut.id).clone();
 const impact=packet(n,'lost');assert.equal(impact.holes.length,0);
 const unseen=cold.draw(impact);assert.equal(unseen.damage.holes[0][0].w,0);cold.dispose();
 for(const [tag,range] of [['lost',35],['age3',320],['age9',226],['age12',225],['age150',350],['age153',70]]){
  const w=packet(n,tag),s=r.draw(w,range),h=s.damage.holes[0][0];
  assert.equal(h.w,.86+.044*cut.loss,`${n}: ${tag} lost aperture`);
  const hit=s.damage.anchor.get(cut.id);
  close(hit,pointOnCloth(s.damage.rest[0],cut.at),`${tag}: wrong tier`);
  if(!s.distant)close(hit,anchor,'returned tear');
  assert.equal(r.fx.scars.size,0);assert.equal(s.canvasWind?.panels.length??0,0);
  if(n==='air'){assert.equal(r.wr.count,0);for(const part of s.sections)close(xyz(part),xyz(s.root),'air separates sections');}
 }
 const old=ship.root,returned=r.draw(packet(n,'returned'));assert.notEqual(returned.id,ship.id);assert.equal(old.parent,null);
 assert.equal(returned.damage.holes[0][0].w,0);r.draw(packet(n,'again'));assert.equal(returned.damage.holes[0][0].w,0);r.dispose();
});
test('first submitted tool uses the post-swap anchor even on repeated draws, not the deck socket',()=>{
 const r=rig(),w=packet('hit','boarded'),h=w.holes.find(b=>b.zone===5);let ship=r.draw(w);const item=r.fx.scars.get(h.id);
 for(const [i,range] of [340,226,225,390,210].entries()){
  if(i===0)ship=r.draw(w,range);else{ship.frame(w,0,false,false,false,range);r.fx.draw(0);}
  assert.equal(r.fx.scars.get(h.id),item);assert(item.visible&&item.userData.drone.visible);
  close(xyz(item),ship.sections[5].localToWorld(ship.damage.anchor.get(h.id).clone()),'stale exterior socket');
 }
 r.draw(w,320,0,false,2);close(item.position,point(h.outlet),'deck outlet');r.dispose();
});
test('hidden split releases wind, keeps static damage, then clears all state on timeout',()=>{
 const r=rig(),live=packet('late','boarded'),s=r.draw(live);
 assert.ok(s.canvasWind.panels.length);const radius=s.damage.holes[0][0].w;
 r.draw(packet('late','lost'),45,0,true);assert(!s.root.visible);assert.equal(s.canvasWind.panels.length,0);
 r.draw(packet('late','age153'),330);assert(s.root.visible&&s.distant);assert.equal(s.damage.holes[0][0].w,radius);
 r.draw(packet('late','expired'),40);assert(!s.root.visible&&s.damage.holes.flat().every(c=>!c.w));
 assert.equal(s.damage.anchor.size+r.fx.scars.size+r.wr.count,0);
 const next=r.draw(packet('late','returned'));assert.notEqual(s.id,next.id);assert.equal(next.damage.anchor.size,0);r.dispose();
});
test('a completed repair is not replayed; contacts are private to a ship and a sail',()=>{
 const r=rig(),live=packet('hit','boarded'),fore=live.holes.find(h=>h.zone===5);
 const aft={...fore,id:9999,zone:6,at:{...fore.at,z:-fore.at.z}},twin={...fore,id:9998,ship:99};
 live.holes.push(aft,twin);const ship=r.draw(live);assert.equal(ship.damage.anchor.size,2);
 live.holes=live.holes.filter(h=>h!==fore);r.draw(live,320);
 assert.deepEqual([...ship.damage.anchor.keys()],[aft.id]);
 // Reusing a network packet must not mutate the already observed contact.
 const at={...aft.at};aft.at.x+=100;
 r.draw(packet('hit','lost'));assert.deepEqual([...ship.damage.anchor.keys()],[aft.id]);
 close(ship.damage.anchor.get(aft.id),pointOnCloth(ship.damage.rest[1],at),'wrong wound after repair');
 r.dispose();
});
test('a held packet cannot extrapolate away indefinitely or restart a blast',()=>{
 const r=rig(),w=packet('coast','lost'),s=r.draw(w),initial=xyz(s.model),v=point(w.ships[0].v);
 for(let i=0;i<6;i++)r.draw(w,40,1);
 close(xyz(s.model),initial.addScaledVector(v,.1),'held frame prediction');assert.equal(r.wr.count,0);
 const late=packet('coast','age153');r.draw(late,340);
 close(xyz(s.model),point(late.ships[0].p).addScaledVector(v,5.1),'post-stall simulation clock');
 assert.equal(r.wr.count,0);r.dispose();
});
for(const name of ['coast','air'])test(`${name}: destroy the entire culled rig, re-enter after plate expiry, reset cold`,()=>{
 const r=rig(),reference=rig();
 for(const tag of [name==='coast'?'approach21':'boarded','lost']){
  const w=packet(name,tag);r.draw(w);reference.draw(w);
 }
 r.cull();
 // The continuous viewer still ticks its pose interpolation during the cull.
 for(const tick of [3,6,9,12,15,18,21,24,27,30,33,36,39,42,45])reference.draw(packet(name,`age${tick}`),345,.1);
 const w=packet(name,'age153'),a=r.draw(w,345),b=reference.draw(w,345);
 assert(a.distant&&a.damage.holes[0][0].w>0);relative(a,b,new Vector3(),'return from cull');assert.equal(r.wr.count,0);
 r.cull();r.wr.reset();const cold=r.draw(w,345);
 assert.equal(cold.damage.anchor.size,0);close(xyz(cold.model),point(w.ships[0].p),'reset leaked velocity');
 r.dispose();reference.dispose();
});
