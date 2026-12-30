// CPU probe: GLB meshes, actual Vessel/Damage uniforms and CanvasWind bindings.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {point} from '../../Playtest/src/assets.js';

const probes=JSON.parse(readFileSync(process.argv[2]));
const loader=new GLTFLoader().register(()=>({name:'CPU',loadMaterial:async()=>new T.MeshStandardMaterial()}));
const models=new Map();
const toSim=v=>[-v.x,v.y,v.z];
const out=[];
const debris=new Debris(new T.Group(),new T.Group());
for(const {design,level,name,ship,frame,hit,repair,repaired,pair} of probes){
 const key=String(design).padStart(2,'0'),far=level==='far';
 for(const prefix of ['', 'lod/']){
  if(models.has(prefix+key))continue;
  const bin=readFileSync(`Art/${prefix?'ShipLOD':'Shipyard'}/Web/${key}.glb`);
  models.set(prefix+key,(await loader.parseAsync(bin.buffer.slice(bin.byteOffset,bin.byteOffset+bin.length),'')).scene);
 }
 const yard={clone:key=>models.get(key).clone(true),hasLOD:()=>true};
 const boat=new Vessel(new T.Group(),yard,ship,far);
 assert.equal(boat.distant,far);
 const mesh=boat.model.getObjectByName(name),base=mesh.geometry,uv=base.attributes.uv.array.slice();
 const range=far?360:25, zone=boat.sections[hit.zone];
 const draw=(frame,holes,metres)=>boat.frame({frame,holes},1/30,false,false,false,metres);
 const tick=(frame,holes)=>{
  if(boat.canvasWind)boat.canvasWind.update({frame,holes},ship,range);
  else boat.damage.update({frame,holes},ship.id);
 };
 draw(frame-2,[],range);draw(frame-1,[],range);
 if(!far)assert.notEqual(mesh.geometry,base,'flutter must be live before impact');
 // Exercise hits while the sail bank is pitched and the ship is not at identity.
 boat.root.rotation.set(-.4,.71,.2);zone.rotation.x=.032;
 tick(frame,[hit]);boat.root.updateMatrixWorld(true);
 const anchor=boat.damage.anchor.get(hit.id).clone();
 const shader={uniforms:{},vertexShader:'#include <project_vertex>',fragmentShader:'#include <color_fragment>'};
 const material=Array.isArray(mesh.material)?mesh.material[0]:mesh.material;
 material.onBeforeCompile(shader);
 const h=shader.uniforms.puncture.value[0];
 assert.ok(anchor.distanceTo(new T.Vector3(h.x,h.y,h.z))<1e-6 && h.w===.86+.044*hit.loss,'puncture uniform');
 assert.ok(shader.fragmentShader.includes('if(d<0.)discard;'),'no cutout');
 const tri=new T.Triangle(),nearest=new T.Vector3(),sample=new T.Vector3(),aim=point(hit.at);
 const a=base.attributes.position,idx=base.index.array,k=pair[0]*3;
 tri.setFromAttributeAndIndices(a,idx[k],idx[k+1],idx[k+2]);tri.closestPointToPoint(aim,nearest);
 const weights=new T.Vector3();
 let worst=-Infinity,drift=0;
 for(const step of [0,1,4]){
  zone.rotation.x=[.032,-.03,0,.016,.008][step];
  tick(frame+step,[hit]);boat.root.updateMatrixWorld(true);
  assert.ok(boat.damage.anchor.get(hit.id).equals(anchor),'gust moved anchor');
  const live=mesh.geometry.attributes.position;
  for(const face of pair){
   const j=face*3;
   tri.setFromAttributeAndIndices(a,idx[j],idx[j+1],idx[j+2]);
   tri.getBarycoord(nearest,weights);
   tri.setFromAttributeAndIndices(live,idx[j],idx[j+1],idx[j+2]);
   sample.set(0,0,0).addScaledVector(tri.a,weights.x).addScaledVector(tri.b,weights.y).addScaledVector(tri.c,weights.z);
   drift=Math.max(drift,sample.distanceTo(nearest));
   if(shader.vertexShader.includes('invShip*modelMatrix'))sample.applyMatrix4(mesh.matrixWorld).applyMatrix4(shader.uniforms.invShip.value);
   else assert.match(shader.vertexShader,/hullLocal\s*=\s*position\s*;/,'unknown varying space');
   const ragged=.12*Math.sin(sample.x*8.5)*Math.cos(sample.y*13)+.072*Math.sin(sample.z*15.2);
   worst=Math.max(worst,sample.distanceTo(anchor)+ragged-h.w);
  }
 }
 assert.deepEqual(mesh.geometry.attributes.uv.array,uv,'changed UV');
 const during={frame:repair.frame,holes:[{...hit,...repair}],events:[]};
 const fleet=new Map([[ship.id,boat]]);
 debris.sync(during,ship,{room:1},fleet,null);
 const item=debris.scars.get(hit.id);
 assert.ok(item.visible&&item.userData.drone.visible,'repair not presented');
 const posed=boat.root.worldToLocal(zone.localToWorld(anchor.clone()));
 const scanner=item.position.distanceTo(posed);
 debris.sync(during,ship,{room:2},fleet,null);
 assert.ok(item.position.distanceTo(point(hit.outlet))<1e-6,'deck socket moved');
 debris.reset();
 // Cross both actual LOD thresholds with the same live breach. Never reuse
 // an anchor from a different tessellation, or lose it during the swap.
 const root=boat.root;
 draw(repair.frame,during.holes,far?25:360);
 assert.equal(boat.distant,!far);assert.equal(boat.root,root);
 assert.equal(mesh.geometry,base,'template not restored on LOD switch');
 const switched=toSim(boat.damage.anchor.get(hit.id));
 draw(repair.frame+1,during.holes,range);
 assert.equal(boat.distant,far);assert.ok(boat.damage.anchor.get(hit.id).distanceTo(anchor)<1e-6,'LOD return drift');
 const restored=boat.damage.holes[hit.zone-5][0];
 draw(repaired,[],range);assert.equal(boat.damage.anchor.size,0);assert.equal(restored.w,0,'repair did not clear uniform');
 out.push({anchor:toSim(anchor),nearest:toSim(nearest),error:anchor.distanceTo(nearest),drift,worst,scanner,switched});
 boat.dispose();
}
console.log(JSON.stringify(out));