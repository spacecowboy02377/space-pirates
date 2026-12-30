// Compare complete deformed surfaces in the two native coordinate systems.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Group,MeshStandardMaterial} from '../../Playtest/node_modules/three/build/three.module.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {CanvasWind} from '../../Playtest/src/canvas-wind.js';
const read=path=>readFileSync(new URL('../../'+path,import.meta.url));
const stats=JSON.parse(read('Evidence/CanvasWind/managed.json'));
const frames=read('Tests/CanvasWind/obj/frames.jsonl').toString('utf8').trim().split(/\r?\n/).map(JSON.parse);
const file=read('Tests/CanvasWind/obj/frames.bin'),answers=[];
const loader=new GLTFLoader().register(()=>({name:'GeometryOnly',loadMaterial:async()=>new MeshStandardMaterial()}));
let consumed=0;
for(const {design,panels,actual} of stats){
 const code=String(design).padStart(2,'0'),bytes=read('Art/Shipyard/Web/'+code+'.glb');
 const {scene}=await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length),'');
 const boat=new Vessel(new Group(),{clone:()=>scene.clone(true)},actual.ship);
 const wind=new CanvasWind(boat.model,boat.damage),marks=panels.map(({name})=>boat.model.getObjectByName(name));
 const world={frame:0,holes:[]};let maxM=0,maxNormal=0,paired=0;
 for(const {ship,frame,offset} of frames.filter(q=>q.ship.design===design)){
  world.frame=frame;wind.update(world,ship,0);assert.equal(offset,consumed);
  for(const mesh of marks){
   for(const attr of ['position','normal']){
    const a=mesh.geometry.attributes[attr].array;
    const b=new Float32Array(file.buffer,file.byteOffset+consumed,a.length);consumed+=a.byteLength;
    let error=0;
    for(let i=0;i<a.length;i+=3)error=Math.max(error,(a[i]+b[i])**2+(a[i+1]-b[i+1])**2+(a[i+2]-b[i+2])**2);
    if(attr==='position'){maxM=Math.max(maxM,Math.sqrt(error));paired+=a.length/3;}
    else maxNormal=Math.max(maxNormal,Math.sqrt(error));
   }
  }
 }
 assert.ok(maxM<.0001&&maxNormal<.0002,`${code} parity: ${maxM} m / ${maxNormal} normal`);
 const dynamicBytes=marks.reduce((x,m)=>x+24*m.geometry.attributes.position.count,0);
 const geometryBytes=marks.reduce((x,m)=>x+m.geometry.index.array.byteLength+Object.values(m.geometry.attributes).reduce((a,b)=>a+b.array.byteLength,0),0);
 function cost(metres,torn){
  world.holes=torn?[actual.hit]:[];
  const batch=20,runs=100,samples=[];
  for(let i=-10;i<runs;i++){
   const start=performance.now();
   for(let j=0;j<batch;j++){world.frame++;wind.update(world,actual.ship,metres);}
   if(i>=0)samples.push((performance.now()-start)*1000/batch);
  }
  samples.sort((a,b)=>a-b);return {runs,batch,medianUs:samples[50],p95Us:samples[95]};
 }
 const clean=cost(0,false),torn=cost(0,true),far=cost(500,true);
 const report={design,paired,maxM,maxNormal,dynamicBytes,geometryBytes,clean,torn,far};
 answers.push(report);console.log(JSON.stringify(report));wind.dispose();boat.dispose();
}
assert.equal(file.byteLength,consumed);
writeFileSync(new URL('../../Evidence/CanvasWind/parity.json',import.meta.url),JSON.stringify(answers,null,2));
