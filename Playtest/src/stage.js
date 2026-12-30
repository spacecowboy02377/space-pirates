import * as T from 'three';
import {callsign} from './hud.js';
import {clampEye,clearEye,EARTH_RADIUS} from './globe-pose.js';
import {Shipyard,group,point,v} from './assets.js';
import {illuminate} from './firmament.js';
import {Orrery} from './orrery.js';
import {Placards} from './placards.js';
import {Manometer} from './manometer.js';
import {Stations} from './stations.js';
import {Vessel,Debris} from './ships.js';
import {Gallery} from './gallery.js';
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
// Fit a pair of standing bodies into clear HUD space. Translate the whole
// camera boom rather than turning it: W still means forward on a walking deck.
function duelFrame(at,eye,up,own,foe,panel,aspect){
 const f=at.clone().sub(eye).normalize(),x=v().crossVectors(f,up).normalize(),y=v().crossVectors(x,f);
 const unitY=2*Math.tan(28*toRad),unitX=unitY*aspect;
 const sx=panel?Math.min(.14,.22/aspect):0,sy=-.03,rx=panel?.17:.26,ry=.154;
 let depth=10.4;
 at.copy(own).lerp(foe,.5).addScaledVector(up,1.15);
 const delta=v();
 for(let i=0;i<4;i++){
  delta.copy(i<2?own:foe).addScaledVector(up,(i&1)*2.3).sub(at);
  const z=f.dot(delta);
  // Endpoints can be on very different depth planes. Fit feet and head on both.
  depth=Math.max(depth,Math.abs(x.dot(delta)/unitX+sx*z)/rx-z,Math.abs(y.dot(delta)/unitY+sy*z)/ry-z);
 }
 at.addScaledVector(x,sx*unitX*depth).addScaledVector(y,sy*unitY*depth);
 eye.copy(at).addScaledVector(f,-depth);
}
export class Ocean {
 constructor(canvas,scope,quality){
  this.gallery=new Gallery();
  this.canvas=canvas;this.scope=scope;this.ctx=scope.getContext('2d');this.scene=new T.Scene();this.camera=new T.PerspectiveCamera(51,1,.14,12000);
  this.r=new T.WebGLRenderer({canvas,antialias:true,powerPreference:'high-performance',alpha:false,preserveDrawingBuffer:false});
  this.r.toneMapping=T.ACESFilmicToneMapping;this.r.toneMappingExposure=1.02;this.r.outputColorSpace=T.SRGBColorSpace;
  this.r.shadowMap.type=T.PCFSoftShadowMap;this.r.info.autoReset=false;
  this.yard=new Shipyard(this.r);this.post=new Optics(this.r);this.people=new Map();this.fencing=new Fencing();this.fleet=new Map();this.ready=false;this.pose=new T.Quaternion();this.look=new T.Matrix4();
  this.quality(quality);this.bind();
 }
 async prepare(progress){
  if(this.ready)return;
  // A quick cancel/retry reuses the in-flight yard, never a second set of scene roots.
  return this.preparing??=this.prepareOnce(progress).finally(()=>{this.preparing=null;});
 }
 async prepareOnce(progress){
  await this.yard.load(progress,{lod:true});
  this.system=new Orrery(this.scene,this.yard);this.system.configure(this.level);this.fx=new Debris(this.scene,this.yard.interior('robot'));
  this.cabin=this.yard.interior();this.weather=this.yard.interior('deck');this.weather.visible=false;
  this.lanterns=this.cabin.children.filter(t=>t.isPointLight);
  this.stations=new Stations(this.cabin,this.weather);
  this.manometer=new Manometer(this.cabin);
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
   this.cabin.visible=false;this.weather.visible=true;await this.r.compileAsync(this.scene,this.camera);
  }finally{this.r.setRenderTarget(null);this.weather.visible=this.cabin.visible=false;boat.dispose();crew.removeFromParent();}
  this.ready=true;this.reset();
 }
 reset(){
  this.gallery.show();
  this.manometer?.reset();this.stations?.reset();this.fencing.reset();this.berth?.reset();this.cutter?.reset();this.breach?.reset();this.field?.reset();
  this.grapnels?.reset();this.salvos?.reset();this.wreckage?.reset();this.slipstream?.reset();
  if(this.packet){
   this.home=this.s=this.hand=null;this.market.visible=this.cabin.visible=false;
   // No next draw on the menu to release render items or the last bound attributes.
   this.r.renderLists.dispose();this.r.resetState();
  }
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
  // Three restores its renderer first. The GPU-only light probe needs a new bake.
  c.addEventListener('webglcontextrestored',()=>{
   if(!this.yard.ibl)return;
   // Context loss already reclaimed the previous target; deleting its old GL handles here is invalid.
   this.yard.ibl=illuminate(this.r,this.yard.sky);
   this.scene.environment=this.yard.ibl.texture;
  });
  c.onpointerdown=e=>{if(e.button!==2&&e.button!==0)return;this.drag=true;this.pointer=[e.clientX,e.clientY];c.setPointerCapture(e.pointerId);};
  c.onpointermove=e=>{if(!this.drag)return;this.az+=(e.clientX-this.pointer[0])*.26;this.el=T.MathUtils.clamp(this.el+(e.clientY-this.pointer[1])*.21,-53,78);this.pointer=[e.clientX,e.clientY];};
  c.onpointerup=c.onlostpointercapture=()=>this.drag=false;
  c.onwheel=e=>{e.preventDefault();if(this.packet?.ui?.tab)return;this.zoom=T.MathUtils.clamp(this.zoom+e.deltaY*.043,32,152);};
 }
 snapshot(packet,home,h){
  this.packet=packet;this.home=home;this.hand=h;const w=packet.world;
  const s=this.s=w.ships.find(x=>x.id===h.aboard)||home;
  this.stations?.draw(w,s,h,packet.ui);
  this.manometer?.draw(s,h);
  const origin=point(s.p),active=new Set();for(const a of w.ships){
   const metres=a.id===s.id?0:point(a.p).distanceTo(origin);
   if(metres>(this.level?1000:640))continue;
   active.add(a.id);let boat=this.fleet.get(a.id);
   if(!boat||boat.design!==a.design){boat?.dispose();boat=new Vessel(this.scene,this.yard,a,metres>290,this.wreckage.witness(a));this.fleet.set(a.id,boat);}
   else boat.snap(a);
  }
  for(const [i,t] of this.fleet)if(!active.has(i)){t.dispose();this.fleet.delete(i);}
  this.fx.sync(w,s,h,this.fleet,this.cabin);
  this.cabin.visible=h.room===0;this.market.visible=h.room===5;const inside=this.cabin.visible,market=this.market.visible;
  // Update pooled light sources only on a fresh interior packet. Local +X is reflected in Flight.
  if(inside&&this.lanterns)for(let i=0;i<this.lanterns.length;i++){
   const l=this.lanterns[i],cue=packet.ui.lamps?.[i];
   if(cue){l.color.setHex(cue.tint);l.intensity=cue.power;l.position.set(-cue.x,cue.y,cue.z);}
   else{l.color.setHex(0xffc382);l.intensity=55;l.position.set(0,4.7,-12+i*8);}
  }
  const r=this.fleet.get(s.id).root;
  if(market){this.market.position.copy(point(packet.ui.port).normalize().multiplyScalar(1390));this.market.rotation.x=-.05;}
  const parent=inside?this.cabin:market?this.market:r;const present=new Set();
  for(const p of w.people){
   if(p.hp<=0||s.mode===3||s.mode===4)continue;
   if(market?p.room!==5:(p.aboard||p.ship)!==s.id||p.room===5||inside!==(p.room===0||p.room===3))continue;
   if(!market&&!inside&&!packet.ui.defending&&(h.room===3||h.room===4))continue;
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
  if(boat)return aim?point(u.aimLocal).applyQuaternion(boat.root.quaternion).add(boat.root.position):boat.root.position.clone();
  return point(aim?u.aimPoint:u.point);
 }
 observe(dt,tracking){
  const camera=this.camera,h=this.hand,ui=this.packet.ui,r=this.fleet.get(this.s.id).root;
  const parked=!!ui.sightNote;
  const framed=!!ui.foe&&(ui.defending||h.room===2||h.room===6||this.cabin.visible)&&this.people.has(ui.foe)&&this.people.has(h.id);
  const inTray=framed&&!!ui.tab;
  const change=this.inTray!==inTray||this.wasDefending!==!!ui.defending||this.wasParked!==parked||this.lastRoom!==h.room||this.lastTrack!==tracking||this.lastVessel!==this.s.id||this.lastSlot!==h.slot;
  if(change||!tracking||h.room!==1||ui.defending)this.trackedHull=0;
  if(change){this.inTray=inTray;this.wasDefending=!!ui.defending;this.wasParked=parked;this.lastRoom=h.room;this.lastVessel=this.s.id;this.lastSlot=h.slot;this.lastTrack=tracking;this.post.step=0;}
  const outside=h.room===7||h.room===2||h.room===6,walk=outside||this.cabin.visible||this.market.visible;
  let up=v(0,1,0).applyQuaternion(r.quaternion),forward=v(0,0,1).applyQuaternion(r.quaternion),east=v(1,0,0).applyQuaternion(r.quaternion);
  let at=r.position.clone().addScaledVector(up,this.s.design===2?3.9:6.1);
  let eye=at.clone(),fov=51;
  if(ui.defending){
   // Same cross-deck framing as OrbitalStage; only visible crew participate in the camera bounds.
   const own=this.people.get(h.id)?.position??v(-h.x,2.1,h.z),foe=this.people.get(ui.foe)?.position??own;
   const span=own.distanceTo(foe);
   at=own.clone().lerp(foe,.5).applyQuaternion(r.quaternion).add(r.position).addScaledVector(up,1.05);
   eye=at.clone().addScaledVector(up,Math.max(8.2,4+span*.82)).addScaledVector(east,-6.4-span*.34).addScaledVector(forward,-2.8);
   fov=56;
  }else if(walk){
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
    if(h.room===4&&!parked&&ui.rollReady){
     const across=point(ui.rollRight).applyQuaternion(r.quaternion),axis=aim.clone().sub(eye);
     up=across.lengthSq()<.5?forward.multiplyScalar(axis.dot(up)>0?-1:1):v().crossVectors(across,axis).normalize();
    }else if(ui.verticalSight)up=forward.multiplyScalar(aim.clone().sub(eye).dot(up)>0?-1:1);
    at=aim;fov=h.room===3?34:47;
   }else{
    // Keep the last hull-relative bearing across an automatic fallback, not a world point we can sail past.
    const prior=this.trackedHull&&this.trackedHull!==ui.locked&&ui.targetChoice!==ui.locked;
    const old=prior&&this.packet.world.ships.find(s=>s.id===this.trackedHull);
    const held=prior&&(!old||old.mode===3||old.mode===4);
    if(held)d.copy(this.focusLocal).applyQuaternion(r.quaternion);
    else{
     if(this.trackedHull!==ui.locked)this.trackedHull=this.packet.world.ships?.some(s=>s.id===ui.locked)?ui.locked:0;
     (this.focusLocal??=v()).set(d.dot(east),d.dot(up),d.dot(forward));
     this.focusRoll=ui.rollReady?ui.rollRight:null;
    }
    // Unnormalised shoulder vanishes at the pole; scale it with the close boom.
    const side=v().crossVectors(up,d),scale=Math.min(1,this.zoom/96),rise=up.dot(d);
    eye.addScaledVector(d,-this.zoom-22*scale*rise).addScaledVector(up,22*scale).addScaledVector(side,16*scale);
    // Local X is reflected at the boundary, so reverse both native cross products.
    if(this.focusRoll){
     const across=point(this.focusRoll).applyQuaternion(r.quaternion);
     if(across.lengthSq()<.5)up=forward.multiplyScalar(rise>0?-1:1);
     else{
      const offset=v().crossVectors(across,up);
      across.multiplyScalar(this.zoom+22*scale*rise).addScaledVector(offset,16*scale);
      up=v().crossVectors(across,at.clone().sub(eye)).normalize();
     }
    }else if(side.lengthSq()<.0001)up=forward.multiplyScalar(rise>0?-1:1);
   }
  }else{
   const a=this.az*toRad,b=this.el*toRad;eye.addScaledVector(up,this.zoom*Math.sin(b)).addScaledVector(east,this.zoom*Math.cos(b)*Math.sin(a)).addScaledVector(forward,-this.zoom*Math.cos(b)*Math.cos(a));
  }
  if(framed){
   const place=this.cabin.visible?this.cabin:r;
   const body=id=>this.people.get(id).position.clone().applyQuaternion(place.quaternion).add(place.position);
   duelFrame(at,eye,up,body(h.id),body(ui.foe),inTray,camera.aspect);
  }
  clampEye(at,eye);
  let alpha=change?1:1-Math.exp(-dt*19);clearEye(camera.position.lerp(eye,alpha));this.pose.setFromRotationMatrix(this.look.lookAt(eye,at,up));camera.quaternion.slerp(this.pose,alpha);
  camera.fov+=(fov-camera.fov)*alpha;camera.updateProjectionMatrix();camera.updateMatrixWorld();
 }
 draw(dt,tracking,trim){
  if(!this.packet)return;let w=this.packet.world,h=this.hand,s=this.s;this.r.info.reset();
  const special=h.room===2||h.room===6||!!this.packet.ui.defending;
  const current=this.fleet.get(s.id),root=current.root,eye=this.lastVessel===s.id&&this.lastRoom===h.room?this.camera.position:null;
  for(const [id,t] of this.fleet){
   const local=id===s.id,hidden=this.market.visible||local&&!special&&(this.cabin.visible||h.room===3||h.room===4);
   t.frame(w,dt,hidden,local&&special,local,local?0:t.next.distanceTo(current.next),eye);
  }
  this.cabin.position.copy(root.position);this.cabin.quaternion.copy(root.quaternion);
  this.weather.visible=special&&s.mode!==3&&s.mode!==4;
  this.gallery.show(this.weather.visible?current.sections[2]:null,current.design);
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
  if(u.defending||h.room===0||h.room===6||h.room===2||h.room===7){
   if(h.hp<=0||s.mode===3||s.mode===4)return;
   const deck=this.placards??=new Placards();deck.begin(width,height);
   // Batch HUD reads. Never measure the drawing buffer: scope already has its DPR transform.
   for(const el of document.querySelectorAll('#hud > :not([hidden])')){
    const r=el.getBoundingClientRect();deck.avoid(r.left,r.top,r.width,r.height);
   }
   const project=p=>{p.project(c);return p.z>-1&&p.z<1?{x:(1+p.x)*width/2,y:(1-p.y)*height/2}:null;};
   const up=v(0,h.room===7?-1:1,0).applyQuaternion(root.quaternion);
   ctx.save();ctx.textAlign='center';ctx.textBaseline='middle';
   const font=rank=>rank===0?'14px Plex,monospace':'13px Plex,monospace';
   const add=(id,rank,head,feet,text,tint)=>{
    ctx.font=font(rank);deck.add(id,rank,head,feet,text,text?ctx.measureText(text).width:0,tint);
   };
   for(const p of w.people){
    const guy=this.people.get(p.id);if(!guy||p.hp<=0)continue;
    const pos=guy.getWorldPosition(v()),feet=project(pos.clone()),head=project(pos.addScaledVector(up,2.12));
    if(!feet||!head)continue;
    const party=w.ships.find(ship=>ship.id===p.ship),other=p.ship===h.ship?p.rebel!==h.rebel:(party?.leader||p.ship)!==(this.home.leader||h.ship);
    const chosen=p.id===u.foe;
    const text=p.id===h.id?null:(chosen?'› ':'')+callsign(p)+'  '+Math.ceil(p.hp)+' HP';
    add(p.id,chosen?0:other?2:5,head,feet,text,chosen?'#ffce81':other?'#ff8469':'#8af3ea');
   }
   if(!h.aboard)for(const b of w.holes){
    const mark=this.fx.scars.get(b.id);if(!mark||!mark.visible||b.ship!==s.id)continue;
    const pin=project(mark.getWorldPosition(v()).addScaledVector(up,h.room===7?.6:1.18));if(!pin)continue;
    const label=b.done?'FILLING  '+Math.ceil((b.done-w.frame)/30)+' s':b.worker?'ENGAGING':b.open?'LEAK':b.zone>4?'TORN SAIL':b.zone===4?'DRIVE':'OUTER SKIN';
    const working=b.worker||b.done;
    add(b.id,b.worker===h.id||b.id===h.walk?1:working?4:b.open?3:6,pin,null,label,working?'#81ffed':'#ffad78');
   }
   const ink='#041221f5';
   const fill=(x,y,w,h,tint)=>{ctx.fillStyle=tint;ctx.fillRect(x,y,w,h);};
   for(const {frame:f,box:b,stem:r,tint,text,rank,repair} of deck.layout()){
    const tick=(x,y,w,h)=>{fill(x-1,y-1,w+2,h+2,ink);fill(x,y,w,h,tint);};
    if(rank===0)for(let pad=1;pad>=0;pad--)for(let i=0;i<4;i++){
     const x=f.x+((i&1)?f.width-8:0)-pad,y=f.y+((i&2)?f.height-8:0)-pad,col=pad?ink:tint;
     fill(x,y+((i&2)?6:0),8+2*pad,2+2*pad,col);fill(x+((i&1)?6:0),y,2+2*pad,8+2*pad,col);
    }
    if(!b)continue;
    tick(r.x,r.y,r.width,r.height);
    if(repair){tick(f.x,f.y,f.width,f.height);fill(f.x+2,f.y+2,f.width-4,f.height-4,ink);}
    fill(b.x,b.y,b.width,b.height,ink);fill(b.x,b.y,rank===0?3:2,b.height,tint);
    ctx.font=font(rank);ctx.fillStyle=tint;ctx.fillText(text,b.x+b.width/2+1,b.y+b.height/2);
   }
   const beacon=deck.beacon();
   if(beacon){
    const {x,y,below}=beacon;
    for(let pad=1;pad>=0;pad--)for(let i=0;i<4;i++){
     const top=i?2+2*i:1,height=i?2:3;
     fill(x+1+i*2-pad,y+(below?11-top-height:top)-pad,15-i*4+2*pad,height+2*pad,pad?ink:'#62fff4');
    }
    fill(x+5,y+(below?8:2),7,1,'#efffff');
   }
   ctx.restore();return;
  }
  if(u.sightNote){
   ctx.save();ctx.font='13px Plex,monospace';ctx.textAlign='center';
   const note=u.sightNote.toUpperCase(),span=ctx.measureText(note).width+30;
   ctx.fillStyle='#041221e8';ctx.fillRect((width-span)/2,height/2-17,span,34);
   ctx.fillStyle='#ffd893';ctx.fillRect((width-span)/2,height/2-17,2,34);
   ctx.fillText(note,width/2,height/2+4);ctx.restore();return;
  }
  const t=w.ships.find(s=>s.id===u.locked),gun=h.room===3||h.room===4,goal=this.targetPoint(gun);
  // Match World.Sight for the displayed eye and interpolated target, in reflected space.
  const ray=goal.clone().sub(c.position);
  const along=T.MathUtils.clamp(-c.position.dot(ray)/Math.max(.001,ray.lengthSq()),0,1);
  if(ray.multiplyScalar(along).add(c.position).lengthSq()<=(EARTH_RADIUS+2)**2)return;
  const a=visible(goal),col=u.friendly?'#8af3ea':t?'#ff947a':'#ffce81';
  if(a.open){if(!gun)tag(goal,Math.round(u.distance)+' m',col,14);}else{
   // Camera-plane direction before division also works behind the eye. Keep the
   // pointer inside the instrument rails. A dead-aft tie consistently turns right.
   const local=goal.clone().applyMatrix4(c.matrixWorldInverse),length=Math.hypot(local.x,local.y);
   const dx=length<.01?1:local.x/length,dy=length<.01?0:-local.y/length;
   const k=1/Math.max(Math.abs(dx)/(.23*width),Math.abs(dy)/(.19*height));
   const x=width/2+dx*k,y=height/2+dy*k;
   ctx.fillStyle=col;ctx.beginPath();ctx.moveTo(x,y);
   ctx.lineTo(x-13*dx+8*dy,y-13*dy-8*dx);ctx.lineTo(x-13*dx-8*dy,y-13*dy+8*dx);
   ctx.closePath();ctx.fill();return;
  }
  if(gun||t&&!u.friendly&&(trim.x||trim.y)){
   const trimScale=u.verticalSight?0:.11*height/Math.tan(c.fov*toRad*.5),x=a.x+trim.x*trimScale,y=a.y-trim.y*trimScale;
   if(gun){
    let warning=u.sightWarning;
    if(u.arcStop>0){
     const b=u.bore,r=u.trimRight,bx=b.x+r.x*trim.x,by=b.y+r.y*trim.x+trim.y,bz=b.z+r.z*trim.x;
     if(Math.sign(u.mount.x)*bx<u.arcStop*Math.hypot(bx,by,bz))warning='Arc blocked · adjust trim';
    }
    ctx.save();ctx.font='12px Plex,monospace';ctx.textAlign='center';
    const tag=(warning||(u.verticalSight?'Vertical · ':'')+u.zoneName).toUpperCase()+'  /  '+u.sightMetres.toUpperCase(),span=ctx.measureText(tag).width;
    const tx=T.MathUtils.clamp(warning?a.x:x,span/2+8,width-span/2-8),ty=T.MathUtils.clamp((warning?a.y:y)-48,16,height-10);
    ctx.fillStyle='#030c1cd6';ctx.fillRect(tx-span/2-8,ty-14,span+16,20);ctx.fillStyle=warning?'#ffd893':'#baffed';ctx.fillText(tag,tx,ty);ctx.restore();
    if(warning)return;
   }
   ctx.strokeStyle='#8dffef';ctx.lineWidth=1.4;ctx.beginPath();ctx.arc(x,y,21,0,Math.PI*2);for(let i=0;i<4;i++){let angle=i*Math.PI/2;ctx.moveTo(x+Math.cos(angle)*12,y+Math.sin(angle)*12);ctx.lineTo(x+Math.cos(angle)*34,y+Math.sin(angle)*34);}ctx.stroke();
  }
 }
}
