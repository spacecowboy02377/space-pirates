// Fast production seam: real Three cache keys, transforms and material refresh, no browser or GL.
import assert from 'node:assert/strict';
import test from 'node:test';
import {Shipyard} from '../../Playtest/src/assets.js';
import {WebGLMaterials} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLMaterials.js';
import {WebGLProperties} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLProperties.js';
import {T,load,meshes,allMaps,maps,cacheKey,allocation,geometryDigest,keys,model} from '../LodBudget/inputs.mjs';

const reference=await load('fleet');
const layers=['robot','cabin','deck'];
const hullMaps=keys.flatMap(id=>meshes(model(reference,id)).flatMap(o=>allMaps(o.material)));
const oldKeys=new Set(hullMaps.map(allocation));
const old=new Map(layers.map(k=>[k,meshes(reference.interior(k))]));

// Give the current loader the same decoded surfaces as the frozen loader, with independent Sources.
function setup(){
 const y=new Shipyard(null);
 for(const layer of layers)y[layer]=reference[layer];
 for(const [family,p] of Object.entries(reference.parts)){
  const parts=y.parts[family]={};
  for(const k of ['base','normal','orm']){
   const src=p[k],t=parts[k]=k==='orm'?new T.CanvasTexture(src.image):new T.Texture(src.image);
   t.colorSpace=src.colorSpace;t.wrapS=src.wrapS;t.wrapT=src.wrapT;t.anisotropy=src.anisotropy;t.needsUpdate=true;
  }
 }
 return y;
}
function fittings(y){return new Map(layers.map(k=>[k,meshes(y.interior(k))]));}
function finishes(y){
 return Object.keys(y.parts).map(k=>{
  const m=new T.MeshStandardMaterial({metalness:.8});y.finish(m,k,true);return m;
 });
}
const values=m=>[...m.values()].flat().map(o=>o.material);
const refresh=WebGLMaterials(null,WebGLProperties()).refreshMaterialUniforms;
function refreshes(materials){
 const uniforms=T.UniformsUtils.clone(T.ShaderLib.standard.uniforms);
 const textures=new Set(materials.flatMap(allMaps));let n=0;
 for(const t of textures)t.updateMatrix=function(){n++;T.Texture.prototype.updateMatrix.call(this);};
 try{for(const m of materials)refresh(uniforms,m,1,720,null);}finally{for(const t of textures)delete t.updateMatrix;}
 return n;
}
const unshared=(list,keys)=>new Set(list.flatMap(allMaps).map(allocation).filter(k=>!keys.has(k))).size;

test('first repair, lower and upper deck use one upload key per finish source in either order',()=>{
 assert.equal(unshared(old.get('robot').map(o=>o.material),oldKeys),9);
 for(const glbFirst of [true,false]){
  const y=setup();const first=glbFirst?finishes(y):fittings(y);
  const bank=glbFirst?fittings(y):first,glb=glbFirst?first:finishes(y);
  const uploaded=new Set(glb.flatMap(allMaps).map(allocation));
  for(const [layer,list] of bank)assert.equal(unshared(list.map(o=>o.material),uploaded),0,layer+' re-uploads finishes');
  assert.equal(refreshes([...glb,...values(bank)]),0,'repeated static finish matrix work');
  for(const m of values(bank))assert.equal(m.aoMap,m.roughnessMap);
 }
});

test('unchanged fittings sample the same repeat-wrapped texels and tangent-space normals',()=>{
 const y=setup(),glb=finishes(y),bank=fittings(y),pairs=new Map();
 assert(refreshes(values(old))>0);
 for(const [layer,list] of bank){
  assert.equal(list.length,old.get(layer).length);
  for(const [i,o] of list.entries()){
   const before=old.get(layer)[i],a=before.material,b=o.material;
   assert.equal(geometryDigest(o.geometry),geometryDigest(before.geometry));assert(!o.geometry.attributes.tangent);
   for(const k of ['color','emissive','emissiveIntensity','side','metalness','roughness','aoMapIntensity','envMapIntensity'])assert.deepEqual(a[k],b[k]);
   assert.equal(a.customProgramCacheKey(),b.customProgramCacheKey());
   for(const k of maps){assert.equal(!!a[k],!!b[k]);if(a[k])pairs.set(a[k],b[k]);}
   const basis=m=>[m.normalScale.x*m.normalMap.matrix.elements[0],m.normalScale.y*m.normalMap.matrix.elements[4]];
   assert.deepEqual(basis(a),basis(b),layer+' derivative normal basis');
  }
 }
 const uv=new T.Vector2(),fract=x=>x-Math.floor(x);
 const sample=(t,i)=>{t.transformUv(uv.set(i*3/1024,i/1024));return [fract(uv.x),fract(uv.y)];};
 assert.equal(pairs.size,15);
 for(const [a,b] of pairs){
  assert.equal(a.image,b.image);assert.equal(b.wrapT,T.RepeatWrapping);
  assert.equal(cacheKey(a),cacheKey({...b,flipY:a.flipY}));
  for(let i=-2048;i<=2048;i++)assert.deepEqual(sample(a,i),sample(b,i));
 }
 for(const [i,m] of glb.entries()){
  const family=Object.keys(y.parts)[i];
  assert.deepEqual(m.normalScale.toArray(),Array(2).fill(family==='cloth'?.35:.62));
  for(const t of allMaps(m)){
   assert.equal(t.flipY,false);assert(t.matrix.equals(new T.Matrix3()));
   const matched=hullMaps.find(old=>old.image===t.image);
   if(matched)assert.equal(cacheKey(matched),cacheKey(t));
  }
 }
});

test('authored maps and animated transforms remain owned by the material',()=>{
 const y=setup(),map=new T.Texture(),normalMap=new T.Texture();
 map.repeat.set(3,2);map.offset.set(.15,.31);map.updateMatrix();const matrix=map.matrix.clone();
 const m=new T.MeshStandardMaterial({map,normalMap,normalScale:new T.Vector2(.2,-.7)});
 y.finish(m,'metal',true);y.finish(m,'metal',true);
 assert.equal(m.map,map);assert.equal(m.normalMap,normalMap);assert(m.map.matrix.equals(matrix));
 assert.deepEqual(m.normalScale.toArray(),[.2,-.7]);assert(map.matrixAutoUpdate&&normalMap.matrixAutoUpdate);
});
