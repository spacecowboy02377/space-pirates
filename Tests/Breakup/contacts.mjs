// Recover the pre-split rigid pose from primary-pass geometry witnesses, not s.p or the snap target.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {Vector3,Matrix4,Triangle,MeshStandardMaterial} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {root,sha} from '../FleetPerf/site.mjs';
import {dir as out} from './input.mjs';
const {samples,assets,managed}=JSON.parse(readFileSync(join(out,'samples.json')));
const loader=new GLTFLoader().register(()=>({name:'Measure',loadMaterial:async()=>new MeshStandardMaterial()}));
const meshes={};
for(const bank of ['full','lod']){
 const rel='hull/'+(bank==='lod'?'lod/':'')+'24.glb';
 const data=readFileSync(join(root,managed.stage,'Flight',rel));assert.equal(sha(data),assets[rel]);
 const m=(await loader.parseAsync(data.buffer.slice(data.byteOffset,data.byteOffset+data.byteLength),'')).scene;
 m.updateMatrixWorld(true);meshes[bank]=m;
}
const v=a=>new Vector3(...a);
function basis(x,y){
 x.normalize();const z=new Vector3().crossVectors(x,y).normalize();return new Matrix4().makeBasis(x,new Vector3().crossVectors(z,x),z);
}
function pose(r,model){
 const ref=r.sections.map(t=>{const m=model.getObjectByName(t.mesh),g=m.geometry;return new Vector3().fromBufferAttribute(g.attributes.position,g.index?.getX(0)??0).applyMatrix4(m.matrixWorld);});
 const world=r.sections.map(t=>v(t.vertex));
 const axes=p=>basis(p[0].clone().sub(p[1]),p[2].clone().sub(p[1]));
 const transform=axes(world).multiply(axes(ref).invert()).setPosition(v(r.subject));
 const error=Math.max(...ref.map((p,k)=>p.clone().applyMatrix4(transform).distanceTo(world[k])));
 assert.ok(error<.0002,`observed section registration ${error}`);return {transform,error};
}
function closest(model,at){
 const tri=new Triangle(),q=new Vector3(),point=new Vector3();let gap=Infinity,near;
 model.traverse(m=>{
  if(!m.isMesh)return;
  const g=m.geometry,index=g.index,p=g.attributes.position,local=m.worldToLocal(at.clone());
  if(!g.boundingBox)g.computeBoundingBox();if(g.boundingBox.distanceToPoint(local)>gap)return;
  const id=i=>index?index.getX(i):i;
  for(let i=0;i<(index?.count??p.count);i+=3){
   tri.setFromAttributeAndIndices(p,id(i),id(i+1),id(i+2));tri.closestPointToPoint(local,q);m.localToWorld(q);
   const d=q.distanceTo(at);if(d<gap){gap=d;near=m.name;point.copy(q);}
  }
 });return {gap,near,point};
}
const results=[];
for(const r of samples.filter(s=>s.view==='eye'&&s.mode===1&&['tool','boarded','approach0','approach9','approach12'].includes(s.tag))){
 const model=meshes[r.model],{transform,error}=pose(r,model);
 for(const b of r.scars)if(b.submitted){
  const p=v(b.point),local=p.clone().applyMatrix4(transform.clone().invert());
  const {gap,near,point}=closest(model,local),nearest=point.applyMatrix4(transform);
  const cut=v(r.cut).applyMatrix4(transform);const offset=b.zone===5?cut.distanceTo(p):null;
  if(offset!==null)assert.ok(Math.abs(offset-b.anchorError)<.0002);
  results.push({name:r.name,tag:r.tag,model:r.model,hole:b.hole,zone:b.zone,position:p.toArray(),mesh:near,surface:nearest.toArray(),gap,cutOffset:offset,poseError:error});
 }
}
const max=(rows,k)=>Math.max(...rows.map(q=>q[k]));
for(const bank of ['full','lod']){
 const set=results.filter(q=>q.model===bank),shell=set.filter(q=>q.zone===1),cloth=set.filter(q=>q.zone===5);
 assert.ok(shell.length&&cloth.length);console.log(bank,'shell',shell.length,'max centre to skin',max(shell,'gap'),'m; posted tool max from rest cloth',max(cloth,'gap'),'m; pose residual',max(set,'poseError'));
}
writeFileSync(join(out,'contacts.json'),JSON.stringify(results,null,1));
