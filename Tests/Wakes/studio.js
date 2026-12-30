// Unmodified asset loading, lighting, filmic resolve, model and damage logic.
import * as T from 'three';
import {Shipyard,v} from '../../Playtest/src/assets.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Optics} from '../../Playtest/src/optics.js';
const canvas=document.querySelector('canvas');
const r=new T.WebGLRenderer({canvas,antialias:true,alpha:false});
const scene=new T.Scene(),camera=new T.PerspectiveCamera(51,16/9,.14,12000);
r.setSize(1440,810);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
r.outputColorSpace=T.SRGBColorSpace;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const gl=r.getContext(),post=new Optics(r),yard=new Shipyard(r);
const packet={world:{frame:60,holes:[],nodes:[]},ui:{moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0}}};
window.ready=yard.load(()=>{}).then(()=>{
 const sky=new Orrery(scene,yard);let boat;
 window.fly=({ship,frame,levels})=>{
  if(frame===1){
   boat?.dispose();boat=new Vessel(scene,yard,ship);
   r.setSize(1280,720);sky.configure(1);r.shadowMap.enabled=true;post.size(1280,720,1);
  }
  packet.world.frame=frame;boat.snap(ship);boat.frame(packet.world,1/30,false,false,true);
  for(const [i,{mesh}] of boat.wake.jets.entries()){
   const got=mesh.visible?[mesh.scale.z,mesh.material.opacity,mesh.material.color.r]:[0,0,0];
   if(got.some((value,j)=>Math.abs(value-levels[i][j])>.001))throw Error(`Frame ${frame} outlet ${i}: ${got} vs Unity ${levels[i]}`);
  }
  const angle=.18+1.21*(.5-.5*Math.cos(frame*.026));
  const at=v(1.05,-1.13,-18),eye=at.clone().add(v(19*Math.sin(angle),2.3,-19*Math.cos(angle)));
  camera.position.copy(boat.root.localToWorld(eye));camera.up.set(0,1,0).applyQuaternion(boat.root.quaternion);
  camera.lookAt(boat.root.localToWorld(at));camera.fov=33;camera.updateProjectionMatrix();camera.updateMatrixWorld();
  sky.frame(packet,ship,boat.root.position,camera,false);post.draw(scene,camera,1/30);
  if(gl.getError()!==0)throw Error('WebGL error');
  return canvas.toDataURL('image/jpeg',.96);
 };
 window.study=(design,eye,center,fov,throttle,yaw,pitch,level=1,advance=0)=>{
  if(boat)boat.dispose();
  const s={id:7,design,mode:0,docked:false,p:{x:0,y:1300,z:0},v:{x:0,y:0,z:0},f:{x:0,y:0,z:1},throttle,yaw,pitch};
  boat=new Vessel(scene,yard,s);
  camera.position.copy(boat.root.position).add(v(...eye));camera.lookAt(boat.root.position.clone().add(v(...center)));
  camera.fov=fov;camera.updateProjectionMatrix();camera.updateMatrixWorld();
  sky.configure(level);r.shadowMap.enabled=!!level;
  if(post.level!==level)post.size(1440,810,level);post.step=0;
  sky.frame(packet,s,boat.root.position,camera,false);
  for(let i=0;i<4;i++){
   boat.frame(packet.world,1/60+(i?0:advance),false,false,true);r.info.reset();post.draw(scene,camera,1/60);
  }
  return {image:canvas.toDataURL(),error:gl.getError(),tris:r.info.render.triangles,calls:r.info.render.calls};
 };
 return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,models:Object.keys(yard.models)};
});
