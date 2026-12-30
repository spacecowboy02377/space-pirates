import {Ocean} from '../../Playtest/src/stage.js';
import {Readout} from '../../Playtest/src/hud.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {surface,recordingOcean} from '../Parallax/sink.mjs';

// Consume real DOM paint results via Parallax's existing sink. The scope recorder
// additionally needs screen-space triangle tips and crosshair centres.
class Scope {
 clearRect(){this.labels=[];this.arrows=[];this.circles=[];this.dx=this.dy=0;}
 save(){} restore(){this.dx=this.dy=0;}
 translate(x,y){this.dx=x;this.dy=y;}
 beginPath(){this.path=[];} closePath(){} stroke(){} fillRect(){}
 moveTo(x,y){this.path.push([x+this.dx,y+this.dy]);}
 lineTo(x,y){this.moveTo(x,y);}
 fill(){if(this.path.length===3)this.arrows.push(this.path);}
 measureText(text){return {width:text.length*7};}
 fillText(text,x,y){this.labels.push({text,x:x+this.dx,y:y+this.dy,origin:[this.dx,this.dy]});}
 arc(x,y,r){if(r===21)this.circles.push([x,y]);}
}
const reflect=p=>({x:-p.x,y:p.y,z:p.z});
const basis=(node,lens=false)=>{
 const axis=(x,y,z)=>reflect(new T.Vector3(x,y,z).applyQuaternion(node.quaternion));
 // The camera uses -Z; the hull uses +Z and its local X is reflected by Vessel.snap.
 return {p:reflect(node.position),right:axis(lens?1:-1,0,0),up:axis(0,1,0),front:axis(0,0,lens?-1:1)};
};
export function recorder(){
 let now=0;
 Object.defineProperty(globalThis,'performance',{value:{now:()=>now},configurable:true});
 const hud=surface(Readout),ctx=new Scope(),{o,reset}=recordingOcean(Ocean,T,ctx,1);
 let x=0,y=0;
 return (packet,ship,hand)=>{
  const {sample:q,world,ui}=packet;
  now+=q.dt*1000;
  const card=hud.paint(packet,ship,hand);
  if(q.reset){reset();o.az=q.az;o.el=q.el;o.zoom=q.zoom;x=y=0;}
  globalThis.innerWidth=q.width;globalThis.innerHeight=q.height;o.camera.aspect=q.width/q.height;
  o.snapshot(packet,ship,hand);
  for(const [id,v] of o.fleet){
   if(q.reset){v.root.position.copy(v.next);v.root.quaternion.copy(v.rotation);}
   const local=id===ship.id;
   v.frame(world,q.dt,local&&(hand.room===3||hand.room===4),false,local);
  }
  if(q.beginDrag)o.canvas.onpointerdown({button:2,pointerId:1,clientX:x,clientY:y});
  if(q.dx||q.dy)o.canvas.onpointermove({pointerId:1,clientX:x+=q.dx,clientY:y+=q.dy});
  if(q.wheel)o.canvas.onwheel({deltaY:q.wheel,preventDefault(){}});
  o.observe(q.dt,q.focus);
  const home=o.fleet.get(ship.id).root,target=o.fleet.get(ui.locked)?.root;
  o.scopePaint(world,ship,hand,{x:q.tx,y:q.ty},home);
  const goal=o.targetPoint(hand.room===3||hand.room===4);
  return {w:q.width,h:q.height,azimuth:o.az,elevation:o.el,zoom:o.zoom,eye:basis(o.camera,true),fov:o.camera.fov,
          home:basis(home),target:target&&basis(target),goal:reflect(goal),card,labels:ctx.labels,arrows:ctx.arrows,circles:ctx.circles};
 };
}
