// Project the two actual actors at fight start, not a handmade screen-space HUD mock-up.
// The test exercises Ocean.observe with Three's projection and arbitrary orbit attitudes.
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Ocean} from '../../Playtest/src/stage.js';
const v=(...a)=>new T.Vector3(...a);
const sets=[[800,520],[960,600],[1280,720],[1440,900],[1920,1080],[2560,1080],[1280,960]];
const rooms=[0,1,2,4,6]; // cabin, helm, weather deck, lookout, invading ship
const ranges=[[0,11,0,0],[0,-10,-2,0],[3.5,3,-2,-12],[-3.5,-15,3.5,15],[0,0,-2,-2.4],[3,-1,-3,-1],[-2,0,3,0],[0,0,0,0],[2,2.8,3,3.1],[0,3,-2,13]];
const counts={},examples=new Map();let points=0,frames=0,small=Infinity;
const fail=(kind,ex)=>{counts[kind]=(counts[kind]||0)+1;if(!examples.has(kind))examples.set(kind,ex)};
for (const [width,height] of sets)for (const tab of [0,3,5]) for(const room of rooms)for(const [x,z,tx,tz] of ranges)for(const phase of [0,1.741,3.1415]){
 const root=new T.Group();root.rotation.set(phase,-.63*phase,.2*phase);root.position.copy(v(0,1250,0).applyQuaternion(root.quaternion));
 const isCabin=room===0,layer=isCabin?0:2.1,defending=room===1||room===4;
 const h={id:1,x,z,room,slot:1},s={id:1,design:2};
 const ui={tab,foe:-8,defending,sightNote:''};
 const camera=new T.PerspectiveCamera(51,width/height,.14,12000);
 const cabin=root.clone();cabin.visible=isCabin;
 const people=new Map([[h.id,{position:v(-x,layer,z)}],[-8,{position:v(-tx,layer,tz)}]]);
 const scene={s,hand:h,packet:{ui},people,post:{},camera,cabin,market:{visible:false},look:new T.Matrix4(),pose:new T.Quaternion(),fleet:new Map([[s.id,{root}]])};
 const clamp=(a,b,c)=>Math.max(a,Math.min(b,c));
 const edge=clamp(8,Math.min(.037*height-10,.025*width-11),31);
 const tray=width-edge-clamp(211,Math.min(.262*width,.43*height),440)-clamp(98,Math.min(.1*width,.17*height),180)-clamp(6,.01*height,12);
 const left=.145*width,right=tab?tray-16:width*.845,top=.257*height,bottom=.663*height;
 Ocean.prototype.observe.call(scene,1/60,false);frames++;
 const old=camera.position.clone();Ocean.prototype.observe.call(scene,1/60,false);assert(camera.position.distanceTo(old)<1e-5);
 for(const [id,guy] of people){
  const yPos=[];
  for(const y of [0,1.15,2.3]){
   const p=guy.position.clone();p.y+=y;root.localToWorld(p);p.project(camera);
   const px=(p.x+1)*width/2,py=(1-p.y)*height/2;points++;yPos.push(py);
   const example={width,height,room,tab,x,z,tx,tz,id,px:Math.round(px),py:Math.round(py)};
   if(!(p.z>-1&&p.z<1))fail('behind',example);
   if(px>right)fail(tab?'tray':'rail',example);
   if(px<left)fail('radar',example);
   if(py<top)fail('navigation',example);
   if(py>bottom)fail('actionStrip',example);
  }
  if(Math.abs(tz-z)<7)small=Math.min(small,Math.abs(yPos[0]-yPos[2])/height);
 }
 assert(camera.position.length()>992);
}
console.log({frames,points,small,counts,examples:[...examples.values()].slice(0,3)});
assert.deepEqual(counts,{},'Fighters must be in the clear when the Gunnery or Crew panel opens');
assert(small>.033,'Nearby opponents became too small');
