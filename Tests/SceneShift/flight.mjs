// Exercise the real near/far hierarchy without a canvas or a simulated WebGL driver.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {Group,MeshStandardMaterial,Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';

const loader=new GLTFLoader().register(()=>({name:'GeometryOnly',loadMaterial:async()=>new MeshStandardMaterial()}));
const art=file=>readFileSync(new URL('../../Art/'+file,import.meta.url));
const layouts=JSON.parse(art('Anchors/fleet.json'));
const root=new Group();
const vec=(x=0,y=0,z=0)=>({x,y,z});
async function load(file){
 const bytes=art(file);
 return (await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'')).scene;
}
const isBelow=(branch,node)=>{for(let p=node;p;p=p.parent)if(p===branch)return true;return false;};
let attachments=0,changes=0,probes=0;
for(const [code,layout] of Object.entries(layouts)){
 const [near,far]=await Promise.all([load(`Shipyard/Web/${code}.glb`),load(`ShipLOD/Web/${code}.glb`)]);
 const originals=new Map();
 for(const source of [near,far])source.traverse(o=>{
  if(!o.isMesh)return;
  for(const asset of [o.geometry,...[o.material].flat()]){
   if(originals.has(asset))continue;
   originals.set(asset,asset.version);asset.addEventListener('dispose',()=>assert.fail(code+' disposed shared source data'));
  }
 });
 let clones=0;
 const yard={hasLOD:d=>d===+code,clone:key=>{
  assert.ok(key===code||key==='lod/'+code);clones++;return (key===code?near:far).clone(true);
 }};
 const s={id:41,design:+code,mode:0,docked:false,throttle:1,pitch:0,yaw:0,p:vec(0,1250,0),v:vec(),f:vec(0,0,1)};
 const [x,y,z]=layout.sails.find(q=>q.group==='ForeSail'&&q.layer==='upper').center;
 const hit={id:511,ship:s.id,zone:5,at:vec(x,y,z),loss:24};
 const w={frame:10,holes:[hit]};const ship=new Vessel(root,yard,s),parent=ship.root,crew=new Group();parent.add(crew);
 const jets=ship.wake.jets.map(j=>j.mesh),before=parent.position.clone();
 let releases=0,owned=0;const watched=new WeakSet();
 function watch(asset){if(watched.has(asset))return;watched.add(asset);owned++;let dead=false;
  asset.addEventListener('dispose',()=>{assert(!dead,'duplicate release');dead=true;releases++;});}
 for(const jet of jets){watch(jet.geometry);watch(jet.material);}
 function frame(distance,distant,local=false,eye=null,hidden=false){
  const old=ship.model;w.frame++;ship.snap(s);ship.frame(w,1/60,hidden,false,local,local?0:distance,eye);probes++;
  assert.equal(ship.distant,distant,`${code} range ${distance}, local ${local}`);
  assert.equal(ship.root,parent);assert.equal(parent.parent,root);assert.ok(parent.position.distanceTo(before)<1e-5);
  assert.equal(crew.parent,parent);assert.equal(parent.children.length,2);assert.equal(ship.model.parent,parent);
  if(old!==ship.model){assert.equal(old.parent,null);changes++;}
  if(hidden){assert(!parent.visible);return;}
  for(const jet of jets){assert(isBelow(ship.model,jet));attachments++;}
  assert.equal(ship.sections.filter(Boolean).length,7);
  assert.equal(!!ship.model.getObjectByName('Heraldry'),!distant);
  assert.equal(!!ship.canvasWind,!distant);for(const m of ship.damage.clones)watch(m);
  for(const p of ship.canvasWind?.panels??[])watch(p.live);
  assert.equal(ship.damage.anchor.has(hit.id),w.holes.length===1);
  const at=ship.damage.anchor.get(hit.id);if(at)assert.ok(Number.isFinite(at.length()));
  assert.equal(ship.damage.holes[0][0].w>0,w.holes.length===1);
 }
 frame(50,false);assert.equal(ship.canvasWind.panels.length,layout.sails.length);
 for(let n=0;n<7;n++){
  const base=clones;
  frame(289,false);frame(290,false);frame(291,true);frame(239,true);frame(226,true);
  frame(224,false);assert.equal(clones,base+2,'hysteresis must not flap');
  frame(75,false);assert.equal(ship.canvasWind.panels.length,layout.sails.length);
  w.holes=w.holes.length?[]:[hit];
 }
 frame(520,true);frame(20,true,false,null,true);frame(1100,false,true);
 // The eye takes priority over ship-to-ship range on a close tracking view.
 frame(90,true,false,new Vector3(0,1250,400));frame(450,false,false,new Vector3(0,1250,6));
 s.mode=3;s.wreck=27;w.holes=[];frame(100,false);
 const offsets=()=>ship.sections.map((part,i)=>part.position.clone().sub(ship.start[i][0]));
 const nearOffsets=offsets();assert(nearOffsets.every(o=>o.length()>1));frame(500,true);
 offsets().forEach((v,i)=>assert(v.distanceTo(nearOffsets[i])<1e-5,'split reverses on rig swap'));
 assert(jets.every(o=>!o.visible));s.mode=0;frame(85,false);assert(offsets().every(v=>v.length()<1e-6));
 ship.dispose();assert.equal(parent.parent,null);assert.equal(owned,releases,'all private materials, jets and cloth must be released');
 for(const [asset,version] of originals)assert.equal(asset.version,version,'shared model modified');
 const without=new Vessel(root,{clone:yard.clone},s,true);without.frame(w,.016,false,false,false,1000);
 assert(!without.distant&&without.model.getObjectByName('Heraldry'));without.dispose();assert.equal(root.children.length,0);
 console.log(`${code}: ${layout.sails.length} curtains, ${releases} private releases; splits, wake rebind, crew and fallback pass`);
}
console.log(`PASS ${probes} framed poses, ${changes} actual swaps, ${attachments} wake attachment checks`);
