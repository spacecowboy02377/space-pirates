// Unlike contract.test.mjs (the archived Stage-L experiment), test the working tree.
import assert from 'node:assert/strict';
import test from 'node:test';
import {readFileSync} from 'node:fs';
import {gunzipSync} from 'node:zlib';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Shipyard} from '../../Playtest/src/assets.js';

const read=file=>readFileSync(new URL('../../'+file,import.meta.url));
const tape=gunzipSync(read('Evidence/FleetPerf/I-match-fleet/replay.tsv.gz')).toString().trim().split('\n');
const world=tape.filter(s=>s.startsWith('packed\t')).map(s=>JSON.parse(s.split('\t')[1]).world).find(w=>w.frame===77);
const yard=new Shipyard();
const loader=new GLTFLoader().register(()=>({name:'cpu',loadTexture:async()=>new T.Texture()}));
for(const id of ['02','05','10','24'])for(const far of [false,true]){
 const raw=read(`Art/${far?'ShipLOD':'Shipyard'}/Web/${id}.glb`);
 const {scene}=await loader.parseAsync(raw.buffer.slice(raw.byteOffset,raw.byteOffset+raw.length),'');
 if(far)yard.lods.set('lod/'+id,scene);else yard.models[id]=scene;
}

function setUp(){
 const scene=new T.Scene(),fx=new Debris(scene,new T.Group());
 const fleet=new Map(world.ships.map((s,i)=>[s.id,new Vessel(scene,yard,s,i>=4)]));
 fx.sync(world,world.ships[0],{room:1},fleet,null);
 return {scene,fx,fleet,dispose(){fx.reset();for(const boat of fleet.values())boat.dispose();}};
}

test('a fresh hit, a held draw and a clear require no pre-render mesh compositions',()=>{
 const rig=setUp();let touches=0,meshes=0;
 for(const boat of rig.fleet.values()){
  boat.root.traverse(node=>{
   if(!node.isMesh)return;
   meshes++;const update=node.updateMatrix;
   node.updateMatrix=function(){touches++;return update.call(this);};
  });
  for(const w of [world,world,{holes:[]}])boat.damage.update(w,boat.id);
 }
 assert(meshes>0);rig.dispose();
 assert.equal(touches,0,'damage traversed meshes instead of sail pivots');
});

// Do not use getWorldPosition, localToWorld or worldToLocal here. They refresh
// the very ancestors being tested, masking a one-frame error before renderer traversal.
function posed(node){
 const local=new T.Matrix4().compose(node.position,node.quaternion,node.scale);
 return node.parent?posed(node.parent).multiply(local):local;
}
test('held wounds track moving ancestors, both posed banks and first-frame tier swaps',()=>{
 const {scene,fx,fleet,dispose}=setUp();let checks=0,tools=0,swaps=0;
 for(const [i,range] of [50,291,226,225,350,80].entries()){
  // No intervening snapshot or renderer pass; even an unchanged hit list can move.
  scene.position.x+=1.125;scene.rotation.y+=.08;
  for(const b of fleet.values()){
   const prior=b.model;
   b.frame(world,1/60,false,false,false,range);
   if(prior!==b.model){assert.equal(prior.parent,null);swaps++;}
   assert.equal(b.distant,[false,true,true,false,true,false][i]);
   b.root.rotation.set(.09,-.16*i,.03);b.root.position.y+=.7;
   b.model.position.set(-.3,i*.05,2.1);
   for(const k of [5,6])b.sections[k].rotation.set(.07*k,.03*i,-.05*k);
   b.damage.update(world,b.id);
   assert(b.damage.inverse.equals(posed(b.root).invert()),'stale navigation inverse');
   for(const bank of b.sections.slice(5)){
    assert(bank.matrixWorld.equals(posed(bank)),`stale ${bank.name} matrix`);checks++;
   }
  }
  fx.draw(1/60);
  for(const {item,boat,id,zone} of fx.tools){
   const expected=boat.damage.anchor.get(id).clone().applyMatrix4(posed(boat.sections[zone]));
   assert(item.position.clone().applyMatrix4(posed(boat.root)).distanceTo(expected)<1e-7,'first-frame tool slip');
   tools++;
  }
 }
 assert(checks>0&&tools>0&&swaps>0);console.log({checks,tools,swaps});dispose();
});

test('each live drive and trim jet follows the new mesh, not a detached or unposed section',()=>{
 const layout=JSON.parse(read('Art/Anchors/fleet.json'));
 let attachments=0,swaps=0;
 for(const code of Object.keys(layout)){
  const scene=new T.Scene(),s={...world.ships.find(x=>x.design===+code),docked:false,mode:0};
  const b=new Vessel(scene,yard,s),jets=b.wake.jets.map(j=>j.mesh);
  const {drives,trim}=layout[code],mounts=[...drives,...trim];assert.equal(jets.length,6);
  for(const [i,[throttle,yaw,pitch,active]] of [[1,0,0,[0,1]],[0,1,0,[2,5]],[0,-1,0,[3,4]],
       [0,0,1,[2,3]],[0,0,-1,[4,5]],[0,.7,.7,[2]],[-.25,0,0,[0,1]],[0,0,0,[]]].entries()){
   const prior=b.model;
   b.snap({...s,throttle,yaw,pitch});b.root.rotation.y+=.13;
   b.frame(world,1/60,false,false,false,i%2?360:80);scene.updateMatrixWorld();
   if(i){assert.notEqual(b.model,prior);assert.equal(prior.parent,null);swaps++;}
   for(const [j,mesh] of jets.entries()){
    const mount=mounts[j],group=b.model.getObjectByName(mount.group);
    assert.equal(mesh.parent,group);assert.equal(mesh.visible,active.includes(j));
    const [x,y,z]=mount.exit??mount.center;
    const expected=new T.Vector3(-x,y,z).applyMatrix4(posed(group));
    assert(new T.Vector3().setFromMatrixPosition(mesh.matrixWorld).distanceTo(expected)<1e-7);
    assert(mesh.matrixWorld.equals(posed(mesh)));attachments++;
   }
  }
  b.dispose();assert(jets.every(m=>!m.parent));
 }
 console.log({attachments,swaps});
});
