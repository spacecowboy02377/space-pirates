// CPU-only, one process per variant. The renderer boundary is Three's normal scene walk.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync} from 'node:fs';
import {gunzipSync} from 'node:zlib';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Shipyard,point} from '../../Playtest/src/assets.js';
import {Fencing} from '../../Playtest/src/fencing.js';
import {Wreckage} from '../../Playtest/src/wreckage.js';

const hash=()=>createHash('sha256'),inputs={};
function read(file){
 const data=readFileSync(new URL('../../'+file,import.meta.url));
 inputs[file]=hash().update(data).digest('hex');return data;
}
let clock=0,seed=126;
Object.defineProperty(performance,'now',{value:()=>clock});
Math.random=()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296);
const yard=new Shipyard();
yard.robot=JSON.parse(read('Art/Fitout/robot.json'));
const loader=new GLTFLoader().register(()=>({name:'cpu',loadTexture:async()=>new T.Texture()}));
for(const [folder,ids] of [['Shipyard',['02','05','10','24']],['ShipLOD',['02','05','10','24']],['Harbor',['Crew','Officer','Captain']]]){
 for(const id of ids){
  const raw=read(`Art/${folder}/Web/${id}.glb`);
  const {scene}=await loader.parseAsync(raw.buffer.slice(raw.byteOffset,raw.byteOffset+raw.length),'');
  if(folder==='ShipLOD')yard.lods.set('lod/'+id,scene);else yard.models[id]=scene;
 }
}
const fleet=gunzipSync(read('Evidence/FleetPerf/I-match-fleet/replay.tsv.gz')).toString().trim().split('\n');
const moving=read('Evidence/Wreckage/trace.jsonl').toString().trim().split('\n').map(JSON.parse);
const torn=gunzipSync(read('Evidence/Breakup/tape.jsonl.gz')).toString().trim().split('\n').map(JSON.parse);

// Count Object3D local compositions including hidden children, not clock noise or FPS.
let counter;
const update=T.Object3D.prototype.updateMatrix;
T.Object3D.prototype.updateMatrix=function(){
 if(counter){counter.all++;if(this.isMesh)counter.mesh++;}
 return update.call(this);
};
const stats=()=>({before:0,extraMeshes:0,render:0,total:0});
function capture(){
 const pre=hash(),draw=hash(),work=stats(),counts={frames:0,hulls:0,tools:0,jets:0,panels:0,split:0,retained:0,vertices:0,swaps:0};
 let worstM=0,tick77;
 function record(scene,boats,fx,wr,camera){
  const first=counter;counter=null;
  const snaps=[];
  for(const b of boats){
   assert.equal(b.sections.length,7);assert(b.root.visible);
   // Read the raw matrices before Three, with no helper that can heal a stale pose.
   const banks=b.sections.slice(5).map(p=>p.matrixWorld.clone());
   snaps.push([b,banks]);counts.hulls++;counts.panels+=b.canvasWind?.panels.length??0;
   pre.update(JSON.stringify([b.id,b.distant,banks,b.damage.inverse,[...b.damage.anchor],b.damage.holes]));
   for(const {a,mesh} of b.wake.jets){
    assert.equal(mesh.parent,b.model.getObjectByName(a.group));counts.jets++;
    if(b.s.mode===3||b.s.mode===4)assert(!mesh.visible);
   }
  }
  for(const {item,boat,id,zone} of fx.tools){
   const at=boat.damage.anchor.get(id).clone().applyMatrix4(boat.sections[zone].matrixWorld);
   const err=item.position.clone().applyMatrix4(boat.root.matrixWorld).distanceTo(at);
   assert(err<1e-7,`tool off ${err}`);worstM=Math.max(worstM,err);counts.tools++;
  }
  counter={all:0,mesh:0};scene.updateMatrixWorld();const second=counter;counter=null;
  const cost={before:first.all,extraMeshes:first.mesh,render:second.all,total:first.all+second.all};
  for(const k in work)work[k]+=cost[k];counts.frames++;
  for(const [b,banks] of snaps){
   assert(b.damage.inverse.equals(b.root.matrixWorld.clone().invert()),'stale root inverse');
   banks.forEach((p,j)=>assert(p.equals(b.sections[5+j].matrixWorld),'stale sail before render'));
   if(b.s.mode===3){counts.split++;if(b.damage.anchor.size)counts.retained++;}
  }
  // Node order, local visibility, transforms, draw ranges, material modulation,
  // all moving cloth data, particle instances and active plate vertices.
  const rows=[];
  scene.traverse(n=>{
   const g=n.geometry;
   rows.push([n.name,n.visible,n.children.length,n.matrixWorld.elements,g?.index?.count,g?.drawRange,
    n.isMesh?[n.material].flat().map(m=>[m.name,m.side,m.visible,m.opacity,m.color?.getHex()]):null]);
   if(n.name.startsWith('Curtain_'))for(const key of ['position','normal']){
    const a=g.attributes[key];draw.update(a.array);rows.push(a.version);
   }
  });
  const sparks=fx.sparks;
  draw.update(JSON.stringify([rows,camera?.matrixWorld,camera?.projectionMatrix,sparks.count,wr.count]));
  draw.update(sparks.instanceMatrix.array.subarray(0,16*sparks.count));
  draw.update(sparks.instanceColor.array.subarray(0,3*sparks.count));
  draw.update(wr.pos.array.subarray(0,3*wr.count));draw.update(wr.uv.array.subarray(0,2*wr.count));
  return cost;
 }
 function checkMotion(b,origin){
  // Each section and one actual GLB vertex: independent release trajectory plus
  // local section pose, not the model offset or a self-refreshing Three getter.
  const basis=new T.Matrix4().makeRotationFromQuaternion(b.root.quaternion).setPosition(origin);
  for(const section of b.sections){
   const expected=basis.clone().multiply(section.matrix);
   const error=new T.Vector3().setFromMatrixPosition(section.matrixWorld).distanceTo(new T.Vector3().setFromMatrixPosition(expected));
   const mesh=section.children.find(m=>m.isMesh&&m.name!=='Heraldry');assert(mesh);
   const v=new T.Vector3().fromBufferAttribute(mesh.geometry.attributes.position,0);
   const vertexError=v.clone().applyMatrix4(mesh.matrixWorld).distanceTo(v.applyMatrix4(mesh.matrix).applyMatrix4(expected));
   assert(Math.max(error,vertexError)<1e-7,`drift ${error} / ${vertexError}`);
   worstM=Math.max(worstM,error,vertexError);counts.vertices++;
  }
 }
 return {record,counts,checkMotion,held(cost){tick77=cost;},finish(){return {work,tick77,counts,worstM,pre:pre.digest('hex'),draw:draw.digest('hex')};}};
}

function combat(name){
 const out=capture(),scene=new T.Scene(),camera=new T.PerspectiveCamera(51,16/9,.14,12000);
 const fx=new Debris(scene,yard.interior('robot')),wr=new Wreckage(scene);
 // Run real Ocean.snapshot/draw and its camera, crew, repair, and hull logic.
 // No GPU, HUD, celestial, or unrelated combat layers in this work count.
 const omit={draw(){},frame(){}};
 const o=Object.assign(Object.create(Ocean.prototype),{scene,camera,yard,level:0,fx,wreckage:wr,
  cabin:new T.Group(),weather:new T.Group(),market:new T.Group(),people:new Map(),fleet:new Map(),
  look:new T.Matrix4(),pose:new T.Quaternion(),az:90,el:10,zoom:102,fencing:new Fencing(),
  system:omit,slipstream:omit,grapnels:omit,berth:omit,cutter:omit,breach:omit,field:omit,salvos:omit,
  r:{info:{reset(){},render:{}}},canvas:{dataset:{}},scopePaint(){},post:{draw(){
   const cost=out.record(scene,o.fleet.values(),fx,wr,camera);
   if(o.packet.world.frame===77)out.held(cost);
  }}});
 scene.add(o.cabin,o.weather,o.market);
 const packets=fleet.filter(line=>line.startsWith(name+'\t')).map(line=>JSON.parse(line.split('\t')[1]));
 for(const pkt of packets){
  const before=JSON.stringify(pkt),w=pkt.world,h=w.people.find(p=>p.id===pkt.id);
  o.snapshot(pkt,w.ships.find(s=>s.id===h.ship),h);
  for(let held=0;held<2;held++){
   counter={all:0,mesh:0};o.draw(1/60,false,false);clock+=1000/60;
   assert.equal(o.fleet.size,name==='range'?8:12);assert.equal([...o.fleet.values()].filter(b=>!b.distant).length,4);
  }
  assert.equal(JSON.stringify(pkt),before,'mutated combat packet');
 }
 assert(out.counts.tools>0&&out.counts.panels===20*160);assert.equal(out.counts.frames,160);
 o.fencing.reset();for(const b of o.fleet.values())b.dispose();fx.reset();wr.dispose();return out.finish();
}

function casualty(rows){
 const out=capture(),scene=new T.Scene(),wr=new Wreckage(scene),fx=new Debris(scene,yard.interior('robot'));
 let b,launch,v,previous;
 for(const [i,w] of rows.entries()){
  const before=JSON.stringify(w),s=w.ships[0],h={room:1};
  if(s.mode===4)wr.reset();
  if(b?.id!==s.id){b?.dispose();b=new Vessel(scene,yard,s,false,wr.witness(s));}else b.snap(s);
  fx.sync(w,s,h,new Map([[b.id,b]]),null);
  if(s.mode===3&&previous!==3){launch=w.frame;v=point(s.v);assert(v.length()>2);}
  previous=s.mode;
  const old=b.model,dt=1/30;counter={all:0,mesh:0};
  b.frame(w,dt,false,false,false,[60,291,226,225,110,340,80][i%7]);
  fx.draw(dt);wr.draw(w,s,h,dt);out.record(scene,[b],fx,wr);clock+=1000*dt;
  if(b.model!==old){assert.equal(old.parent,null);out.counts.swaps++;}
  if(w.count!==undefined)assert.equal(wr.count,w.count,'plate stream');
  if(s.mode===3)out.checkMotion(b,point(s.p).addScaledVector(v,(w.frame-launch)/30));
  assert.equal(JSON.stringify(w),before,'mutated casualty packet');
 }
 assert(out.counts.swaps>0&&out.counts.split>0);assert.equal(out.counts.vertices,out.counts.split*7);
 b.dispose();fx.reset();wr.dispose();return out.finish();
}
const runs={range:combat('range'),packed:combat('packed')};
for(const design of [2,5,10,24])runs['split'+design]=casualty(moving.filter(w=>w.ships[0].design===design));
runs.coast=casualty(torn.filter(r=>r.name==='coast').map(r=>r.home.world));
assert.equal(runs.coast.counts.retained,runs.coast.counts.split);
console.log(JSON.stringify({node:process.version,three:T.REVISION,inputs,runs}));
