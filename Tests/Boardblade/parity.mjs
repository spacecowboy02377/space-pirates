import {readFileSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {T,V,tag,out,takes,scene,axis} from './fixture.mjs';
import {marker,centerline} from './points.mjs';
const dest=new URL(tag+'/',out),data=readFileSync(new URL(axis?'axis-native.jsonl':'native.jsonl',dest),'utf8').trim().split(/\r?\n/).map(JSON.parse);
const mat=a=>new T.Matrix4().compose(V().fromArray(a),new T.Quaternion().fromArray(a,3),V().fromArray(a,7));
const stats={frames:0,active:0,sections:0,poses:0,worstMatrix:0,otherRoots:0,worstLine:0,worstMesh:0,worstNativeBladeGap:0,worstWebBladeGap:0,shots:[]};
function check(a,b,field='worstMatrix'){stats[field]=Math.max(stats[field],...a.elements.map((c,j)=>Math.abs(c-mat(b).elements[j])));}
for(const key of Object.keys(takes))for(const reflect of [false,true]){
 const f=scene(key,reflect),gun=f.action==='bullet',rows=data.filter(r=>r.key===key&&r.reflect===reflect);assert.equal(rows.length,34);
 const desc={key,basis:reflect?'Flight -X':'Unity +X',active:0,surfacePoints:rows[0].vertices,peak:0};
 for(const {i,from,to,idle,bones,line,center} of rows){
  const {trail}=f.draw(i);stats.frames++;const a=f.attacker,b=f.victim,rig=a.getObjectByName('PoseRig');
  check(a.matrix,from);check(b.matrix,to,'otherRoots');check(f.other.matrix,idle,'otherRoots');
  const trace=centerline(trail,gun),edge=marker(a,f.rank,gun);
  assert.equal(!!rig?.visible,!!bones,key+' '+i+': skin mismatch');
  if(bones){bones.forEach((v,j)=>check(rig.skeleton.bones[j].matrixWorld,v));stats.poses++;}
  stats.worstMesh=Math.max(stats.worstMesh,edge.distanceTo(V(...center)));
  assert.equal(trace.length,line.length,key+' '+i+': centreline missing');
  if(!line.length)continue;
  stats.active++;desc.active++;stats.sections+=line.length;
  for(const [j,p] of trace.entries())desc.peak=Math.max(desc.peak,p.distanceTo(V(...line[j])));
  if(!gun){
   stats.worstNativeBladeGap=Math.max(stats.worstNativeBladeGap,V(...line[0]).distanceTo(V(...center)));
   stats.worstWebBladeGap=Math.max(stats.worstWebBladeGap,trace[0].distanceTo(edge));
  }
  if(i<=(gun?4:6))assert.ok(trace[0].distanceTo(edge)<.001,`${key} ${i}: detached from weapon`);
  if(i>=(gun?4:6))assert.ok(trace.at(-1).distanceTo(V(0,1.24,.14).applyMatrix4(b.matrix))<.001,'missing contact');
 }
 stats.worstLine=Math.max(stats.worstLine,desc.peak);stats.shots.push(desc);f.fence.reset();
}
assert.equal(stats.frames,data.length);
// Exactly astern, MathF.Sin(pi) and Math.sin(pi) select opposite short turns.
// Track that preexisting idle/target transient separately; do not steer a bystander.
console.log({...stats,shots:stats.shots.length});assert.ok(stats.worstLine<.001&&stats.worstMesh<.00015&&stats.worstMatrix<.00015&&stats.otherRoots<.013,'cross-client error');
writeFileSync(new URL(axis?'axis-parity.json':'parity.json',dest),JSON.stringify(stats,null,2));
if(tag!=='stock')assert.ok(stats.shots.every(s=>s.active>0)&&Math.max(stats.worstNativeBladeGap,stats.worstWebBladeGap)<.001);
