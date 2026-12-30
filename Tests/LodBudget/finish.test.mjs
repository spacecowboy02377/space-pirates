import assert from 'node:assert/strict';
import test from 'node:test';
import {WebGLMaterials} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLMaterials.js';
import {WebGLProperties} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLProperties.js';
import {T,load,keys,meshes,model,allocation,cacheKey,allMaps,geometryDigest,sha,maps} from './inputs.mjs';
const old=await load('fleet'),trial=await load('private');
const fields=['robot','deck','cabin'];
const fitted=y=>Object.fromEntries(fields.map(f=>[f,meshes(y.interior(f))]));
const before=fitted(old),after=fitted(trial);
function extras(y,d){
 const hullMaps=keys.flatMap(k=>meshes(model(y,k)).flatMap(o=>allMaps(o.material)));
 const proposed=new Set(d.flatMap(o=>allMaps(o.material)));
 return [...proposed].filter(t=>hullMaps.some(x=>x.source===t.source)&&!hullMaps.some(x=>allocation(x)===allocation(t)));
}
test('the first repair no longer allocates another set of nine already resident finish textures',()=>{
 const dup=extras(old,before.robot);assert.equal(dup.length,9);
 assert.equal(extras(trial,after.robot).length,0,'duplicate source/cache keys on the first repair');
 for(const k of fields)assert.equal(extras(trial,after[k]).length,0,k);
});
test('static finish views do not recompute UV matrices when refreshing material uniforms',()=>{
 const refresh=WebGLMaterials(null,WebGLProperties()).refreshMaterialUniforms;
 const uniforms=T.UniformsUtils.clone(T.ShaderLib.standard.uniforms);
 const materials=new Set([...keys.flatMap(k=>meshes(model(trial,k))),...after.robot].map(o=>o.material));
 let n=0;const watched=new Set(Object.values(trial.parts).flatMap(p=>Object.values(p)));
 for(const t of watched)t.updateMatrix=function(){n++;T.Texture.prototype.updateMatrix.call(this);};
 try{for(const m of materials)refresh(uniforms,m,1,720,null);}finally{for(const t of watched)delete t.updateMatrix;}
 assert.equal(n,0,'redundant UV matrix recomputations');
});
const imageHash=new WeakMap();
function pixels(t){if(!imageHash.has(t.image))imageHash.set(t.image,sha(t.image.data));return imageHash.get(t.image);}
function sameMesh(a,b){
 assert.equal(a.name,b.name);assert.equal(a.parent.name,b.parent.name);
 assert.equal(geometryDigest(a.geometry),geometryDigest(b.geometry),a.name);
 assert.deepEqual(a.userData,b.userData);assert.deepEqual(a.geometry.userData,b.geometry.userData);
 assert.equal(a.castShadow,b.castShadow);assert.equal(a.receiveShadow,b.receiveShadow);
 for(const field of ['name','color','emissive','emissiveIntensity','roughness','metalness','side','userData'])assert.deepEqual(a.material[field],b.material[field]);
 assert.equal(a.material.customProgramCacheKey(),b.material.customProgramCacheKey());
}
test('near and far GLBs preserve all named geometry, UVs, indices, materials and map transforms',()=>{
 for(const k of keys){
  const a=meshes(model(old,k)),b=meshes(model(trial,k));assert.equal(a.length,b.length);
  for(const [i,x] of a.entries()){
   const y=b[i];sameMesh(x,y);assert.deepEqual(x.material.normalScale,y.material.normalScale);
   for(const slot of maps){const p=x.material[slot],q=y.material[slot];assert.equal(!!p,!!q);if(!p)continue;
    if(p.matrixAutoUpdate)p.updateMatrix();if(q.matrixAutoUpdate)q.updateMatrix();
    assert.equal(cacheKey(p),cacheKey(q));assert.deepEqual(p.matrix.elements,q.matrix.elements);assert.equal(pixels(p),pixels(q));
   }
  }
 }
});
// Test the UV actually read in image space, including seams, then the derivative tangent basis.
const uv=new T.Vector2();
const frac=x=>x-Math.floor(x);
function coords(t,u,v){t.transformUv(uv.set(u,v));return [frac(uv.x),frac(uv.y)];}
test('procedural boxes and pipes keep wrapped sample coordinates and normal handedness',()=>{
 const pairs=new Map();
 for(const f of fields){assert.equal(before[f].length,after[f].length);
  for(const [i,x] of before[f].entries()){
   const y=after[f][i];sameMesh(x,y);assert(!x.geometry.attributes.tangent);
   const a=x.material,b=y.material;
   for(const k of maps){const p=a[k],q=b[k];assert.equal(!!p,!!q);if(p)pairs.set(p,q);}
   for(const m of [a,b])if(m.normalMap.matrixAutoUpdate)m.normalMap.updateMatrix();
   // getTangentFrame computes T from dU and B from dV, before applying normalScale to mapN.xy.
   const frame=m=>[m.normalMap.matrix.elements[0]*m.normalScale.x,m.normalMap.matrix.elements[4]*m.normalScale.y];
   assert.deepEqual(frame(a),frame(b),'normal basis changed: '+f);
  }
 }
 for(const [p,q] of pairs){
  if(p.matrixAutoUpdate)p.updateMatrix();if(q.matrixAutoUpdate)q.updateMatrix();
  assert.equal(p.wrapT,T.RepeatWrapping);assert.equal(q.wrapT,T.RepeatWrapping);assert.equal(pixels(p),pixels(q));
  for(let i=-2048;i<=2048;i++)assert.deepEqual(coords(p,3*i/2048,i/2048),coords(q,3*i/2048,i/2048));
 }
});
