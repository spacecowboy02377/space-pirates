import * as T from 'three';
import {Shipyard,group,point,v} from './assets.js';
import {Orrery} from './orrery.js';
import {Vessel,Debris} from './ships.js';
import {Optics} from './optics.js';
import {Fencing} from './fencing.js';
import {Berth} from './berth.js';
import {Cutter} from './cutter.js';
import {BreachFX} from './breach-fx.js';
import {InterceptField} from './intercept-field.js';
import {Salvos} from './salvos.js';
import {Wreckage} from './wreckage.js';
import {Grapnels} from './grapnels.js';
import {Slipstream} from './slipstream.js';
import {fitLivery,clearLiveryCache} from './livery.js';
import {attachStallSigns} from './stall-signs.js';
const toRad=Math.PI/180;
export class Ocean {
 constructor(canvas,scope,quality){
  this.canvas=canvas;this.scope=scope;this.ctx=scope.getContext('2d');this.scene=new T.Scene();this.camera=new T.PerspectiveCamera(51,1,.14,12000);
  this.r=new T.WebGLRenderer({canvas,antialias:true,powerPreference:'high-performance',alpha:false,preserveDrawingBuffer:false});
  this.r.toneMapping=T.ACESFilmicToneMapping;this.r.toneMappingExposure=1.02;this.r.outputColorSpace=T.SRGBColorSpace;
  this.r.shadowMap.type=T.PCFSoftShadowMap;this.r.info.autoReset=false;
  this.yard=new Shipyard(this.r);this.post=new Optics(this.r);this.people=new Map();this.fencing=new Fencing();this.fleet=new Map();this.ready=false;this.pose=new T.Quaternion();this.look=new T.Matrix4();
  this.quality(quality);this.bind();
 }
 async prepare(progress){
  if(this.ready)return;
  await this.yard.load(progress,{lod:false});
  this.system=new Orrery(this.scene,this.yard);this.system.configure(this.level);this.fx=new Debris(this.scene,this.yard.interior('robot'));
  this.cabin=this.yard.interior();this.weather=this.yard.interior('deck');this.weather.visible=false;
  this.berth=new Berth(this.system.home);
  this.cutter=new Cutter(this.scene);this.cutter.resolve=id=>this.fleet.get(id)?.root;this.cutter.lode=id=>this.system.nodes.get(id);
  this.breach=new BreachFX(this.scene);this.breach.bind(this.fx.scars,this.cabin);
  this.field=new InterceptField(this.scene);this.field.fleet=this.fleet;
  this.market=group();const stalls=this.yard.clone('Market');stalls.scale.x=-1;this.market.add(stalls);
  this.scene.add(this.cabin,this.weather,this.market);
  this.market.visible=this.cabin.visible=false;
  attachStallSigns(this.market);
  this.salvos=new Salvos(this.scene);this.wreckage=new Wreckage(this.scene);
  this.grapnels=new Grapnels(this.scene);this.grapnels.resolve=id=>this.fleet.get(id)?.root;
  this.slipstream=new Slipstream(this.scene);
  progress('Warming up the light rigs…');
  const crew=group(this.scene);for(const k of ['Captain','Officer','Crew'])crew.add(this.yard.clone(k));
  const boat=new Vessel(this.scene,this.yard,{id:0,design:2,p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1}});
  this.r.setRenderTarget(this.post.level?this.post.color:null);
  try{
   await this.r.compileAsync(this.scene,this.camera);
   this.cabin.visible=true;await this.r.compileAsync(this.scene,this.camera);
  }finally{this.r.setRenderTarget(null);this.cabin.visible=false;boat.dispose();crew.removeFromParent();}
  this.ready=true;this.reset();
 }
 reset(){
  this.fencing.reset();this.berth?.reset();this.cutter?.reset();this.breach?.reset();this.field?.reset();
  this.grapnels?.reset();this.salvos?.reset();this.wreckage?.reset();this.slipstream?.reset();
  if(this.weather)this.weather.visible=false;
  this.az=88;this.el=30;this.zoom=72;this.drag=false;this.post.step=0;this.lastRoom=-1;this.lastVessel=0;this.lastTrack=false;this.post.flow.reset();this.packet=null;
  for(const c of this.fleet.values())c.dispose();this.fleet.clear();for(const c of this.people.values())c.removeFromParent();this.people.clear();clearLiveryCache();this.fx?.reset();this.system?.clear();
 }
 quality(level){this.level=level;this.r.shadowMap.enabled=level>0;this.system?.configure(level);this.resize();}
 resize(){
  let w=innerWidth,h=innerHeight;const dpr=Math.min(devicePixelRatio||1,[1,1.25,2][this.level]);
  let scale=Math.min(dpr,Math.sqrt([1280*720,1920*1080,2560*1440][this.level]/(w*h)));
  let width=Math.max(1,Math.floor(w*scale)),height=Math.max(1,Math.floor(h*scale));
  this.r.setSize(width,height,false);this.post.size(width,height,this.level);this.camera.aspect=w/h;this.camera.updateProjectionMatrix();
  this.scope.width=w*dpr;this.scope.height=h*dpr;this.ctx.setTransform(dpr,0,0,dpr,0,0);
 }
 bind(){
  const c=this.canvas;c.oncontextmenu=e=>e.preventDefault();
  c.onpointerdown=e=>{if(e.button!==2&&e.button!==0)return;this.drag=true;this.pointer=[e.clientX,e.clientY];c.setPointerCapture(e.pointerId);};
  c.onpointermove=e=>{if(!this.drag)return;this.az+=(e.clientX-this.pointer[0])*.26;this.el=T.MathUtils.clamp(this.el+(e.clientY-this.pointer[1])*.21,-53,78);this.pointer=[e.clientX,e.clientY];};
  c.onpointerup=c.onlostpointercapture=()=>this.drag=false;
  c.onwheel=e=>{e.preventDefault();this.zoom=T.MathUtils.clamp(this.zoom+e.deltaY*.043,32,152);};
 }
 snapshot(packet,home,h){
  this.packet=packet;this.home=home;this.hand=h;const w=packet.world;
  const s=this.s=w.ships.find(x=>x.id===h.aboard)||home;
  const origin=point(s.p),active=new Set();for(const a of w.ships){
   const metres=a.id===s.id?0:point(a.p).distanceTo(origin);
   if(metres>(this.level?1000:640))continue;
   active.add(a.id);let boat=this.fleet.get(a.id);
   if(!boat||boat.design!==a.design){boat?.dispose();boat=new Vessel(this.scene,this.yard,a,metres>290);this.fleet.set(a.id,boat);}
   else boat.snap(a);
  }
  for(const [i,t] of this.fleet)if(!active.has(i)){t.dispose();this.fleet.delete(i);}
  this.fx.sync(w,s,h,this.fleet,this.cabin);
  this.cabin.visible=h.room===0;this.market.visible=h.room===5;const inside=this.cabin.visible,market=this.market.visible;
  const r=this.fleet.get(s.id).root;
  if(market){this.market.position.copy(point(packet.ui.port).normalize().multiplyScalar(1390));this.market.rotation.x=-.05;}
  const parent=inside?this.cabin:market?this.market:r;const present=new Set();
  for(const p of w.people){
   if(p.hp<=0||s.mode===3||s.mode===4)continue;
   if(market?p.room!==5:(p.aboard||p.ship)!==s.id||p.room===5||inside!==(p.room===0||p.room===3))continue;
   if(!market&&!inside&&(h.room===3||h.room===4))continue;
   if(!market&&(h.room===7)!==(p.room===7))continue;
   let guy=this.people.get(p.id),type=['Crew','Officer','Captain'][p.rank];
   if(!guy||guy.userData.type!==type){guy?.removeFromParent();guy=this.yard.clone(type);guy.userData.type=type;this.people.set(p.id,guy);}
   const target=v(-p.x,inside||market?0:p.room===7?-5:2.1,p.z);
   if(guy.parent!==parent||guy.position.distanceTo(target)>4.6){parent.add(guy);guy.position.copy(target);}
   fitLivery(guy,p,w.ships.find(a=>a.id===p.ship));
   guy.userData.goal=target;
   guy.rotation.set(0,p.room===3?(p.slot%2?-.5:.5)*Math.PI:p.aboard?Math.PI:0,p.room===7?Math.PI:0);
   present.add(p.id);
  }
  for(const [id,guy] of this.people)if(!present.has(id)){guy.removeFromParent();this.people.delete(id);}
 }
 targetPoint(aim){
  const u=this.packet.ui,boat=this.fleet.get(u.locked);
  const exact=point(aim?u.aimPoint:u.point);
  if(boat)exact.sub(point(boat.s.p)).add(boat.root.position);
  return exact;
 }
 observe(dt,tracking){
  const camera=this.camera,h=this.hand,ui=this.packet.ui,r=this.fleet.get(this.s.id).root;
  const parked=!!ui.sightNote;
  const change=this.wasParked!==parked||this.lastRoom!==h.room||this.lastTrack!==tracking||this.lastVessel!==this.s.id||this.lastSlot!==h.slot;
  if(change){this.wasParked=parked;this.lastRoom=h.room;this.lastVessel=this.s.id;this.lastSlot=h.slot;this.lastTrack=tracking;this.post.step=0;}
  const outside=h.room===7||h.room===2||h.room===6,walk=outside||this.cabin.visible||this.market.visible;
  let up=v(0,1,0).applyQuaternion(r.quaternion),forward=v(0,0,1).applyQuaternion(r.quaternion),east=v(1,0,0).applyQuaternion(r.quaternion);
  let at=r.position.clone().addScaledVector(up,this.s.design===2?3.9:6.1);
  let eye=at.clone(),fov=51;
  if(walk){
   const place=this.cabin.visible?this.cabin:this.market.visible?this.market:r;
   let belly=h.room===7;up=v(0,belly?-1:1,0).applyQuaternion(place.quaternion);forward=v(0,0,1).applyQuaternion(place.quaternion);
   let me=this.people.get(h.id)?.position.clone()??v(-h.x,outside?2:0,h.z);at=me.applyQuaternion(place.quaternion).add(place.position).addScaledVector(up,1).addScaledVector(forward,1.15);
   const follow=outside&&!belly?T.MathUtils.clamp(h.z+8.8,1.4,7.25):7.25;
   eye=at.clone().addScaledVector(up,outside?11.3:8.5).addScaledVector(forward,-follow);fov=56;
  }else if(h.room===3||h.room===4||tracking){
   const aim=this.targetPoint(h.room===3||h.room===4),d=aim.clone().sub(at).normalize();
   if(h.room===3||h.room===4){
    const sight=point(ui.mount).applyQuaternion(r.quaternion).add(r.position);
    if(parked)aim.copy(sight).addScaledVector(point(ui.watchAxis).applyQuaternion(r.quaternion),100);
    eye=sight.clone().addScaledVector(aim.clone().sub(sight).normalize(),2.4);
    if(h.room===4)eye.addScaledVector(up,1.8);
    at=aim;fov=h.room===3?34:47;
   }else eye.addScaledVector(d,-this.zoom).addScaledVector(up,22).addScaledVector(v().crossVectors(up,d).normalize(),16);
  }else{
   const a=this.az*toRad,b=this.el*toRad;eye.addScaledVector(up,this.zoom*Math.sin(b)).addScaledVector(east,this.zoom*Math.cos(b)*Math.sin(a)).addScaledVector(forward,-this.zoom*Math.cos(b)*Math.cos(a));
  }
  let alpha=change?1:1-Math.exp(-dt*19);camera.position.lerp(eye,alpha);this.pose.setFromRotationMatrix(this.look.lookAt(eye,at,up));camera.quaternion.slerp(this.pose,alpha);
  camera.fov+=(fov-camera.fov)*alpha;camera.updateProjectionMatrix();camera.updateMatrixWorld();
 }
 draw(dt,tracking,trim){
  if(!this.packet)return;let w=this.packet.world,h=this.hand,s=this.s;this.r.info.reset();
  const special=h.room===2||h.room===6;
  const current=this.fleet.get(s.id),root=current.root,eye=this.lastVessel===s.id&&this.lastRoom===h.room?this.camera.position:null;
  for(const [id,t] of this.fleet){
   const local=id===s.id,hidden=this.market.visible||local&&(this.cabin.visible||h.room===3||h.room===4);
   t.frame(w,dt,hidden,local&&special,local,local?0:t.next.distanceTo(current.next),eye);
  }
  this.cabin.position.copy(root.position);this.cabin.quaternion.copy(root.quaternion);
  this.weather.visible=special&&s.mode!==3&&s.mode!==4;
  if(this.weather.visible){this.weather.position.copy(root.position);this.weather.quaternion.copy(root.quaternion);}
  for(const guy of this.people.values())guy.position.lerp(guy.userData.goal,1-Math.exp(-dt*22));
  this.fencing.draw(w,s,h,this.people,dt);
  this.observe(dt,tracking);const interior=this.market.visible||this.cabin.visible;
  this.system.frame(this.packet,s,this.market.visible?this.market.position:root.position,this.camera,interior);
  this.slipstream.draw(w,s,h,dt);this.grapnels.draw(w,s,h,dt);
  this.berth.draw(w,s,h,dt);this.cutter.draw(w,s,h,dt);
  this.fx.draw(dt);this.breach.draw(w,s,h,dt);this.field.draw(w,s,h,dt);
  this.salvos.draw(w,s,h,dt);this.wreckage.draw(w,s,h,dt);
  this.post.draw(this.scene,this.camera,dt);
  this.scopePaint(w,s,h,trim,root);this.canvas.dataset.calls=this.r.info.render.calls;this.canvas.dataset.tris=this.r.info.render.triangles;this.canvas.dataset.craft=this.fleet.size;
 }
 scopePaint(w,s,h,trim,root){
  const ctx=this.ctx,width=innerWidth,height=innerHeight,u=this.packet.ui,c=this.camera;
  ctx.clearRect(0,0,width,height);if(this.scope.hidden)return;
  const visible=p=>{const ndc=p.clone().project(c);return {x:width*(ndc.x+1)/2,y:height*(1-ndc.y)/2,open:ndc.z>-1&&ndc.z<1&&Math.abs(ndc.x)<.94&&Math.abs(ndc.y)<.86};};
  const tag=(pos,label,tint,r=11)=>{const a=visible(pos);if(!a.open)return;
   ctx.save();ctx.translate(a.x,a.y);ctx.strokeStyle=tint;ctx.lineWidth=1.4;ctx.shadowColor='black';ctx.shadowBlur=4;
   ctx.beginPath();ctx.moveTo(0,-r);ctx.lineTo(r,0);ctx.lineTo(0,r);ctx.lineTo(-r,0);ctx.closePath();ctx.stroke();
   ctx.textAlign='center';ctx.font='12px Plex,monospace';ctx.fillStyle='#041221de';let z=ctx.measureText(label).width;ctx.fillRect(-z/2-6,-r-24,z+12,19);ctx.fillStyle=tint;ctx.fillText(label,0,-r-10);ctx.restore();};
  if(this.market.visible)return;
  if(h.room===0||h.room===6||h.room===2||h.room===7){
   for(const [id,guy] of this.people){if(id===h.id)continue;let p=w.people.find(p=>p.id===id);if(p){
    const party=w.ships.find(ship=>ship.id===p.ship),other=p.ship===h.ship?p.rebel!==h.rebel:(party?.leader||p.ship)!==(this.home.leader||h.ship);
    const chosen=id===u.foe,up=v(0,h.room===7?-1:1,0).applyQuaternion(root.quaternion);
    tag(guy.getWorldPosition(v()).addScaledVector(up,2.12),(chosen?'› ':'')+p.name+'  '+Math.ceil(p.hp),other?chosen?'#ffce81':'#ff8469':'#8af3ea',chosen?7:3);
   }}
   if(!h.aboard)for(const b of w.holes){
    const mark=this.fx.scars.get(b.id);if(!mark||!mark.visible||b.ship!==s.id)continue;
    const label=b.done?'FILLING  '+Math.ceil((b.done-w.frame)/30)+' s':b.worker?'ENGAGING':b.open?'LEAK':b.zone>4?'TORN SAIL':b.zone===4?'DRIVE':'OUTER SKIN';
    tag(mark.getWorldPosition(v()).addScaledVector(v(0,1,0).applyQuaternion(root.quaternion),h.room===7?-.6:1.18),label,b.worker||b.done?'#81ffed':'#ffad78',5);
   }return;
  }
  if(u.sightNote){
   ctx.save();ctx.font='13px Plex,monospace';ctx.textAlign='center';
   const note=u.sightNote.toUpperCase(),span=ctx.measureText(note).width+30;
   ctx.fillStyle='#041221e8';ctx.fillRect((width-span)/2,height/2-17,span,34);
   ctx.fillStyle='#ffd893';ctx.fillRect((width-span)/2,height/2-17,2,34);
   ctx.fillText(note,width/2,height/2+4);ctx.restore();return;
  }
  const t=w.ships.find(s=>s.id===u.locked),gun=h.room===3||h.room===4,goal=this.targetPoint(gun);
  const a=visible(goal),col=u.friendly?'#8af3ea':t?'#ff947a':'#ffce81';
  if(a.open){if(!gun)tag(goal,Math.round(u.distance)+' m',col,14);}else{
   const angle=u.bearing>0?1:-1;let x=angle>0?width-34:34,y=height*.46;ctx.fillStyle=col;ctx.beginPath();ctx.moveTo(x,y);ctx.lineTo(x-angle*12,y-8);ctx.lineTo(x-angle*12,y+8);ctx.closePath();ctx.fill();
  }
  if(h.room===3||h.room===4||trim.x||trim.y){
   let trimScale=.11*height/Math.tan(c.fov*toRad*.5);let x=(a.open?a.x:width/2)+trim.x*trimScale,y=(a.open?a.y:height/2)-trim.y*trimScale;
   if(gun){
    ctx.save();ctx.font='12px Plex,monospace';ctx.textAlign='center';const tag=u.zoneName.toUpperCase()+'  /  '+Math.round(u.distance)+' M',span=ctx.measureText(tag).width;
    ctx.fillStyle='#030c1cd6';ctx.fillRect(x-span/2-8,y-62,span+16,20);ctx.fillStyle='#baffed';ctx.fillText(tag,x,y-48);ctx.restore();
   }
   ctx.strokeStyle='#8dffef';ctx.lineWidth=1.4;ctx.beginPath();ctx.arc(x,y,21,0,Math.PI*2);for(let i=0;i<4;i++){let angle=i*Math.PI/2;ctx.moveTo(x+Math.cos(angle)*12,y+Math.sin(angle)*12);ctx.lineTo(x+Math.cos(angle)*34,y+Math.sin(angle)*34);}ctx.stroke();
  }
 }
}
