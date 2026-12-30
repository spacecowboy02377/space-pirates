import {Ocean} from './src/stage.js';
import {Vector3} from 'three';
let stage,clock=0,take,view;
const round=n=>Math.round(n*100)/100;
const xyz=v=>new Vector3(-v.x,v.y,v.z);
const pix=v=>{const q=v.clone().project(stage.camera);return [round((q.x+1)*innerWidth/2),round((1-q.y)*innerHeight/2)];};
const px=(a,b)=>round(Math.hypot(a[0]-b[0],a[1]-b[1]));
window.boot=async()=>{
 let seed=89;Math.random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
 stage=new Ocean(document.querySelector('#sky'),document.querySelector('#scope'),1);
 await stage.prepare(()=>{});
 const gl=stage.r.getContext(),info=gl.getExtension('WEBGL_debug_renderer_info');
 Object.defineProperty(performance,'now',{value:()=>clock});
 return {width:stage.canvas.width,height:stage.canvas.height,level:stage.post.level,renderer:gl.getParameter(info.UNMASKED_RENDERER_WEBGL),userAgent:navigator.userAgent};
};
window.begin=data=>{
 take=data;stage.reset();clock=0;
 const lance=take.tape[take.from].kind===4;
 view=data.custom??(take.special?{zoom:88,el:68,az:139}:lance?{zoom:73,el:50,az:95}:{zoom:60,el:37,az:36});
 Object.assign(stage,view);return view;
};
window.advance=tick=>{
 const {tape,from,pair,special}=take;
 const {packet,fire,mount,kind,shooter,next}=tape[tick];
 clock=(tick-from)*1000/30;
 if(packet){
  const w=packet.world;
  if(pair){w.shots=[];w.events=w.events.filter(e=>!(e.ship===shooter&&e.frame===fire));}
  const home=w.ships[0],hand=w.people.find(h=>h.ship===home.id&&h.rank===2);
  stage.snapshot(packet,home,hand);
 }
 stage.draw(1/30,false,{x:0,y:0});
 const w=stage.packet.world,owner=w.ships.find(h=>h.id===shooter),root=stage.fleet.get(owner.id).root;
 const attached=xyz(mount).applyQuaternion(root.quaternion).add(root.position);
 const anchor=pix(attached),launch=tape[fire]?.bolt?.p??tape[fire+3]?.packet?.world.events.find(e=>e.ship===shooter&&e.frame===fire)?.at;
 const at=launch&&w.shots.some(b=>b.owner===shooter)?xyz(launch):null,flash=at?pix(at):null;
 const adjacent=pix(xyz(next).applyQuaternion(root.quaternion).add(root.position));
 const path=[];
 for(let j=tick;w.shots.some(b=>b.owner===shooter)&&j>=tick-7&&tape[j]?.bolt;j--)path.push(pix(xyz(tape[j].bolt.p)));
 const png=(special?tick>=96:tick>=23 && tick<=27)?stage.canvas.toDataURL('image/png'):null;
 const sun=stage.system.sun.position.clone().sub(stage.system.sun.target.position).normalize();
 return {tick,png,anchor,adjacent,flash,path,deltaPx:flash?px(anchor,flash):null,deltaM:at?round(attached.distanceTo(at)):null,
  speed:round(xyz(owner.v).length()),sunDot:round(root.position.clone().normalize().dot(sun)),
  worldTick:w.frame,kind,fire,draws:stage.r.info.render.calls};
};
