import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Salvos} from '../../Playtest/src/salvos.js';
const rows=name=>{
 const trace=readFileSync(new URL(`obj/${name}.jsonl`,import.meta.url),'utf8').trim();
 assert.ok(trace,`empty ${name} trace – run the Salvos C# checks first`);
 return trace.split(/\r?\n/).map(line=>JSON.parse(line));
};
const scene=new T.Scene(),fx=new Salvos(scene);
const core=()=>{
 const p=new T.Vector3(),pos=fx.mesh.geometry.getAttribute('position');
 for(let i=0;i<4;i++)p.add(new T.Vector3().fromBufferAttribute(pos,i));
 p.multiplyScalar(.25);p.x*=-1;return p;
};
let worst=0,count=0;
for(const w of rows('mounts')){
 fx.reset();fx.draw(w,w.ships[0],w.h,1/30);
 assert.equal(fx.live,1);assert.equal(fx.shots[0].age,3);
 assert.equal(scene.children.length,1);const mesh=scene.children[0];assert.ok(mesh.visible);
 assert.equal(mesh.material.depthWrite,false);assert.equal(mesh.material.depthTest,true);
 const pos=mesh.geometry.getAttribute('position');
 const head=core();
 assert.ok(head.distanceTo(w.shots[0].p)<.0003,'X reflected once when writing the core');
 for(let i=0;i<=3;i++)worst=Math.max(worst,fx.shots[0].p[i].distanceTo(w.path[3-i]));
 const observer={...w.h,room:1};fx.draw(w,w.ships[0],observer,0);
 let found=false;
 for(let i=0;i<mesh.geometry.drawRange.count/6;i++){
  const center=new T.Vector3();for(let j=0;j<4;j++)center.add(new T.Vector3().fromBufferAttribute(pos,i*4+j));
  center.multiplyScalar(.25);center.x*=-1;if(center.distanceTo(w.path[0])<.001)found=true;
 }
 assert.ok(found,'flash precisely at the measured muzzle even with evicted events');
 fx.draw(w,w.ships[0],observer,.24);assert.ok(!mesh.visible);fx.reset();assert.equal(mesh.geometry.drawRange.count,0);
 count++;
}
assert.equal(count,52);assert.ok(worst<.001,`worst reconstruction error ${worst} m`);
console.log(`${count} Flight rounds: max path error ${(worst*1000).toFixed(4)} mm`);
const file=name=>readFileSync(new URL(`obj/${name}`,import.meta.url));
const bin=file('vertices.bin'),atlas=file('atlas.bin');let bytes=0,frames=0,xyz=0,uv=0,tex=0;
const mesh=scene.children[0],data=mesh.geometry.attributes.position.data.array,rgba=mesh.material.map.image.data;
assert.equal(rgba.length,atlas.length);
for(let i=0;i<rgba.length;i++)tex=Math.max(tex,Math.abs(atlas[i]-rgba[i]));
assert.ok(tex<=1,`RGBA delta ${tex}`);
for(const w of rows('volley')){
 if(!w.step&&!w.frame)fx.reset();
 w.ships=[w.ship];fx.draw(w,w.ship,w.h,w.dt);
 assert.equal(fx.count,w.count,`vertices ${w.design} frame ${w.frame}:${w.step}`);
 assert.equal(mesh.geometry.drawRange.count,fx.count/4*6);
 for(let i=0;i<w.count;i++){
  const k=i*5;
  xyz=Math.max(xyz,Math.hypot(data[k]+bin.readFloatLE(bytes),data[k+1]-bin.readFloatLE(bytes+4),data[k+2]-bin.readFloatLE(bytes+8)));
  uv=Math.max(uv,Math.abs(data[k+3]-bin.readFloatLE(bytes+12)),Math.abs(data[k+4]-bin.readFloatLE(bytes+16)));bytes+=20;
 }
 frames++;
}
assert.equal(bytes,bin.length);assert.ok(xyz<.002&&uv<.00001,`geometry error ${xyz} m, UV ${uv}`);
console.log(`${frames} real volley frames / ${bytes/20} vertex comparisons, max delta ${(xyz*1000).toFixed(4)} mm, UV ${uv.toPrecision(3)}, RGBA ${tex}/255`);
// The Volley comparison is 30 Hz. Replay actual 10 Hz packets too, including
// far-range culling, turn-on of guidance, removal and a fresh idle draw.
let sparse=0,historyError=0,idle=0;
const seen=new Set();
for(const row of rows('sparse')){
 const {w,kind,path,age,count}=row;
 if(age===0){fx.reset();seen.add(kind);}
 const version=fx.buffer.version;
 fx.draw(w,w.ships[0],w.h,.1);
 assert.equal(fx.count,count,`sparse ${kind} at ${age}`);
 assert.equal(mesh.visible,count>0);
 assert.equal(mesh.geometry.drawRange.count,count*1.5);
 if(!w.shots.length){
  assert.equal(fx.live,0);assert.equal(count,0);assert.equal(version,fx.buffer.version,'no idle upload');idle++;continue;
 }
 sparse++;assert.equal(age%3,0);assert.equal(fx.shots[0].age,age);
 assert.equal(fx.shots[0].steps+1,path.length);
 for(let i=0;i<path.length;i++)historyError=Math.max(historyError,fx.shots[0].p[i].distanceTo(path[i]));
 if(count){
  assert.ok(core().distanceTo(w.shots[0].p)<.0003,'sparse head at observed world position');
 }
}
assert.equal(seen.size,5);assert.equal(idle,5);assert.ok(sparse>100&&historyError<.02,`sparse path error ${historyError} m`);
console.log(`${sparse} Flight snapshots at 10 Hz, max history error ${(historyError*1000).toFixed(3)} mm; ${idle} idle draws, no uploads`);
const cap=JSON.parse(file('cap.json'));fx.reset();fx.draw(cap,cap.ships[0],cap.h,0);assert.equal(fx.live,96);assert.equal(fx.count,cap.count);
const reps=1000;
for(let i=0;i<300;i++){fx.reset();fx.draw(cap,cap.ships[0],cap.h,0);}
let start=performance.now();for(let i=0;i<reps;i++)fx.draw(cap,cap.ships[0],cap.h,0);
let steady=(performance.now()-start)/reps;start=performance.now();
for(let i=0;i<reps;i++){fx.reset();fx.draw(cap,cap.ships[0],cap.h,0);}
const cold=(performance.now()-start)/reps;
assert.equal(mesh.geometry.attributes.position.data.array,data);assert.equal(scene.children.length,1);
assert.equal(mesh.material.map.image.data,rgba);assert.ok(fx.count*5<=data.length);
console.log(`96 rounds, ${reps} repeats each: JS compose ${steady.toFixed(4)} ms, cold snapshot ${cold.toFixed(4)} ms, same mesh/texture/buffer; ${data.byteLength+mesh.geometry.index.array.byteLength+rgba.byteLength} static GPU capacity bytes`);
for(const room of [0,5]){fx.draw(cap,cap.ships[0],{room},0);assert.equal(mesh.visible,false);}
fx.draw({...cap,frame:cap.frame+1,events:[],shots:[]},cap.ships[0],cap.h,0);assert.equal(mesh.visible,false);
let predicted=0,flightFrames=0,quietFrames=0,hits=0;
for(const {kind,snapshots,counts,path,muzzle,launch,impact} of rows('moving')){
 fx.reset();let frame=0;
 assert.equal(snapshots[0].frame-launch,2);assert.equal(snapshots.at(-1).shots.length,0);
 assert.equal(impact.frame-launch,path.length);assert.equal(impact.kind,'impact');hits++;
 const ship=snapshots[0].ships[0],target=snapshots[0].ships[1];
 assert.ok(new T.Vector3().copy(target.v).length()>10);
 assert.ok(new T.Vector3().copy(target.p).distanceTo(snapshots.at(-1).ships[1].p)>3);
 for(const w of snapshots){
  const h=w.people.find(p=>p.id===11),s=w.ships[0];assert.equal(s.id,ship.id);
  for(let sub=0;sub<6;sub++){
   const version=fx.buffer.version;
   fx.draw(w,s,h,1/60);
   assert.equal(fx.count,counts[frame++],`kind ${kind} at ${w.frame}:${sub}`);
   if(!w.shots.length){
    assert.equal(fx.live,0);assert.equal(mesh.visible,false);assert.equal(mesh.geometry.drawRange.count,0);
    assert.equal(fx.buffer.version,version);quietFrames++;continue;
   }
   assert.ok(mesh.visible);assert.equal(w.shots[0].target,target.id);assert.equal(w.shots[0].kind,kind);
   if(frame===1)assert.ok(fx.shots[0].p[2].distanceTo(muzzle)<.001,'late observed launch');
   const tick=w.frame-launch+sub/2;
   if(!Number.isInteger(tick)||tick>=path.length)continue;
   const miss=core().distanceTo(path[tick]);if(!sub)assert.ok(miss<.0003);
   predicted=Math.max(predicted,miss);flightFrames++;
  }
 }
 assert.equal(counts.length,frame);
 if(kind===1){
  const draw=(index,dt)=>{const w=snapshots[index];fx.draw(w,w.ships[0],w.people.find(h=>h.id===11),dt);};
  fx.reset();draw(4,0);draw(4,.1);const held=core();draw(4,.09);
  assert.ok(mesh.visible&&core().distanceTo(held)<.0003,'no extrapolation beyond 100 ms');
  draw(4,.04);assert.equal(mesh.visible,false);assert.equal(mesh.geometry.drawRange.count,0);
  for(const [index,steps] of [[7,1],[8,4],[9,7]]){
   draw(index,0);assert.ok(mesh.visible);assert.equal(fx.shots[0].steps,steps,'recover after guided dropout');
   assert.ok(core().distanceTo(snapshots[index].shots[0].p)<.0003);
  }
 }
}
assert.equal(hits,5);assert.equal(quietFrames,30);assert.ok(predicted<.1);
console.log(`Flight: ${hits} moving hits, ${flightFrames} 30 Hz reference checks on 10 Hz wire, max predicted error ${(predicted*1000).toFixed(2)} mm; ${quietFrames} quiet frames`);
fx.dispose();assert.equal(scene.children.length,0);

