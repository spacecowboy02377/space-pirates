// Validate the actual C# batch against the JS mesh, including axes, UVs and sparse arrival phase.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {createHash} from 'node:crypto';
import {Scene} from '../../Playtest/node_modules/three/build/three.module.js';
import {Salvos} from '../../Playtest/src/salvos.js';
const scratch=process.env.TMPDIR;assert(/SalvoSight|BallisticGlow/.test(scratch));
const archived=readFileSync(new URL('../../Evidence/FleetPerf/reference-src/salvos.js',import.meta.url));
assert.equal(createHash('sha256').update(archived).digest('hex'),
 JSON.parse(readFileSync(new URL('../../Evidence/SalvoSight/capture.json',import.meta.url))).inputs['src/salvos.js']);
const three=new URL('../../Playtest/node_modules/three/build/three.module.js',import.meta.url);
const previous=await import('data:text/javascript,'+encodeURIComponent(archived.toString().replace("'three'",JSON.stringify(three.href))));
const before=new previous.Salvos(new Scene());
const load=name=>readFileSync(join(scratch,name+'.jsonl'),'utf8').trim().split(/\r?\n/).map(JSON.parse);
const [name='incoming',reference]=process.argv.slice(2);
const tape=load(name),old=reference&&load(reference),fx=new Salvos(new Scene());
if(old)assert.equal(old.length,tape.length);
const data={frames:0,vertices:0,maxError:0,maxUV:0,idle:0,changedUV:0,keys:[],trajectory:null};
const digest=createHash('sha256');let w,s,h,kind;
data.changedHeads=0;data.changedJsUV=0;data.maxInset=0;
assert.deepEqual(before.mesh.material.map.image.data,fx.mesh.material.map.image.data);
for(const [i,row] of tape.entries()){
 const {vertices,packet,key,...meta}=row;
 digest.update(JSON.stringify({key,packet,...meta}));
 if(!row.tick){before.reset();fx.reset();w=null;kind=row.kind;data.keys.push(key);continue;}
 // A trimmed pre-roll can start between sends. No earlier observed shot is in play.
 if(!w&&!packet){assert.equal(vertices.length,0);continue;}
 if(packet){
  w=packet.world;h=w.people.find(v=>v.id===packet.id);s=w.ships.find(v=>v.id===h.ship);
 }
 assert.equal(w.frame,row.tick-row.tick%3);
 const version=fx.buffer.version;
 fx.draw(w,s,h,1/30);before.draw(w,s,h,1/30);
 assert.equal(before.count,fx.count);assert.equal(before.mesh.visible,fx.mesh.visible);
 assert.equal(fx.count*5,vertices.length);assert.equal(fx.mesh.visible,fx.count>0);
 if(!fx.count){data.idle++;assert.equal(version,fx.buffer.version);}
 const a=fx.buffer.array;
 let changed=0;
 for(let j=0;j<fx.count*5;j++){
  const delta=Math.abs(before.buffer.array[j]-a[j]);
  if(!delta)continue;
  assert(kind===2&&j<12*5&&j%5>=3,'only UVs on the three gold head cards may change');
  data.maxInset=Math.max(data.maxInset,delta*320/63);changed++;
 }
 if(changed){
  assert.equal(changed,24);data.changedHeads++;data.changedJsUV+=changed;
  const p=fx.shots[0].at(fx.shots[0].v.clone(),-fx.elapsed*30);
  assert(p.distanceTo(s.p)>110,'no changes at close range');
 }
 if(old){
  const {vertices:past,...r}=old[i],{vertices:current,...t}=row;
  assert.deepEqual(r,t);assert.equal(past.length,current.length);
  for(let k=0;k<current.length;k++)if(current[k]!==past[k]){
   assert(k%5>=3,'geometry/overdraw must stay identical');data.changedUV++;
  }
 }
 for(let j=0;j<vertices.length;j+=5){
  data.maxError=Math.max(data.maxError,Math.hypot(a[j]+vertices[j],a[j+1]-vertices[j+1],a[j+2]-vertices[j+2]));
  data.maxUV=Math.max(data.maxUV,Math.abs(a[j+3]-vertices[j+3]),Math.abs(a[j+4]-vertices[j+4]));
 }
 data.frames++;data.vertices+=fx.count;
}
assert.equal(data.keys.length,name==='planet'?4:14);
assert(data.maxError<.002&&data.maxUV<1e-5&&data.idle>0);
assert(data.changedHeads>0&&data.maxInset<=.080001);
if(old)assert.equal(data.changedJsUV,data.changedUV);
data.trajectory=digest.digest('hex');
console.log(data);writeFileSync(join(scratch,name+'-paired.json'),JSON.stringify(data,null,2));fx.dispose();before.dispose();
