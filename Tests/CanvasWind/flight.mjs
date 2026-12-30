// Real Shipyard GLBs and the Flight Vessel's existing Damage. Browser QA covers the textures.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {Group,MeshStandardMaterial} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {CanvasWind} from '../../Playtest/src/canvas-wind.js';

const loader=new GLTFLoader().register(()=>({name:'GeometryOnly',loadMaterial:async()=>new MeshStandardMaterial()}));
const art=file=>readFileSync(new URL('../../Art/'+file,import.meta.url));
const fleet=JSON.parse(art('Anchors/fleet.json'));
const clone=a=>a.slice();
function border(g){
 const counts=new Map(),f=g.index.array;
 for(let i=0;i<f.length;i+=3)for(let j=0;j<3;j++){
  const a=f[i+j],b=f[i+(j+1)%3],key=Math.min(a,b)*65536+Math.max(a,b);
  counts.set(key,(counts.get(key)||0)+1);
 }
 const pins=new Set();
 for(const [key,n] of counts)if(n===1){pins.add(Math.floor(key/65536));pins.add(key%65536);}
 return pins;
}
function peak(a,b){
 let max=0;
 for(let i=0;i<a.length;i+=3)max=Math.max(max,Math.hypot(a[i]-b[i],a[i+1]-b[i+1],a[i+2]-b[i+2]));
 return max;
}
let count=0;
for(const [code,layout] of Object.entries(fleet)){
 const bytes=art(`Shipyard/Web/${code}.glb`);
 const {scene}=await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'');
 const yard={clone:()=>scene.clone(true)};
 const s={id:7,design:+code,mode:0,docked:false,throttle:1,pitch:0,yaw:0,p:{x:0,y:1250,z:0},v:{x:0,y:0,z:0},f:{x:0,y:0,z:1}};
 const world={frame:69,holes:[]};
 const boat=new Vessel(new Group(),yard,s),sister=new Vessel(new Group(),yard,{...s,id:8});
 const sheets=layout.sails.map(({mesh:name})=>{
  const object=boat.model.getObjectByName(name),base=object.geometry;
  return {name,object,base,material:object.material,pins:border(base),rest:clone(base.attributes.position.array)};
 });
 const wind=new CanvasWind(boat.model,boat.damage);
 wind.update(world,s,900);
 for(const {base,object} of sheets)assert.equal(object.geometry,base,'no distant clone');
 wind.update(world,s,0);
 for(const sheet of sheets){
  const {object,name,base,material,rest}=sheet,g=sheet.live=object.geometry;
  assert.notEqual(g,base,name+' private geometry');
  assert.equal(object.material,material);assert.deepEqual(g.index.array,base.index.array);
  assert.deepEqual(g.attributes.uv.array,base.attributes.uv.array);
  assert.equal(sister.model.getObjectByName(name).geometry,base);assert.deepEqual(base.attributes.position.array,rest);
  sheet.first=clone(g.attributes.position.array);
 }
 world.frame+=18;wind.update(world,s,0);
 for(const {name,live:g,first,rest,pins} of sheets){
  const p=g.attributes.position.array;
  assert.ok(peak(first,p)>.003,name+' moves');assert.ok(peak(rest,p)<=.18001,name+' displacement cap');
  for(const i of pins)for(let j=0;j<3;j++)assert.equal(p[3*i+j],rest[3*i+j],name+' locked cut edge');
  count++;
 }
 for(const {mesh,triangle} of [...layout.sails,...layout.sailHits]){
  const {live,rest}=sheets.find(q=>q.name===mesh);
  for(const vertex of live.index.array.slice(3*triangle,3*triangle+3))for(let j=3*vertex;j<3*vertex+3;j++){
   assert.equal(live.attributes.position.array[j],rest[j],mesh+' aim face must not move');
  }
 }
 for(const {live,base,name} of sheets){
  assert.ok(peak(live.attributes.normal.array,base.attributes.normal.array)>.003,name+' normals follow gusts');
  const check=live.clone();check.computeVertexNormals();
  assert.ok(peak(live.attributes.normal.array,check.attributes.normal.array)<.0001,name+' lighting agrees with geometry');
  check.dispose();
 }
 const fore=layout.sails.find(q=>q.group==='ForeSail'&&q.layer==='upper');
 const [x,y,z]=fore.center,hit={id:9,ship:s.id,zone:5,at:{x,y,z},loss:24};
 const healthy=sheets.map(({live})=>clone(live.attributes.position.array));
 const rev=sheets.map(({live})=>live.attributes.position.version);
 wind.update(world,s,0);
 assert.deepEqual(sheets.map(({live})=>live.attributes.position.version),rev,'no duplicate upload on held frame');
 // Damage arrives on the very same paused frame. Compare against unmodified Damage on a sister hull.
 world.holes=[hit];sister.damage.update(world,s.id);wind.update(world,s,0);
 const anchor=sister.damage.anchor.get(hit.id);
 assert.ok(boat.damage.anchor.get(hit.id).distanceTo(anchor)<1e-6,'clean-space hit selection');
 let affected=0,pinned=0;
 for(const [i,{object,rest,live}] of sheets.entries()){
  const p=live.attributes.position.array;
  if(object.parent.name==='AftSail')assert.deepEqual(p,healthy[i],'aft canvas reacted to fore hit');
  else{
   affected=Math.max(affected,peak(healthy[i],p));
   for(let j=0;j<rest.length;j+=3){
    if(Math.hypot(rest[j]-anchor.x,rest[j+1]-anchor.y,rest[j+2]-anchor.z)>1.28+.044*hit.loss)continue;
    for(let k=j;k<j+3;k++)assert.equal(p[k],rest[k],'puncture rim moved');
    pinned++;
   }
  }
 }
 assert.ok(pinned>0&&affected>.005,'hit slackens the damaged bank');
 world.holes=[];wind.update(world,s,0);
 for(const [i,{live}] of sheets.entries())assert.deepEqual(live.attributes.position.array,healthy[i],'repair restores tension at same phase');
 // A 10 Hz peer renders the same observation six times. Give it two bounded
 // intermediate ticks, not six uploads or a clock that runs on during a stall.
 const version=()=>sheets.map(({object})=>object.geometry.attributes.position.version);
 for(const {object} of sheets)assert.equal(object.geometry.attributes.position.version,object.geometry.attributes.normal.version);
 const before=version();world.frame+=3;
 for(let render=0;render<240;render++){
  wind.update(world,s,0,1/60);
  assert.deepEqual(version(),before.map(v=>v+1+Math.min(2,Math.floor(render/2))),'sparse tick budget, draw '+render);
 }
 const stalled=sheets.map(({object})=>clone(object.geometry.attributes.position.array));
 const sparseVersion=version();
 world.frame+=1;wind.update(world,s,0,1/60);
 assert.notDeepEqual(sheets.map(({object})=>object.geometry.attributes.position.array),stalled,'new authoritative sample overrides prediction');
 for(let i=0;i<12;i++)wind.update(world,s,0,1/60);
 assert.deepEqual(version(),sparseVersion.map(v=>v+1),'no speculative uploads on dense packets');
 for(const mode of [3,4]){
  s.mode=mode;wind.update(world,s,0);
  for(const {object,base} of sheets)assert.equal(object.geometry,base,'lost ship must use original geometry');
 }
 s.mode=0;wind.update(world,s,1000);
 for(const {object,base} of sheets)assert.equal(object.geometry,base,'far handoff');
 wind.update(world,s,0);
 let freed=0;for(const {object} of sheets)object.geometry.addEventListener('dispose',()=>freed++);
 wind.dispose();wind.dispose();assert.equal(freed,sheets.length,'exactly one dispose per private geometry');
 for(const {object,base} of sheets)assert.equal(object.geometry,base,'return borrowed mesh');
 boat.dispose();sister.dispose();
 console.log(code,sheets.length,'curtains: motion, pins, privacy and cleanup');
}
assert.equal(count,20);
