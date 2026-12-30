// Headless contract on the actual Vessel, its damage roots and high-detail GLBs.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {Group, Vector3, MeshBasicMaterial, DoubleSide, Raycaster} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';

const art = file => readFileSync(new URL('../../Art/'+file,import.meta.url));
const fleet = JSON.parse(art('Anchors/fleet.json'));
const point = ([x,y,z]) => new Vector3(-x,y,z);
// The separate Chromium test exercises real textures. Node has no image decoder.
const loader = new GLTFLoader().register(()=>({
 name:'GeometryOnly',loadMaterial:()=>Promise.resolve(new MeshBasicMaterial({side:DoubleSide}))
}));
for (const code of ['24','02','05','10']) {
 const bytes=art('Shipyard/Web/'+code+'.glb'), data=fleet[code];
 const {scene}=await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length),'');
 const original=new Map();scene.traverse(o=>{if(o.isMesh)original.set(o.name,o.material);});
 const s={id:7, design:+code, mode:0, docked:false, throttle:1, pitch:0, yaw:0,
          p:{x:0,y:1200,z:0},v:{x:0,y:0,z:0},f:{x:0,y:0,z:1}};
 const vessel=new Vessel(new Group(),{clone:()=>scene.clone(true)},s);
 const world={frame:8, holes:[]};
 function draw(changes={}) {
  Object.assign(s,changes);vessel.frame(world,1/60,false,false,true);
  const active=[];
  vessel.model.traverseVisible(o=>{if(o.isMesh&&!original.has(o.name))active.push(o);});
  return active;
 }
 const main=draw();
 assert.equal(main.length,2,code+' must light the two real Drive mouths');
 const check=(mesh,anchor)=>{
  const at=point(anchor.exit??anchor.center),axis=point(anchor.direction).normalize();
  assert.equal(mesh.parent.name,anchor.group);
  assert.ok(mesh.position.distanceTo(at)<1e-5,code+' misplaced '+anchor.group);
  assert.ok(new Vector3(0,0,1).applyQuaternion(mesh.quaternion).distanceTo(axis)<1e-5,code+' reflected axis');
  assert.equal(mesh.material.transparent,true);assert.equal(mesh.material.depthWrite,false);
  assert.equal(mesh.material.depthTest,true);assert.ok(mesh.material.opacity>0);
  const ray=new Raycaster(at,axis,.001,15);
  assert.equal(ray.intersectObject(scene).length,0,code+' blocked exit');
 };
 for (const [i,m] of main.entries()) check(m,data.drives[i]);
 const full=main[0].scale.z;
 assert.ok(draw({throttle:.2})[0].scale.z<full*.55,code+' drive power');
 assert.equal(draw({throttle:-.25}).length,2,code+' reverse');
 assert.equal(draw({throttle:0}).length,0);
 assert.equal(draw({pitch:.002,yaw:-.003}).length,0,code+' steering noise');
 for (const [yaw,pitch,indices] of [[1,0,[0,3]],[-1,0,[1,2]],[0,1,[0,1]],[0,-1,[2,3]]]) {
  const active=draw({pitch,yaw});assert.equal(active.length,indices.length,code+' wrong trim count');
  active.forEach((m,j)=>check(m,data.trim[indices[j]]));
 }
 const [mixed]=draw({yaw:.7,pitch:.7});
 assert.equal(draw().length,1);check(mixed,data.trim[0]);
 const lengths=[],opacities=[];
 for(let k=0;k<60;k++){
  draw();lengths.push(mixed.scale.z);opacities.push(mixed.material.opacity);
 }
 assert.ok(Math.max(...lengths)<.4*full&&Math.max(...lengths)>1.3*Math.min(...lengths),code+' pulse length');
 assert.ok(Math.min(...opacities)<.5*Math.max(...opacities),code+' pulse level');
 assert.equal(draw({docked:true,throttle:1}).length,0);
 for(const mode of [1,2,3,4,5])assert.equal(draw({docked:false,mode,wreck:10}).length,0,code+' shutdown in mode '+mode);
 const jetMeshes=[];
 vessel.model.traverse(o=>{if(o.isMesh&&!original.has(o.name))jetMeshes.push(o);});
 let freed=0;
 for(const item of jetMeshes)for(const asset of [item.geometry,item.material])asset.addEventListener('dispose',()=>freed++);
 for (const [key,mat] of original) if(!key.startsWith('Curtain_'))assert.equal(vessel.model.getObjectByName(key).material,mat);
 vessel.dispose();
 assert.equal(freed,jetMeshes.length*2);assert.ok(jetMeshes.every(item=>!item.parent));
 console.log(code+': real GLB exits, throttle, signed/mixed trim, pulses, shutdown, materials and cleanup OK');
}
