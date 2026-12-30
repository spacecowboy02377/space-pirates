// Loaded in lieu of the network entry point. Ocean, Readout, HUD, camera and all art are real.
import * as T from 'three';
import {Ocean} from './src/stage.js';
import {Readout,$} from './src/hud.js';
import {marker,centerline,grip} from '../Tests/Boardblade/points.mjs';
let ocean,hud,clock=0,rows,state,hand,home,seed=2037;
const trim={x:0,y:0},requireOK=(ok,reason)=>{if(!ok)throw Error(reason);};
window.boot=async()=>{
 Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
 $('menu').hidden=true;$('game').hidden=false;$('scope').getContext('2d',{willReadFrequently:true});
 hud=new Readout();ocean=new Ocean($('sky'),$('scope'),1);await ocean.prepare(()=>{});
 const gl=ocean.r.getContext(),ext=gl.getExtension('WEBGL_debug_renderer_info');
 Object.defineProperty(performance,'now',{value:()=>clock});
 return {level:ocean.post.level,gpu:gl.getParameter(ext?ext.UNMASKED_RENDERER_WEBGL:gl.RENDERER),gl:gl.getParameter(gl.VERSION),size:[ocean.canvas.width,ocean.canvas.height]};
};
window.begin=tape=>{
 rows=tape;seed=1957;clock=0;hud.reset();ocean.reset();ocean.resize();
};
const V=(...a)=>new T.Vector3(...a);
window.advance=i=>{
 clock=(i+24)*1000/60;
 const row=rows[24+3*Math.floor(i/6)];
 if(i%6===0){
  state=row.packet;hand=state.world.people.find(p=>p.id===state.id);home=state.world.ships.find(s=>s.id===hand.ship);
  ocean.snapshot(state,home,hand);hud.paint(state,home,hand,'',0,trim);
 }
 ocean.draw(1/60,false,trim);
 const {camera,people,weather,post}=ocean,gun=row.action==='bullet',actor=people.get(row.who),victim=people.get(row.target),idle=people.get(row.idle);
 const gl=ocean.r.getContext();requireOK(gl.getError()===gl.NO_ERROR&&!gl.isContextLost(),'WebGL failure');
 requireOK(weather.visible&&actor&&victim&&idle&&actor.parent===victim.parent,'not on occupied deck');
 const px=p=>{p=p.clone().applyMatrix4(actor.parent.matrixWorld).project(camera);return [(1+p.x)*innerWidth*.5,(1-p.y)*innerHeight*.5];};
 const edge=marker(actor,row.rank,gun),handhold=grip(actor,row.rank,gun);
 const trail=actor.parent.children.find(m=>m.name==='Boarding / blade & coil'&&m.visible),line=centerline(trail,gun);
 const chest=V(0,1.24,.14).applyMatrix4(victim.matrix);
 const rig=actor.getObjectByName('PoseRig');
 const bystanders=Array.from(people,([id,m])=>id===row.who||id===row.target?null:[id,m.matrix.elements.slice(),!!m.getObjectByName('PoseRig')?.visible]).filter(Boolean);
 const forward=victim.position.clone().sub(actor.position).normalize(),side=V(0,1,0).cross(forward);
 const point=p=>{const d=p.clone().sub(actor.position);return [d.dot(side),d.y,d.dot(forward)];};
 return {i,clock,tick:state.world.frame,hp:state.world.people.find(p=>p.id===row.target).hp,deck:ocean.s.id,defending:state.ui.defending,
   actor:actor.matrix.elements.slice(),victim:victim.matrix.elements.slice(),bystanders,tipLocal:point(edge),gripLocal:point(handhold),
   sternum:px(V(0,1.24,0).applyMatrix4(actor.matrix)),
   edge:px(edge),hand:px(handhold),wristM:handhold.toArray(),edgeM:edge.toArray(),
   base:px(actor.position),chest:px(chest),range:actor.position.distanceTo(victim.position),active:!!rig?.visible,
   line:line.map(px),originGap:line.length?line[0].distanceTo(edge):null,terminalGap:line.length?line.at(-1).distanceTo(chest):null,
   aim:gun?edge.clone().sub(marker(actor,row.rank,true,true)).normalize().dot(chest.clone().sub(edge).normalize()):null,
   idle:idle.matrix.elements.slice(),idleRig:!!idle.getObjectByName('PoseRig'),camera:camera.matrixWorld.elements.slice(),history:post.step,
   calls:ocean.r.info.render.calls,tris:ocean.r.info.render.triangles,hud:$('hud').innerText};
};
