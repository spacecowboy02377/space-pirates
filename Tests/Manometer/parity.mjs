import {readFileSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {fileURLToPath} from 'node:url';
import {resolve} from 'node:path';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Manometer} from '../../Playtest/src/manometer.js';
import {Stations} from '../../Playtest/src/stations.js';
assert.equal(resolve('..'),fileURLToPath(new URL('../../Evidence/Manometer',import.meta.url)),'run python -B Tests/Manometer/check.py');
const load=f=>JSON.parse(readFileSync(f,'utf8'));
const native=load('parts.json'),layout=load('layout.json'),tape=load('tape.json');
const records=readFileSync('frames.jsonl','utf8').trim().split(/\r?\n/).map(s=>JSON.parse(s));
const cabin=new T.Group(),dial=new Manometer(cabin),root=dial.root;
const compare=(a,b)=>{assert.equal(a.length,b.length);a.forEach((x,i)=>assert.ok(Math.abs(x-b[i])<.000002,`component ${i}: ${x} vs ${b[i]}`));};
compare(native.pos,root.position.toArray());compare(native.q,root.quaternion.toArray());
assert.deepEqual(root.scale.toArray(),[-1,1,1]);
assert.deepEqual(native.rgba,Array.from(dial.needle.material.map.image.data));
let triangles=0;
for(const [i,m] of root.children.entries()){
 const g=m.geometry,record=native.meshes[i];
 compare(record.xyz,g.attributes.position.array);compare(record.uv,g.attributes.uv.array);
 assert.deepEqual(record.index,Array.from(g.index.array));triangles+=record.index.length/3;
 const tri=new T.Triangle();
 for(let k=0;k<g.index.count;k+=3){
  tri.setFromAttributeAndIndices(g.attributes.position,...record.index.slice(k,k+3));
  assert.ok(tri.getArea()>1e-8,'degenerate cut');
  if(i>0)assert.ok(tri.getNormal(new T.Vector3()).z<-.999,'reversed face');
 }
}
const report={triangles,frames:[],samples:tape.length};
const owner=Object.freeze({id:15,mode:0}),viewer={room:0,ship:15};
let alarms=0,clears=0,prior=null,largestError=0;
for(const s of tape){
 dial.draw({...owner,...s},viewer);
 const degrees=dial.needle.rotation.z*180/Math.PI;
 assert.ok(Math.abs(degrees-(125-s.pressure*2.5))<.0001);
 largestError=Math.max(largestError,Math.abs(degrees-s.angle));
 assert.equal(dial.flag.visible,s.pressure<=28);assert.equal(dial.flag.visible,s.low);
 if(prior!==null&&prior!==dial.flag.visible){if(dial.flag.visible)alarms++;else clears++;}
 prior=dial.flag.visible;
}
assert.ok(largestError<.001);Object.assign(report,{largestError,alarms,clears});
assert.equal(alarms,1);assert.equal(clears,1);
for(const f of records){
 const hand=f.world.people.find(h=>h.id===f.id),ship=f.world.ships.find(s=>s.id===(hand.aboard||hand.ship));
 dial.draw(ship,hand);assert.ok(dial.root.visible);assert.equal(dial.flag.visible,f.low);compare(f.needle,dial.needle.quaternion.toArray());
 report.frames.push({name:f.name,design:ship.design,frame:f.world.frame,x:hand.x,z:hand.z,pressure:ship.pressure,air:ship.air,low:f.low,angle:dial.needle.rotation.z*180/Math.PI});
}
assert.ok(report.frames.some(f=>f.name==='aboard'&&f.low&&f.design===5));
assert.ok(tape.some(s=>!s.open&&s.pressure<=28)&&tape.some(s=>!s.open&&s.pressure>99&&s.air<60));
// Compare C# layout with the Flight export, including shape and transformed bounds.
const live=load(new URL('../../Art/Fitout/cabin.json',import.meta.url));
assert.equal(layout.length,live.length);
const box=new T.Box3();
for(let k=0;k<=100;k++){
 dial.draw({...owner,pressure:k},viewer);root.updateMatrixWorld();box.expandByObject(root,true);
}
const contacts=new Set();
for(const [i,p] of layout.entries()){
 for(const key of ['tag','pipe','hex','surface'])assert.equal(live[i][key],p[key]);
 const keys=['x','y','z','w','h','d','yaw','bank','glow'];compare(keys.map(k=>p[k]),keys.map(k=>live[i][k]));
 const angles=new T.Euler(0,-p.yaw*Math.PI/180,-p.bank*Math.PI/180,'YXZ');
 const local=new T.Matrix4().makeRotationFromEuler(angles).setPosition(-p.x,p.y,p.z);
 const half=new T.Vector3(p.w/2,p.h/2,p.d/2).addScalar(-.0001);
 const other=new T.Box3(half.clone().negate(),half.clone()).applyMatrix4(local);
 if(!box.intersectsBox(other))continue;
 // Conservative oriented-box test: even the circumscribing boxes of cylinders must clear all triangles.
 for(const m of root.children){
  const inv=local.clone().invert().multiply(m.matrixWorld),g=m.geometry,tri=new T.Triangle();
  const limits=new T.Box3(half.clone().negate(),half);
  for(let j=0;j<g.index.count;j+=3){
   tri.setFromAttributeAndIndices(g.attributes.position,...g.index.array.slice(j,j+3));
   for(const pt of [tri.a,tri.b,tri.c]){
    pt.applyMatrix4(inv);
    if(p.tag==='lintel'&&Math.abs(pt.z+p.d*.5)<.00001&&Math.abs(pt.y)<half.y&&Math.abs(pt.x)<half.x)contacts.add([pt.x,pt.y].map(n=>n.toFixed(4)).join(','));
   }
   assert.ok(!limits.intersectsTriangle(tri),`overlap ${m.name} / ${p.tag}`);
  }
 }
}
const touches=contacts.size;
assert.ok(box.min.z>16&&box.min.y>2.5&&touches>0,'clear the walk clamp, sit on the lintel');
const marker=new Stations(cabin,new T.Group());
marker.draw({people:[]},owner,{...viewer,hp:240},{useLabel:'Man Starboard 1'});
const signs=new T.Box3().setFromObject(marker.lower.mount,true);
assert.ok(!signs.intersectsBox(box)&&signs.max.z<box.min.z-4);
Object.assign(report,{bounds:box,layout:layout.length,lintelContacts:touches,markerClearanceZ:box.min.z-signs.max.z});
marker.dispose();dial.dispose();
writeFileSync('../cpu.json',JSON.stringify(report,null,2)+'\n');
console.log(`Mesh/palette parity, ${records.length} native camera frames, ${tape.length} leak/recovery samples, ${layout.length} cabin bounds, ${touches} lintel contacts.`);
