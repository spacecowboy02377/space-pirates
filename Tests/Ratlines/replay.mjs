// Node-only: GLTFLoader skips PNG decoding. No renderer, game host, sockets, storage or browser.
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Shipyard} from '../../Playtest/src/assets.js';
import {readFileSync,writeFileSync,copyFileSync,mkdirSync} from 'node:fs';
import {join,dirname} from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
const root=fileURLToPath(new URL('../../',import.meta.url));
const out=join(root,'Evidence/Ratlines'), work=join(out,'handoff');
const near=join(out,'bench/Art/Shipyard/Web'), far=join(out,'bench/Art/ShipLOD/Web');
const archive=join(root,'Evidence/FarTearsFinal/final');
const layouts=JSON.parse(readFileSync(join(root,'Art/Anchors/fleet.json')));
const sha=path=>createHash('sha256').update(readFileSync(path)).digest('hex');
async function read(dir,id){
 const bytes=readFileSync(join(dir,id+'.glb'));
 const loader=new GLTFLoader();
 loader.register(()=>({name:'offlineTexture',loadTexture:async()=>new T.Texture()}));
 return (await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length),'')).scene;
}
async function run(id){
 const yard=new Shipyard(); yard.models[id]=await read(near,id); yard.lods.set('lod/'+id,await read(far,id));
 const state={id:13,design:+id,mode:0,p:{x:0,y:1250,z:0},v:{x:0,y:0,z:0},f:{x:0,y:0,z:1},pitch:0,throttle:1};
 const world={frame:400,holes:[],events:[]}; const scene=new T.Group(),boat=new Vessel(scene,yard,state);
 const staticRoots=['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail'];
 const report={moved:{},frames:0,splits:0,checks:0};
 function frame(range,overhead=false){
  world.frame++;boat.frame(world,1/30,false,overhead,false,range);scene.updateMatrixWorld(true);report.frames++;
  assert(boat.root.visible);assert.deepEqual(boat.sections.map(x=>x.name),staticRoots);
  const ref=boat.distant?yard.lods.get('lod/'+id):yard.models[id];
  for(const node of ref.children){
   const bank=boat.model.getObjectByName(node.name);
   assert.equal(bank.visible,!overhead||!node.name.endsWith('Sail'));
   for(const mesh of node.children){
    if(!mesh.isMesh||mesh.name.startsWith('Curtain_'))continue;
    const live=boat.model.getObjectByName(mesh.name);assert.equal(live.parent,bank);
    assert.equal(live.geometry,mesh.geometry);assert(live.matrixWorld.equals(bank.matrixWorld));report.checks++;
   }
  }
  if(state.mode===3){
   assert.equal(boat.canvasWind?.panels.length??0,0);
   assert.equal(boat.damage.anchor.size,2);report.splits++;
   for(const root of boat.sections.slice(5))for(const body of boat.sections.slice(0,3))assert(root.position.distanceTo(body.position)>0);
  }
 }
 const hits=layouts[id].sailHits.map(({center:[x,y,z],group},i)=>({id:220+i,zone:group==='ForeSail'?5:6,ship:state.id,at:{x,y,z},loss:19}));
 assert.equal(hits.length,2);
 for(let i=0;i<60;i++){
  if(i===32)world.holes=hits;
  frame(42);const panels=boat.canvasWind.panels;assert.equal(panels.length,layouts[id].sails.length);
  for(const p of panels){
   const a=p.rest.attributes.position.array,b=p.live.attributes.position.array;assert.equal(p.mesh.geometry,p.live);
   let peak=report.moved[p.mesh.name]||0;
   for(let j=0;j<a.length;j+=3)peak=Math.max(peak,Math.hypot(a[j]-b[j],a[j+1]-b[j+1],a[j+2]-b[j+2]));
   report.moved[p.mesh.name]=peak;
  }
 }
 for(const value of Object.values(report.moved))assert(value>.001&&value<.18001);
 frame(15,true);frame(20);assert.equal(boat.damage.anchor.size,2);
 state.mode=3;world.holes=[];world.events=[{ship:state.id,id:1,kind:'explosion',frame:world.frame+1}];
 for(const wreck of [29.97,29.5,28,25,19,10,1]){
  state.wreck=wreck;
  for(const [r,d] of [[290,false],[291,true],[226,true],[225,false]]){frame(r);assert.equal(boat.distant,d);}
 }
 state.wreck=0;boat.frame(world,1/30,false,false,false,30);assert(!boat.root.visible);
 boat.dispose();assert.equal(scene.children.length,0);return report;
}
const result={tests:{},sources:{},receipts:{}};
for(const id of Object.keys(layouts)){result.tests[id]=await run(id);console.log(id,result.tests[id]);}
mkdirSync(work,{recursive:true});copyFileSync(join(archive,'hits.json'),join(work,'hits.json'));
const files=new Set(['Playtest/src/ships.js','Playtest/src/assets.js']);
for(const file of files){
 const text=readFileSync(join(root,file),'utf8');
 for(const m of text.matchAll(/\bfrom\s*['"]\.\/([\w-]+\.js)['"]/g))files.add('Playtest/src/'+m[1]);
}
for(const name of [...files,'Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs']){
 const path=join(work,'source',name);mkdirSync(dirname(path),{recursive:true});copyFileSync(join(root,name),path);
 result.sources[name]=sha(path);assert.equal(sha(join(root,name)),sha(path));
}
execFileSync(process.execPath,['--no-warnings',join(root,'Tests/FarTears/web.mjs'),work,near,far],{cwd:work,env:{...process.env,TEMP:work,TMP:work,TMPDIR:work},stdio:'inherit'});
for(const file of ['hits.json','handoff.json',...Object.keys(layouts).flatMap(k=>[k+'-near-glb.json',k+'-far-glb.json'])]){
 const hash=sha(join(work,file));assert.equal(hash,sha(join(archive,file)),file);result.receipts[file]=hash;
}
result.handoff=JSON.parse(readFileSync(join(work,'handoff.json')));
result.hits=Object.values(result.handoff.tested).reduce((a,b)=>a+b,0);assert.equal(result.hits,2978);
console.log(result.hits,'original impacts, matching cuts at',result.handoff.ranges);
writeFileSync(join(out,'replay.json'),JSON.stringify(result,null,2)+'\n');
