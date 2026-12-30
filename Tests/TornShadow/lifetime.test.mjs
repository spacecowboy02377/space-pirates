// CPU ownership tests. Only image decoding is skipped; the browser probe uses full Shipyard.load.
import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Shipyard} from '../../Playtest/src/assets.js';

const read=f=>readFileSync(new URL('../../'+f,import.meta.url));
const fleet=JSON.parse(read('Art/Anchors/fleet.json'));
const yard=new Shipyard(),loader=new GLTFLoader().register(()=>({name:'skipImage',loadTexture:async()=>new T.Texture()}));
const templates=new Set(),day=new T.Texture();
yard.tex={Earth:day,Clouds:new T.Texture()};
yard.parts.cloth={base:new T.Texture(),normal:new T.Texture(),orm:new T.Texture()};
for(const code of Object.keys(fleet))for(const prefix of ['','lod/']){
 const key=prefix+code,data=read('Evidence/Release044/Staging/Flight/Builds/Playtest/Flight/hull/'+key+'.glb');
 const {scene}=await loader.parseAsync(data.buffer.slice(data.byteOffset,data.byteOffset+data.byteLength),'');
 if(prefix)yard.lods.set(key,scene);else yard.models[key]=scene;
 scene.traverse(m=>{
  if(!m.isMesh)return;
  for(const asset of [m.geometry,...[m.material].flat()])if(!templates.has(asset)){
   templates.add(asset);asset.addEventListener('dispose',()=>assert.fail('disposed shared template'));
   if(asset.isMeshStandardMaterial){
    asset.onBeforeCompile=function(s,renderer){s.uniforms.previous={value:[this,renderer]};};
    yard.finish(asset,'cloth',true);
   }
  }
 });
}
const ship=(design,id=5)=>({design,id,p:{x:0,y:1250,z:0},v:{x:0,y:0,z:0},f:{x:0,y:0,z:1},mode:0,throttle:1});
function hit(s,i,id){
 const [x,y,z]=fleet[String(s.design).padStart(2,'0')].sailHits[i].center;
 return {ship:s.id,id,at:{x,y,z},zone:5+i,loss:9};
}
const draw=(boat,holes,metres=40,frame=100)=>boat.frame({frame,holes,events:[]},0,false,false,false,metres);
function compile(mat,lib){
 const {vertexShader,fragmentShader}=T.ShaderLib[lib],shader={vertexShader,fragmentShader,uniforms:{}};
 mat.onBeforeCompile(shader,yard);return shader.uniforms;
}
function bank(boat,i,active){
 const meshes=boat.damage.mesh[i],materials=new Set(meshes.map(m=>m.customDepthMaterial));
 assert.equal(materials.size,1,'per-sheet depth material or partial binding');
 const [depth]=materials;
 if(!active){assert.equal(depth,undefined);return;}
 assert(depth?.isMeshDepthMaterial);assert.equal(depth.depthPacking,T.RGBADepthPacking);
 const uniform=compile(depth,'depth').puncture.value;
 assert.equal(uniform,boat.damage.holes[i]);
 for(const mesh of meshes)for(const mat of [mesh.material].flat()){
  const visible=compile(mat,'standard');
  assert(visible.previous.value[0]===mat&&visible.previous.value[1]===yard,'lost this/renderer');
  assert(visible.orbitSun?.value.isVector3,'lost eclipse');assert.equal(visible.terraDay.value,day,'lost earthshine');
  assert.equal(visible.puncture.value,uniform);
  assert.equal(mat.customProgramCacheKey(),'perforated-cloth-v3');assert.notEqual(depth.customProgramCacheKey(),mat.customProgramCacheKey());
 }
 return depth;
}

test('a failed warm-up cannot leave an orphaned scene root',()=>{
 const scene=new T.Scene();const {id,design,p,f}=ship(2);
 assert.throws(()=>new Vessel(scene,new Shipyard(),{id,design,p,f}),/Missing 02/);
 assert.equal(scene.children.length,0);
 const invalid={clone(){const m=yard.clone('02');m.getObjectByName('Curtain_Moonwake').material=null;return m;}};
 assert.throws(()=>new Vessel(scene,invalid,{id,design,p,f}),TypeError,'a missing paint is not a depth pass');
 assert.equal(scene.children.length,0);
 const ready=new Vessel(scene,yard,{id,design,p,f});bank(ready,0,false);bank(ready,1,false);
 ready.dispose();assert.equal(scene.children.length,0);
});

test('failed replacement paint cannot release the active shadow or publish a partial tier',()=>{
 const scene=new T.Scene(),s=ship(2),holes=[hit(s,0,7)],fixture=Object.create(yard);
 let aborted=0;
 fixture.clone=k=>{
  const model=yard.clone(k);
  if(k==='lod/02'){
   const sheet=model.getObjectByName('Curtain_Forescythe'),mat=sheet.material;
   sheet.material={clone(){const m=mat.clone();m.addEventListener('dispose',()=>aborted++);return m;}};
   model.getObjectByName('Curtain_Moonwake').material={clone(){throw Error('bad paint');}};
  }
  return model;
 };
 const b=new Vessel(scene,fixture,s);draw(b,holes);const previous=b.model,depth=bank(b,0,true);
 let released=0;depth.addEventListener('dispose',()=>released++);
 assert.throws(()=>draw(b,holes,300),/bad paint/);
 assert.equal(aborted,1);assert.equal(released,0);assert.equal(b.model,previous);assert.equal(b.distant,false);assert.equal(bank(b,0,true),depth);
 const mounts=b.wake.jets.map(j=>j.mesh.parent);
 fixture.clone=k=>{const m=yard.clone(k);m.getObjectByName(b.wake.jets.at(-1).a.group).removeFromParent();return m;};
 assert.throws(()=>draw(b,holes,300));assert.equal(released,0);assert.equal(b.model,previous);
 b.wake.jets.forEach((j,i)=>assert.equal(j.mesh.parent,mounts[i]));
 fixture.clone=k=>yard.clone(k);draw(b,holes,300);assert.equal(released,1);assert(b.distant);bank(b,0,true);
 b.dispose();assert.equal(scene.children.length,0);
});

for(const code of Object.keys(fleet))test(`${code}: isolate banks and ships, reuse cuts, hand off witnessed wrecks, free private materials`,()=>{
 const scene=new T.Scene(),s=ship(+code),second=ship(+code,6),a=new Vessel(scene,yard,s),b=new Vessel(scene,yard,second);
 const fore=hit(s,0,1),aft=hit(s,1,2),foreign=hit(second,0,3),packet=[fore,aft,foreign];
 const watched=new Set(),disposed=new Set(),keys=new Set();
 function watch(m){
  if(watched.has(m))return;watched.add(m);
  m.addEventListener('dispose',()=>{assert(!disposed.has(m),'double disposal');disposed.add(m);});
 }
 function inspect(boat){
  const depths=[0,1].map(i=>bank(boat,i,true));assert.notEqual(...depths);
  for(const m of depths){watch(m);keys.add(m.customProgramCacheKey());}
  for(const m of boat.damage.clones)watch(m);
  for(const p of boat.canvasWind?.panels??[])watch(p.live);
  return depths;
 }
 draw(a,[]);bank(a,0,false);bank(a,1,false);
 const geo=a.damage.mesh.flat().map(m=>m.geometry);
 assert.equal(a.canvasWind.panels.length,fleet[code].sails.length);
 const prior=geo.map(g=>g.attributes.position.array.slice());
 draw(a,packet);draw(b,packet);const depths=inspect(a),other=bank(b,0,true);watch(other);bank(b,1,false);
 assert.notEqual(other,depths[0]);assert.deepEqual([...a.damage.anchor.keys()],[1,2]);
 assert.equal(new Set(a.damage.mesh.flat().map(m=>m.material)).size,a.damage.clones.length);
 draw(a,packet,40,125);assert(geo.some((g,i)=>g.attributes.position.array.some((n,j)=>n!==prior[i][j])),'no physical wind');
 for(const [i,m] of a.damage.mesh.flat().entries()){
  assert.equal(m.geometry,geo[i]);assert.equal(m.geometry.index.version,0);assert.equal(m.geometry.attributes.uv.version,0);
 }
 draw(a,[aft,foreign]);bank(a,0,false);assert.equal(bank(a,1,true),depths[1]);assert.equal(bank(b,0,true),other);
 draw(a,Array.from({length:9},(_,i)=>hit(s,0,10+i)));assert.equal(a.damage.anchor.size,8);
 assert.equal(bank(a,0,true),depths[0]);bank(a,1,false);
 draw(a,packet);assert.equal(bank(a,0,true),depths[0]);assert.equal(bank(a,1,true),depths[1]);
 s.mode=3;s.wreck=26;
 let old=depths;
 for(const range of [40,291,226,225,350,50]){
  const before=a.model;draw(a,[],range,101);assert.equal(a.distant,range>=226);
  assert.deepEqual([...a.damage.anchor.keys()],[1,2]);assert(a.sections[5].position.length()>1);
  const active=inspect(a);
  if(before!==a.model){assert.equal(before.parent,null);assert(old.every(m=>disposed.has(m)));}
  else assert.deepEqual(active.map(m=>m.id),old.map(m=>m.id));
  old=active;
 }
 s.wreck=0;draw(a,[],40,102);assert(!a.root.visible);bank(a,0,false);bank(a,1,false);
 a.dispose();assert(!disposed.has(other));b.dispose();assert.equal(scene.children.length,0);
 assert.equal(keys.size,1);assert.equal(disposed.size,watched.size);
 console.log(`${code}: ${[...watched].filter(m=>m.isMeshDepthMaterial).length} distinct depth materials released; ${watched.size} resources watched`);
});
