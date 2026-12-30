import * as T from 'three';
import {Shipyard,point,v} from '../../Playtest/src/assets.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Optics} from '../../Playtest/src/optics.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Salvos} from '../../Playtest/src/salvos.js';

const canvas=document.querySelector('canvas');
const r=new T.WebGLRenderer({canvas,antialias:true,powerPreference:'high-performance',alpha:false});
r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;r.outputColorSpace=T.SRGBColorSpace;
r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const gl=r.getContext(),post=new Optics(r),yard=new Shipyard(r),scene=new T.Scene(),solo=new T.Scene();
solo.background=new T.Color(0x030813);
const camera=new T.PerspectiveCamera(51,16/9,.14,12000),fx=new Salvos(scene),test=new Salvos(solo);
function format(width,height,quality){
 if(canvas.width!==width||canvas.height!==height||post.level!==quality){
  r.setSize(width,height);camera.aspect=width/height;post.size(width,height,quality);
 }
 r.shadowMap.enabled=!!quality;
}
function capture(world,repeats,movie=false){
 for(let i=0;i<repeats;i++){
  r.info.reset();post.draw(world,camera,1/60);
 }
 if(gl.getError()!==0)throw Error('WebGL failure');
 return {image:movie?canvas.toDataURL('image/jpeg',.97):canvas.toDataURL(),calls:r.info.render.calls,tris:r.info.render.triangles};
}
function screen(p){const a=point(p).project(camera);return [(a.x+1)*canvas.width/2,(1-a.y)*canvas.height/2,a.z];}
function pose(eye,target,up,fov){
 camera.position.copy(eye);camera.up.copy(up);camera.lookAt(target);camera.fov=fov;camera.updateProjectionMatrix();camera.updateMatrixWorld();
}
window.ready=yard.load(()=>{}).then(()=>{
 const sky=new Orrery(scene,yard);let boat=null;
 window.shot=({w,eye,center,fov,quality=1,skip=false,movie=false})=>{
  const s=w.ship;
  if(!boat||boat.design!==s.design){boat?.dispose();boat=new Vessel(scene,yard,s);}
  format(movie?1280:1600,movie?720:900,quality);sky.configure(quality);post.step=0;
  w.holes=[];w.nodes=[];w.ships=[s];
  boat.snap(s);boat.frame(w,1/60,false,false,true);
  const up=v(0,1,0).applyQuaternion(boat.root.quaternion);
  const local=([x,y,z])=>boat.root.localToWorld(v(-w.side*x,y,z));
  pose(local(eye),local(center),up,fov);
  sky.frame({world:w,ui:{moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0}}},s,boat.root.position,camera,false);
  fx.reset();
  if(!skip){
   fx.draw(w,s,w.h,0);if(w.step)fx.draw(w,s,w.h,w.dt*w.step);
   if(fx.count!==w.count)throw Error(`WebGL / C# vertex count: ${fx.count} vs ${w.count}`);
  }
  return {...capture(scene,movie?1:4,movie),gain:fx.mesh.material.color.r,writesVelocity:post.flow.previous.has(fx.mesh),
    muzzles:w.events.map(e=>screen(e.at)),heads:w.shots.map(b=>screen(b.p))};
 };
 window.detail=({w,k})=>{
  format(1200,220,1);post.step=0;
  const b=w.shots.find(q=>q.kind===k);w.shots=[b];w.ships=[w.ship];w.events=[];
  test.reset();test.draw(w,w.ship,w.h,0);
  const dir=point(b.v).normalize(),normal=v().crossVectors(dir,point(w.ship.p)).normalize(),up=v().crossVectors(normal,dir).normalize();
  const center=point(b.p).addScaledVector(dir,-14.6);
  pose(center.clone().addScaledVector(normal,26),center,up,19.5);
  const result=capture(solo,4),head=screen(b.p),tris=test.count/2;
  test.reset();const off=capture(solo,1);
  return {...result,head,extraCalls:result.calls-off.calls,expectedTris:tris,extraTris:result.tris-off.tris};
 };
 // Fixed camera and both real hulls: draw only packets that survived Codec.Decode.
 // Reuse the same effect across the whole flight; only the no-FX control hides it.
 window.crossing=trial=>{
  boat?.dispose();boat=null;fx.reset();format(1600,620,1);sky.configure(1);
  const [source,target]=trial.snapshots[0].ships,opening=point(source.p),goal=point(target.p);
  const middle=goal.clone().lerp(opening,.5),up=middle.clone().normalize(),axis=goal.clone().sub(opening).normalize();
  const flank=v().crossVectors(axis,up).normalize();
  middle.addScaledVector(axis,7);
  pose(middle.clone().addScaledVector(flank,111).addScaledVector(up,87).addScaledVector(axis,24),middle,up,34);
  const fleet=[source,target].map(s=>new Vessel(scene,yard,s)),images=[];
  for(const [index,w] of trial.snapshots.entries()){
   const s=w.ships[0],h=w.people.find(p=>p.id===11);
   for(const [i,craft] of fleet.entries()){
    craft.snap(w.ships[i]);craft.frame(w,.1,false,false,!i);
   }
   sky.frame({world:w,ui:{moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0}}},s,point(s.p),camera,false);
   fx.draw(w,s,h,.1);
   if(fx.count!==trial.counts[index*6])throw Error('wire vertex mismatch');
   if(![1,7,12,trial.snapshots.length-1].includes(index))continue;
   const enabled=fx.mesh.visible;fx.mesh.visible=false;post.step=0;const off=capture(scene,4);
   fx.mesh.visible=enabled;post.step=0;const on=capture(scene,4);
   images.push({frame:w.frame,head:w.shots.length?screen(w.shots[0].p):null,target:screen(w.ships[1].p),
      extraCalls:on.calls-off.calls,extraTris:on.tris-off.tris,visible:enabled,image:on.image,control:off.image});
  }
  fleet.forEach(t=>t.dispose());fx.reset();return images;
 };
 window.cost=w=>{
  format(1280,720,0);const s=w.ships[0],up=point(s.p).normalize();
  pose(point(s.p).addScaledVector(up,57),point(s.p),point(s.f),56);
  test.reset();test.draw(w,s,w.h,0);
  const render=()=>{test.draw(w,s,w.h,0);r.info.reset();r.render(solo,camera);};
  for(let i=0;i<15;i++)render();
  const px=new Uint8Array(4),flush=()=>gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);
  flush();const before=performance.now(),reps=60;
  for(let i=0;i<reps;i++)render();flush();
  const ms=(performance.now()-before)/reps,calls=r.info.render.calls,tris=r.info.render.triangles;
  const geo=r.info.memory.geometries,tex=r.info.memory.textures;
  for(let i=0;i<20;i++){test.reset();render();}
  if(geo!==r.info.memory.geometries||tex!==r.info.memory.textures)throw Error('pool resources grew');
  test.reset();r.info.reset();r.render(solo,camera);
  const idleCalls=r.info.render.calls;
  render(); // transition from the cap burst to a quiet packet without resetting
  const version=test.buffer.version,quiet={...w,frame:w.frame+3,shots:[],events:[]};
  for(let i=0;i<6;i++){
   test.draw(quiet,s,w.h,1/60);r.info.reset();r.render(solo,camera);
   if(r.info.render.calls||r.info.render.triangles||test.buffer.version!==version)throw Error('idle draw or upload');
  }
  const quietCalls=r.info.render.calls;
  test.dispose();fx.dispose();
  return {ms,calls,tris,idleCalls,quietCalls,error:gl.getError(),reps};
 };
 const dbg=gl.getExtension('WEBGL_debug_renderer_info');
 return {version:gl.getParameter(gl.VERSION),adapter:dbg&&gl.getParameter(dbg.UNMASKED_RENDERER_WEBGL),hdr:post.hdr};
});
