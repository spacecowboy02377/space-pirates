// Replay the full C# update path on actual Flight GLBs. Unity removes faces;
// Flight discards fragments, so compare the pose/normal arrays and anchors,
// not the different topology each renderer uses for a puncture.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {Group,MeshStandardMaterial} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {CanvasWind} from '../../Playtest/src/canvas-wind.js';
const read=path=>readFileSync(new URL('../../'+path,import.meta.url));
const rows=read('Tests/CanvasWind/obj/sparse.jsonl').toString('utf8').trim().split(/\r?\n/).map(JSON.parse);
const samples=read('Tests/CanvasWind/obj/sparse.bin');
const loader=new GLTFLoader().register(()=>({name:'ClothOnly',loadMaterial:async()=>new MeshStandardMaterial()}));
let consumed=0;
const report=[];
for(const {design,panels,actual} of JSON.parse(read('Evidence/CanvasWind/managed.json'))){
 const bytes=read(`Art/Shipyard/Web/${String(design).padStart(2,'0')}.glb`);
 const {scene}=await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'');
 const boat=new Vessel(new Group(),{clone:()=>scene.clone(true)},actual.ship);
 const wind=boat.canvasWind??new CanvasWind(boat.model,boat.damage);
 const meshes=panels.map(({name})=>boat.model.getObjectByName(name));
 const clean=meshes.map(m=>m.geometry);
 let maxM=0,maxNormal=0,maxAnchor=0,vertices=0,sparseDraws=0,sparsePoses=0,poses=0,repairs=0;
 const versions=new Map();
 for(const {label,ship,frame,holes,metres,dt,updates,missing,anchors,offset} of rows.filter(r=>r.ship.design===design)){
  const info=`${design} ${label} @ ${frame}`;
  assert.equal(offset,consumed);wind.update({frame,holes},ship,metres,dt);
  assert.equal(boat.damage.anchor.size,holes.length,info+' obsolete anchors');
  assert.equal(missing>0,holes.length>0);
  for(const [j,hole] of holes.entries()){
   const a=boat.damage.anchor.get(hole.id),b=anchors[j];
   maxAnchor=Math.max(maxAnchor,Math.hypot(a.x+b[0],a.y-b[1],a.z-b[2]));
   assert.ok(maxAnchor<1e-5,info+' torn centre');
  }
  for(const [i,bank] of boat.damage.holes.entries()){
   const hits=holes.filter(h=>h.zone===i+5);
   for(const [j,v] of bank.entries()){
    if(j>=hits.length){assert.equal(v.w,0,info+' lingering shader cut');continue;}
    const c=boat.damage.anchor.get(hits[j].id);
    assert.deepEqual(v.toArray(),[c.x,c.y,c.z,.86+.044*hits[j].loss]);
   }
  }
  let draws=0;
  for(const [i,mesh] of meshes.entries()){
   const g=mesh.geometry;
   if(g===clean[i]){assert.ok(metres>=180||ship.mode===3||ship.mode===4,info+' missing near pose');continue;}
   assert.equal(g.index.version,0,info+' index upload');
   assert.equal(g.attributes.uv.version,0,info+' uv upload');
   assert.deepEqual(g.index.array,clean[i].index.array,info+' shader tear must preserve topology');
   const v=g.attributes.position.version;
   assert.equal(v,g.attributes.normal.version,info+' uneven lighting uploads');
   draws+=v-(versions.get(g)??0);versions.set(g,v);
   if(!updates)continue;
   for(const key of ['position','normal']){
    const a=g.attributes[key].array,b=new Float32Array(samples.buffer,samples.byteOffset+consumed,a.length);
    consumed+=a.byteLength;let err=0;
    for(let k=0;k<a.length;k+=3)err=Math.max(err,(a[k]+b[k])**2+(a[k+1]-b[k+1])**2+(a[k+2]-b[k+2])**2);
    if(key==='position'){maxM=Math.max(maxM,Math.sqrt(err));vertices+=a.length/3;}else maxNormal=Math.max(maxNormal,Math.sqrt(err));
   }
  }
  assert.equal(draws,updates,info+' update budget');
  assert.ok(maxM<.0001&&maxNormal<.0002,`${info}: ${maxM} m / ${maxNormal} normal`);
  if(updates)poses++;
  if(label==='sparse'){sparseDraws++;if(draws)sparsePoses++;}
  if(label==='patched')repairs++;
 }
 assert.equal(repairs,3);assert.equal(sparseDraws,72);assert.equal(sparsePoses,36);
 wind.dispose();boat.dispose();
 const summary={design,poses,vertices,maxM,maxNormal,maxAnchor,sparseDraws,sparsePoses,repairs};
 report.push(summary);console.log(summary);
}
assert.equal(report.length,4);assert.equal(consumed,samples.byteLength);
writeFileSync(new URL('../../Evidence/CanvasWind/sparse.json',import.meta.url),JSON.stringify(report,null,2));
