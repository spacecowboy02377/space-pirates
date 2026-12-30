// No renderer or browser: inspect the actual Three scene submitted by the guide.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Berth} from '../../Playtest/src/berth.js';

const port=new T.Group();port.rotation.x=-.05;
const guide=new Berth(port);
function visible(){const meshes=[];port.traverseVisible(o=>{if(o.isMesh)meshes.push(o);});return meshes;}
function check({w,s,h,port:p},signal,label){
 port.position.set(-p.x,p.y,p.z);guide.draw(w,s,h,1/30);
 const meshes=visible();
 if(signal==='Dark')return assert.equal(meshes.length,0,label);
 assert.ok(meshes.length>0&&meshes.length<=4,`${label}: ${meshes.length} visible meshes`);
 const lamps=meshes.filter(m=>m.material.isMeshBasicMaterial);
 assert.ok(lamps.length>0,label);
 for(const lamp of lamps){
  const {r,g,b}=lamp.material.color;
  if(signal==='Barred')assert.ok(r>g*4&&r>b*4,label);
  if(signal==='Clear')assert.ok(g>r*4&&b>r*3,label);
  if(['Moored','Approach','Standby'].includes(signal))assert.ok(r>g&&g>b,label);
  assert.ok(!lamp.material.transparent&&lamp.material.depthTest&&lamp.material.depthWrite,label+': occluded by port');
 }
 const pilot=h.room===1&&h.rank===2;
 if(['Moored','Standby'].includes(signal)||!pilot){
  assert.equal(guide.gate.visible,false,label+': no projected navigation gate');
  assert.equal(meshes.length,3,label+': mounted fittings stay visible');
  return assert.equal(lamps.length,1,label+': lamps only');
 }
 assert.equal(lamps.length,2,label+': mounted lanterns plus a swept threshold');
 const gate=lamps[1],verts=gate.geometry.getAttribute('position');
 const dir=new T.Vector3(-s.p.x,s.p.y,s.p.z).sub(port.position).normalize();
 port.updateMatrixWorld();
 const forward=new T.Vector3(0,0,1).transformDirection(gate.matrixWorld);
 assert.ok(dir.dot(forward)>.9999,label+': threshold faces the ship, not the far side of the ring');
 const rings=[];
 for(let i=0;i<verts.count;i++){
  const v=new T.Vector3().fromBufferAttribute(verts,i),r=v.length();
  assert.ok(v.z>78&&Math.abs(v.x)>13.9,label+': open lane, no strut through the hub or centreline');
  if(Math.abs(r-99)<.5)rings.push(v);
 }
 assert.ok(rings.length>100&&rings.some(v=>v.y>17)&&rings.some(v=>v.y<-8),label+': true 99 m gate');
 assert.ok(lamps[0].material.map.isDataTexture&&lamps[0].material.map===gate.material.map,'shared procedural light');
}
assert.equal(visible().length,0,'quiet before first snapshot');
const samples=JSON.parse(readFileSync(join(process.argv[2],'samples.json')));
for(const {label,signal,payload} of samples)check(JSON.parse(payload),signal,label);
guide.reset();assert.equal(visible().length,0,'reset removes old clearance');
console.log(`PASS: ${samples.length} Three signal checks on managed snapshots`);

// Compare the managed mesh builder with the real buffer attributes and phase ramp.
const blob=readFileSync(join(process.argv[2],'geometry.bin'));let at=0;
function word(){at+=4;return blob.readUInt32LE(at-4);}
function near(x,tol=.00004){at+=4;const y=blob.readFloatLE(at-4);assert.ok(Math.abs(x-y)<tol,`at ${at}: ${x} vs ${y}`);}
const load=label=>JSON.parse(samples.find(x=>x.label===label).payload);
function frame(sample,dt=0){guide.draw(sample.w,sample.s,sample.h,dt);return visible();}
const open=frame(load('slip 0')),barred=load('barred 0');
const geo=open.map(o=>o.geometry);geo.push(frame(barred).at(-1).geometry);
assert.notEqual(geo[3],geo[4],'distinct barred semaphore silhouette');
for(const g of geo){
 const pos=g.getAttribute('position'),uv=g.getAttribute('uv');
 assert.equal(word(),pos.count);assert.equal(word(),g.index.count);
 for(const v of pos.array)near(v);for(const v of uv.array)near(v);
 for(const i of g.index.array){assert.equal(word(),i);assert.ok(i<pos.count);}
 for(let i=0;i<g.index.count;i+=3){
  const [p,q,r]=[0,1,2].map(k=>new T.Vector3().fromBufferAttribute(pos,g.index.getX(i+k)));
  assert.ok(q.sub(p).cross(r.sub(p)).lengthSq()>1e-10,'no degenerate triangles');
 }
}
const map=open[2].material.map;
for(let i=0;i<map.image.data.length;i+=4)assert.ok(Math.abs(blob[at++]-map.image.data[i])<=1,'ramp parity');
for(const label of ['officer','moored','slip 0','clear 0','barred 0']){
 const scene=load(label),before=JSON.stringify(scene);guide.reset();
 const color=new Set(),offsets=new Set();
 for(let i=0;i<120;i++){
  const meshes=frame(scene,i?1/60:0),mat=meshes[2].material;
  for(const c of mat.color.toArray())near(c);
  near(mat.map.offset.x);color.add(mat.color.r);offsets.add(mat.map.offset.x);
  for(const mesh of meshes)assert.ok(geo.includes(mesh.geometry),'no per-frame mesh rebuilds');
 }
 assert.equal(JSON.stringify(scene),before,'read-only snapshot');
 if(label==='slip 0'||label==='clear 0')assert.ok(offsets.size>90,'gate must sweep');
 if(label==='barred 0')assert.ok(offsets.size===1&&color.size>10,'stop chase and flash red');
 if(label==='moored')assert.equal(offsets.size+color.size,2,'quiet when moored');
}
console.log('PASS: geometry, light map and 600 frame shader input comparisons');

// Hold the centre at 96 m and yaw every approved ship across both versions of the gate.
const fleet=Object.values(JSON.parse(readFileSync('Art/Anchors/fleet.json')));
let cases=0,minGap=Infinity;
for(const label of ['clear 0','barred 0']){
 const data=load(label);guide.reset();
 const getPositions=()=>frame(data).at(-1).geometry.getAttribute('position');
 const initial=getPositions(),radii=Array.from({length:initial.count},(_,i)=>new T.Vector3().fromBufferAttribute(initial,i).length());
 for(let i=-90;i<=90;i+=5){
  const a=i*Math.PI/180;data.s.f={x:Math.sin(a),y:Math.cos(a)*Math.sin(.05),z:Math.cos(a)*Math.cos(.05)};
  const pos=getPositions();let half=Infinity;
  for(let k=0;k<pos.count;k++){
   const p=new T.Vector3().fromBufferAttribute(pos,k);half=Math.min(half,Math.abs(p.x));
   near(p.x,.00008);near(p.z,.00008);
   assert.ok(Math.abs(radii[k]-p.length())<.0001,'opening must not move the docking threshold');
  }
  for(const {bounds:b,name} of fleet){
   const span=Math.abs(Math.cos(a))*Math.max(-b.min[0],b.max[0])+Math.abs(Math.sin(a))*Math.max(-b.min[2],b.max[2]);
   minGap=Math.min(minGap,half-span);cases++;assert.ok(half-span>2,`${label} ${name} at ${i}°: ${half-span} m`);
  }
 }
}
console.log(`PASS: ${cases} yaw / signal / hull checks, min lateral margin ${minGap.toFixed(2)} m`);
assert.equal(at,blob.length,'all C# output consumed');
writeFileSync(join(process.argv[2],'yaw.json'),JSON.stringify({cases,minGap}));
guide.dispose();assert.equal(port.children.length,0,'teardown leaves no orphan markers');
