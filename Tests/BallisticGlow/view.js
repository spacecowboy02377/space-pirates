import {Ocean} from './src/stage.js';
import {Readout} from './src/hud.js';
import {Vector3,Raycaster} from 'three';

let ocean, clock=0, hud, active, seed=118;
const trim={x:0,y:0};
const xyz=p=>new Vector3(-p.x,p.y,p.z);
const el=id=>document.getElementById(id);
const crop=document.createElement('canvas'), ctx=crop.getContext('2d',{willReadFrequently:true});
const bits=(canvas,x,y,w,h)=>{
 crop.width=w;crop.height=h;ctx.drawImage(canvas,-x,-y);return crop.toDataURL().split(',')[1];
};
const project=p=>{
 const q=p.clone().project(ocean.camera);
 return [(1+q.x)*innerWidth/2,(1-q.y)*innerHeight/2,q.z];
};
window.boot=async level=>{
 Math.random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
 el('menu').hidden=true;el('game').hidden=false;
 el('scope').getContext('2d',{willReadFrequently:true});
 await Promise.all(['12px Plex','600 14px Barlow','600 14px Cinzel'].map(f=>document.fonts.load(f)));
 ocean=new Ocean(el('sky'),el('scope'),level);hud=new Readout();
 await ocean.prepare(()=>{});
 const gl=ocean.r.getContext(),dbg=gl.getExtension('WEBGL_debug_renderer_info');
 Object.defineProperty(performance,'now',{value:()=>clock});
 const round=ocean.salvos.round;
 ocean.salvos.round=function(shot,...args){
  // Omit only the measured flying packet. Its flash, other shots and all HUD remain live.
  if(active.off && shot.id===active.id)return;
  return round.call(this,shot,...args);
 };
 return {width:ocean.canvas.width,height:ocean.canvas.height,level:ocean.post.level,renderer:gl.getParameter(dbg.UNMASKED_RENDERER_WEBGL)};
};
window.start=data=>{active=data;seed=118;clock=0;ocean.reset();hud.reset();};
window.step=({tick,packet,at,save})=>{
 clock=(tick-active.from)*1000/30;
 if(packet){
  const hand=packet.world.people.find(h=>h.id===packet.id), ship=packet.world.ships.find(s=>s.id===hand.ship);
  ocean.snapshot(packet,ship,hand);hud.paint(packet,ship,hand,'',0,trim);
 }
 ocean.draw(1/30,false,trim);
 const {salvos:fx,post,camera,s,canvas,scope}=ocean, {world,ui}=ocean.packet;
 if(camera.fov!==47 || post.flow.previous.has(fx.mesh) || ocean.r.getContext().getError())throw Error('Camera, velocity or GL failure');
 const projected=at?project(xyz(at)):null;
 const visible=projected && projected[2]>-1 && projected[2]<1 && projected[0]>12 && projected[0]<innerWidth-12 && projected[1]>12 && projected[1]<innerHeight-12;
 const center=visible?projected:[innerWidth/2,innerHeight/2];
 const x=Math.min(innerWidth-224,Math.max(0,Math.round(center[0]-112))),y=Math.min(innerHeight-146,Math.max(0,Math.round(center[1]-73)));
 const flight=world.shots.some(b=>b.id===active.id),head=flight&&at;
 let point=null,err=null;
 if(head&&!active.off){
  const pos=fx.mesh.geometry.attributes.position;
  const p=new Vector3(),v=new Vector3();err=Infinity;
  for(let i=0;i<fx.count;i+=4){
   p.set(0,0,0);for(let j=0;j<4;j++)p.add(v.fromBufferAttribute(pos,i+j));p.multiplyScalar(.25);
   const diff=p.distanceTo(xyz(at));if(diff<err){err=diff;point=project(p);}
  }
  if(!(err<.1))throw Error(`Head not at simulated position: ${err} at ${tick}`);
 }
 const rails=Array.from(document.querySelectorAll('#hud > :not([hidden])'),p=>p.getBoundingClientRect()).filter(r=>r.width&&r.height);
 const covered=visible && rails.some(r=>center[0]>=r.left&&center[0]<=r.right&&center[1]>=r.top&&center[1]<=r.bottom);
 const gate=ocean.berth.gate;
 const obstruction=at&&gate.visible&&ocean.system.home.visible?new Raycaster(camera.position,xyz(at).sub(camera.position).normalize(),camera.near,xyz(at).distanceTo(camera.position)).intersectObject(gate,false)[0]?.distance:null;
 const snap={tick,frame:world.frame,flight,err,point,projected,x,y,covered,visible:!!visible,gateMetres:obstruction??null,
  range:at?xyz(at).distanceTo(xyz(s.p)):null,eye:at?xyz(at).distanceTo(camera.position):null,
  draws:ocean.r.info.render.calls,triangles:ocean.r.info.render.triangles,vertices:fx.count,
  jitter:post.step,sight:ui.sightWarning||ui.zoneName,distance:ui.sightMetres,
  scope:bits(scope,innerWidth/2-150,innerHeight/2-80,300,160)};
 if(save){
  snap.raw=bits(canvas,x,y,224,146);
  ctx.drawImage(scope,-x,-y);snap.view=crop.toDataURL().split(',')[1];
 }
 return snap;
};
