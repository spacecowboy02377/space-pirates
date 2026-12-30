import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import assert from 'node:assert/strict';

export function geometry(Stations,fixtures,capture){
 assert.equal(typeof Stations,'function','missing Flight station renderer');
 const roots=[new T.Group(),new T.Group()];
 const kit=new Stations(...roots);
 const batches=roots.map(root=>{
  assert.equal(root.children.length,1);
  assert.equal(root.children.filter(o=>o.isMesh).length,0,'dynamic sign counted as a static Shipyard fitting');
  const mesh=root.getObjectByProperty('isMesh',true);
  assert.ok(!mesh.visible&&mesh.isMesh&&!mesh.castShadow&&!mesh.receiveShadow);
  assert.ok(!Array.isArray(mesh.material)&&mesh.material.depthTest&&mesh.material.depthWrite&&!mesh.material.transparent);
  assert.equal(mesh.scale.x,-1,'one reflection of simulation +X');
  assert.equal(mesh.geometry.groups.length,0,'no extra draw groups');
  assert.deepEqual(mesh.position.toArray(),[0,0,0]);
  return mesh;
 });
 assert.equal(batches[0].material,batches[1].material);
 const released=new Set(),resources=[...batches.map(m=>m.geometry),batches[0].material,batches[0].material.map];
 for(const r of resources)r.addEventListener('dispose',()=>{assert.ok(!released.has(r),'duplicate dispose');released.add(r);});
 const palette=batches[0].material.map.image.data;
 assert.deepEqual(Array.from(palette),capture.rgba);
 const stats=[0,0];
 for(const [layer,m] of batches.entries()){
  const {position:p,uv}=m.geometry.attributes,record=capture.meshes[layer];
  assert.equal(p.count,uv.count);assert.equal(record.xyz.length,p.array.length);
  for(const [actual,expected] of [[p.array,record.xyz],[uv.array,record.uv]]){
   assert.equal(expected.length,actual.length);
   actual.forEach((x,i)=>assert.ok(Number.isFinite(x)&&Math.abs(x-expected[i])<.00001,`Unity / Flight layer ${layer}, component ${i}: ${x} vs ${expected[i]}`));
  }
  for(let k=0;k<p.count;k++)assert.ok(p.getY(k)>2*layer+.055&&p.getY(k)<=2*layer+.1201,'non-flush marker');
 }
 for(const f of fixtures){
  const draw=()=>kit.draw(f,f.ship,f.h,{useLabel:f.useLabel});draw();
  const layer=f.h.room===0?0:1,mesh=batches[layer],g=mesh.geometry;
  assert.equal(batches[1-layer].visible,false,`${f.name} wrong deck`);
  assert.equal(mesh.visible,!!f.show,`${f.name} visibility`);
  const version=g.index.version;draw();assert.equal(g.index.version,version,'idle upload');
  if(!f.show){assert.equal(f.indices,null);continue;}
  assert.ok(g.drawRange.count>0&&g.drawRange.count%3===0&&g.drawRange.count<=3*700,'triangle budget');
  stats[layer]=Math.max(stats[layer],g.drawRange.count/3);
  const indices=g.index.array.slice(g.drawRange.start,g.drawRange.start+g.drawRange.count);
  assert.deepEqual(Array.from(indices),f.indices,f.name+' submitted indices');
  const p=g.attributes.position,uv=g.attributes.uv,focus=new T.Box3(),tri=new T.Triangle();
  for(let i=0;i<indices.length;i+=3){
   tri.setFromAttributeAndIndices(p,indices[i],indices[i+1],indices[i+2]);
   assert.ok(tri.getNormal(new T.Vector3()).y>.9999,`${f.name} upside down or degenerate face ${i}`);
   if(Math.floor(uv.getX(indices[i])*palette.length/4)===7)for(const v of [tri.a,tri.b,tri.c])focus.expandByPoint(v);
  }
  assert.equal(focus.isEmpty(),!f.focus,`${f.name} live enamel`);
  if(f.focus){
   const c=focus.getCenter(new T.Vector3()),span=focus.getSize(new T.Vector3());
   assert.ok(Math.abs(c.x-f.site.x)<.001&&Math.abs(c.z-f.site.z)<.001,`${f.name}: focus not centred on Nearby`);
   assert.ok(span.x>.98&&span.z>1.0&&span.x<=3.1&&span.z<=3.25,`${f.name} focus envelope`);
  }
 }
 kit.reset();assert.ok(batches.every(m=>!m.visible));
 const f=fixtures[0];kit.draw(f,f.ship,f.h,{useLabel:f.useLabel});assert.equal(batches[0].visible,true);
 kit.dispose();kit.dispose();kit.draw(f,f.ship,f.h,{useLabel:f.useLabel});
 assert.equal(released.size,resources.length);assert.ok(roots.every(r=>r.children.length===0));
 console.log(`One opaque batch, max ${stats[0]} cabin / ${stats[1]} deck triangles; paired vertices, indices, focus, reset & teardown.`);
}
