// No renderer or DOM: exercise the actual Flight module and installed Three.js.
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {existsSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
assert(existsSync(new URL('../../Playtest/src/lodes.js',import.meta.url)), 'Flight lode builder missing');
const {makeLode}=await import('../../Playtest/src/lodes.js');

function sample(gold,seed){
  const root=makeLode(gold,seed);
  assert(root instanceof T.Group && !root.parent);
  root.updateMatrixWorld();
  assert(root.matrixWorld.equals(new T.Matrix4()));
  const meshes=[];
  root.traverse(o=>{if(o.isMesh) meshes.push(o);});
  assert.equal(meshes.length,1,'one moving object for the velocity pass');
  const [mesh]=meshes;
  assert(mesh.matrixWorld.equals(root.matrixWorld));
  const {geometry,material}=mesh;
  assert.equal(geometry.groups.length,3,'three opaque batches');
  assert(material.every(m=>m.isMeshStandardMaterial && m.depthWrite && !m.transparent));
  const p=geometry.attributes.position;
  let radius=0;
  for(let i=0;i<p.count;i++) radius=Math.max(radius,Math.hypot(p.getX(i),p.getY(i),p.getZ(i)));
  assert(Math.abs(radius-1)<1e-6,'parent scale must equal tip radius');
  return mesh;
}
const data=[],surfaces=[],geometrySet=new Set(),materialSet=new Set(),textures=new Set();
for(let i=0;i<16;i++){
  const gold=i>=8,key=i%8,mesh=sample(gold,key),{geometry:g,material:m}=mesh;
  const {position:p,normal:n,uv}=g.attributes;
  assert.equal(g.groups.reduce((s,b)=>s+b.count,0),p.count);
  assert.equal(uv.count,p.count);assert.equal(n.count,p.count);
  assert(mesh.castShadow && mesh.receiveShadow);
  assert(m[0].roughness>m[1].roughness && m[1].metalness>.5);
  assert(Math.max(...m[2].emissive.toArray())>1,'HDR rock seam');
  assert(gold ? m[1].color.r>m[1].color.b*3 : m[1].color.b>m[1].color.r*3);
  const vertices=new Float32Array(5*p.count);
  for(let j=0;j<p.count;j++){
    const unit=Math.hypot(n.getX(j),n.getY(j),n.getZ(j));
    assert(Math.abs(unit-1)<1e-6);
    vertices.set([p.getX(j),p.getY(j),p.getZ(j),uv.getX(j),uv.getY(j)],j*5);
  }
  assert(m[0].map?.isDataTexture && m[0].bumpMap===m[0].map,'expected offline fractured stone detail');
  assert(m[1].map?.isDataTexture && m[1].emissiveMap===m[1].map,'expected crystal growth bands');
  for(let slot=0;slot<2;slot++){
    const tex=m[slot].map;const {data:rgba,width,height}=tex.image;
    textures.add(tex);
    assert(new Set(rgba).size>90);
    if(i===0 && process.argv[2]) writeFileSync(join(process.argv[2],`map${slot}.bin`),Buffer.concat([Buffer.from(new Int32Array([width,height]).buffer),Buffer.from(rgba)]));
  }
  const batch=new Int32Array(g.groups.map(b=>b.count));
  data.push(Buffer.from(batch.buffer),Buffer.from(vertices.buffer));
  if(!key) surfaces.push(m.map(mat=>({color:mat.color.toArray(),emission:mat.emissive.clone().multiplyScalar(mat.emissiveIntensity).toArray(),roughness:mat.roughness,metalness:mat.metalness})));
  geometrySet.add(g);m.forEach(mat=>materialSet.add(mat));
  const b=sample(gold,key-2048);
  assert.notEqual(mesh.parent,b.parent);assert.notEqual(mesh,b);assert.equal(g,b.geometry);assert.equal(m,b.material);
  mesh.parent.position.x=75;mesh.parent.scale.setScalar(9);assert.equal(b.parent.position.x,0);assert.equal(b.parent.scale.x,1);
}
for(let i=0;i<4096;i++){
  const m=makeLode((i%17)<8,Math.imul(i,48037)).children[0];
  assert(geometrySet.has(m.geometry) && m.material.every(x=>materialSet.has(x)));
}
assert.equal(geometrySet.size,16);assert.equal(materialSet.size,6);
if(process.argv[2]){
  writeFileSync(join(process.argv[2],'flight.bin'),Buffer.concat(data));
  writeFileSync(join(process.argv[2],'surfaces.json'),JSON.stringify(surfaces));
}
const {disposeLodes}=await import('../../Playtest/src/lodes.js');
let disposed=0;
assert.equal(textures.size,2);
for(const item of [...geometrySet,...materialSet,...textures]) item.addEventListener('dispose',()=>disposed++);
disposeLodes();disposeLodes();assert.equal(disposed,geometrySet.size+materialSet.size+textures.size);
assert(!geometrySet.has(sample(false,1).geometry));disposeLodes();
console.log('Flight: 3 PBR batches, 16 geometries / 6 materials across 4096 spawns, transform isolation and teardown OK.');
