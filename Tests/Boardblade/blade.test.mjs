import test from 'node:test';
import assert from 'node:assert/strict';
import {scene,takes,V} from './fixture.mjs';
import {marker,centerline,grip} from './points.mjs';
for(const key of Object.keys(takes).filter(k=>takes[k][24].action==='cutlass'))test(key+': live tip leads a single attached crescent, never a departing bolt',()=>{
 const f=scene(key),a=f.attacker,b=f.victim;
 const axis=b.position.clone().sub(a.position).normalize(),side=V(0,1,0).cross(axis);
 const samples=[];
 for(let i=0;i<=24;i++){
  const {trail}=f.draw(i),line=centerline(trail,false),edge=marker(a,f.rank,false),chest=V(0,1.24,.14).applyMatrix4(b.matrix);
  if(i<=9)assert.ok(line.length,'missing attack arc');
  if(i>=13)assert.ok(!line.length,'attack shape still reads as striking during recovery');
  if(line.length){
   assert.ok(edge.distanceTo(line[0])<.001,`tip/arc split by ${edge.distanceTo(line[0]).toFixed(3)} m at frame ${i}`);
   if(i===6){assert.ok(line.at(-1).distanceTo(chest)<.001,'missed the actual reacting chest');
    const bend=line[6].clone().sub(line[0].clone().lerp(line.at(-1),.5));assert.ok(bend.dot(side)>.17,'bend crossed the grip side');}
   const s=trail.geometry.attributes.position;
   const width=V().fromBufferAttribute(s,6*24).distanceTo(V().fromBufferAttribute(s,6*24+12));
   samples.push(width);
  }
 }
 assert.ok(samples[0]<samples[6]*.52,'initial edge already as thick as strike');
 assert.ok(samples.at(-1)<samples[6]*.38,'no taper into recovery');f.fence.reset();
});
