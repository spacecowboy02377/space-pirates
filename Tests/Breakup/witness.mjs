// Loaded only inside an offline Chromium context. Keep the actual Flight frame and main scene intact.
export function install(){
 const $=id=>document.getElementById(id), sky=()=>$('sky'), ocean=()=>globalThis.__fleetOcean;
 localStorage.setItem('sc-quality','0'); localStorage.setItem('sc-muted','1');
 let loop,wire,started=false,clock=1000,last,oldRoot,lastModel,previous,seed;
 const scans=new Set(),actors=new Set(),motors=new Set();
 const realNow=performance.now.bind(performance);
 window.__fleetFrame=cb=>loop=cb;
 window.__fleetSocket=class {
   constructor(){this.readyState=1;wire=this;queueMicrotask(()=>this.onopen());}
   send(body){const m=JSON.parse(body);if(m.op==='start')started=true;if(m.op==='stop')started=false;
    if(m.op==='press'&&m.key==='relaunch')window.relaunches++;}
 };
 window.enter=async()=>{
   $('launch').click();const start=realNow();
   while(!started){if(realNow()-start>90000)throw Error('Stage unavailable '+$('note').textContent);await new Promise(requestAnimationFrame);}
   const gl=ocean().r.getContext(),ext=gl.getExtension('WEBGL_debug_renderer_info');
   window.relaunches=0; last=oldRoot=lastModel=null;previous=new Map();seed=947;
   scans.clear();actors.clear();motors.clear();
   return {driver:gl.getParameter(ext?ext.UNMASKED_RENDERER_WEBGL:gl.RENDERER),lods:ocean().yard.lods.size};
 };
 window.leave=()=>{$('leave').click();};
 const below=(a,b)=>{for(;a;a=a.parent)if(a===b)return true;return false;};
 const pos=o=>o.getWorldPosition(o.position.clone());
 const xyz=v=>v.toArray().map(x=>+x.toFixed(5));
 function mark(o,p){const a=p.clone().project(o.camera);return [+(innerWidth*(1+a.x)*.5).toFixed(2),+(innerHeight*(1-a.y)*.5).toFixed(2),a.z> -1&&a.z<1&&Math.abs(a.x)<1&&Math.abs(a.y)<1];}
 function raw(o){
   const gl=o.r.getContext(),pixels=new Uint8Array(gl.drawingBufferWidth*gl.drawingBufferHeight*4);
   gl.readPixels(0,0,gl.drawingBufferWidth,gl.drawingBufferHeight,gl.RGBA,gl.UNSIGNED_BYTE,pixels);return pixels;
 }
 function diff(a,b){let count=0,x0=innerWidth,y0=innerHeight,x1=0,y1=0;
   for(let i=0;i<a.length;i+=4)if(Math.max(Math.abs(a[i]-b[i]),Math.abs(a[i+1]-b[i+1]),Math.abs(a[i+2]-b[i+2]))>=8){
     const x=i/4%innerWidth,y=innerHeight-1-Math.floor(i/4/innerWidth);count++;x0=Math.min(x0,x);y0=Math.min(y0,y);x1=Math.max(x1,x);y1=Math.max(y1,y);
   }
   return {count,box:count?[x0,y0,x1,y1]:null};
 }
 // The first 8 plates are each 19 quads up to 1.5 s. Average the 8 distinct vertices
 // of each folded painted surface, not the borrowed pool velocity or its emitter.
 function plates(o){
   const batch=o.wreckage.mesh,p=batch.geometry.attributes.position;
   if(batch.geometry.drawRange.count<8*19*6)return null;
   const center=o.camera.position.clone().setScalar(0),pt=center.clone();
   for(let i=0;i<8;i++)for(const j of [0,1,2,3,5,6,9,10])center.add(pt.fromBufferAttribute(p,76*i+j).applyMatrix4(batch.matrixWorld));
   return xyz(center.multiplyScalar(1/64));
 }
 // An actual vertex in the submitted section plus the origin of that section's transform.
 function section(o,part,drawn){
   const nodes=drawn.filter(m=>below(m,part)&&m.name!=='Ion wake'&&m.name!=='Trim pulse');
   if(!nodes.length)return null;
   const m=nodes.reduce((a,b)=>a.geometry.attributes.position.count>b.geometry.attributes.position.count?a:b);
   const p=m.geometry.attributes.position, vertex=pos(m).fromBufferAttribute(p,m.geometry.index?.getX(0)??0).applyMatrix4(m.matrixWorld);
   return {pivot:xyz(pos(part)),mesh:m.name,vertex:xyz(vertex),screen:mark(o,vertex)};
 }
 window.record=({name,view,tag,id,packet,first})=>{
   const o=ocean(),r=o.r,w=packet.world,s=w.ships.find(s=>s.id===id),h=packet.world.people.find(p=>p.id===packet.id);
   const pictures={},eye=view==='eye',tracked=view==='tracked';
   const d=last==null?3:w.frame-last; last=w.frame;
   clock+=1000*Math.max(1,d)/30;
   const original=Math.random;
   Math.random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
   Object.defineProperty(performance,'now',{value:()=>clock,configurable:true});
   wire.onmessage({data:JSON.stringify(packet)});
   if(first){
     Object.assign(o,{az:eye?107:117,el:12,zoom:eye?44:tracked?80:62});
     if(tracked)window.dispatchEvent(new KeyboardEvent('keydown',{code:'KeyY',bubbles:true}));
   }
   if(eye&&['tool','sail6','age3','age30','age120'].includes(tag))sky().dispatchEvent(new WheelEvent('wheel',{deltaY:4000}));
   if(eye&&['approach6','age15','age45','age135'].includes(tag))sky().dispatchEvent(new WheelEvent('wheel',{deltaY:-4000}));
   const drawn=new Set(),render=r.renderBufferDirect;
   r.renderBufferDirect=function(camera,scene,geo,mat,obj){
     const before=r.info.render.triangles;
     const result=render.apply(this,arguments);
     if(camera===o.camera&&scene===o.scene&&obj.isMesh&&r.info.render.triangles>before)drawn.add(obj);
     return result;
   };
   try { loop(clock); } finally {r.renderBufferDirect=render;Math.random=original;delete performance.now;}
   if(o.packet.world.frame!==w.frame||r.getContext().isContextLost())throw Error('Invalid main pass');
   const list=Array.from(drawn),boat=o.fleet.get(id),part=boat.sections,root=boat.root,world=pos(root);
   if(first)oldRoot=root;
   const changed=!!lastModel&&lastModel!==boat.model;
   const oldModelVisible=changed&&below(lastModel,o.scene);lastModel=boat.model;
   const count=branch=>branch?list.filter(m=>below(m,branch)).length:0;
   const cut=boat.damage.holes[0][0],bank=id+':'+boat.distant;
   if(cut.w>0)previous.set(bank,cut.clone());
   const priorCut=previous.get(bank);
   const orphans=(set,live)=>{const active=new Set(live);for(const a of active)set.add(a);return [...set].filter(a=>!active.has(a)&&below(a,o.scene)&&count(a)>0).length;};
   const stray={scars:orphans(scans,o.fx.scars.values()),people:orphans(actors,o.people.values()),jets:orphans(motors,boat.wake.jets.map(j=>j.mesh))};
   const holes=w.holes.filter(b=>b.ship===id),scars=[];
   for(const [hole,item] of o.fx.scars){
     const b=holes.find(b=>b.id===hole);if(!b)continue;
     const at=pos(item),q=boat.damage.anchor.get(hole),anchor=q?.clone().applyMatrix4(part[b.zone].matrixWorld);
     scars.push({hole,zone:b.zone,worker:b.worker,point:xyz(at),submitted:count(item),anchorError:anchor?at.distanceTo(anchor):null});
   }
   const crew=[];
   for(const [who,node] of o.people){
     const hand=w.people.find(p=>p.id===who),owner=hand.aboard||hand.ship;
     const parent=o.fleet.get(owner)?.root,at=pos(node),goal=parent?.localToWorld(at.clone().set(-hand.x,2.1,hand.z));
     crew.push({who,owner,point:xyz(at),screen:mark(o,at),error:goal?at.distanceTo(goal):null,attached:below(node,parent),submitted:count(node)});
   }
   const mech=boat.wake.jets.map(({mesh})=>({on:drawn.has(mesh),at:xyz(pos(mesh)),attached:below(mesh,boat.model)}));
   const wr=drawn.has(o.wreckage.mesh),age=o.wreckage.pool.find(b=>b.ship===id)?.age;
   const info={name,view,tag,id,frame:w.frame,mode:s.mode,air:s.air,hull:s.hull,velocity:s.v,room:h.room,aboard:h.aboard,stray,
     subject:xyz(world),screen:mark(o,world),range:world.distanceTo(o.camera.position),model:boat.distant?'lod':'full',far:boat.distant,
     changed,oldModelVisible,oldAttached:below(oldRoot,o.scene),oldDraws:count(oldRoot),subjectDraws:count(root),
     hulls:[...o.fleet].filter(([_,b])=>b.design===s.design&&count(b.root)>0).map(([k])=>k),
     panels:boat.canvasWind?.panels.length??0,cut:cut.toArray(),scars,scarMap:o.fx.scars.size,scarDraws:[...o.fx.scars.values()].reduce((n,m)=>n+count(m),0),
     breach:count(o.breach.mesh),crew,jets:mech.filter(m=>m.on).map(m=>m.at),looseJets:mech.filter(m=>!m.attached).length,
     grapple:count(o.grapnels.batch?.mesh),weather:count(o.weather),sparkCount:drawn.has(o.fx.sparks)?o.fx.sparks.count:0,
     sections:part.map(t=>section(o,t,list)),fragmentIds:o.wreckage.pool.filter(b=>b.ship).map(b=>b.ship),
     fragmentIndices:wr?o.wreckage.mesh.geometry.drawRange.count:0,plateCenter:wr&&age<=1.5?plates(o):null,
     camera:xyz(o.camera.position),look:xyz(o.camera.getWorldDirection(world.clone())),tracking:o.lastTrack,lock:packet.ui.locked,
     gunFocus:w.ships.find(x=>x.id===h.ship).focus,focus:document.activeElement?.id||document.activeElement?.textContent?.slice(0,22),
     rescue:!$('loss').hidden,canReturn:!$('loss').hidden&&!$('loss').querySelector('button').disabled,returnPress:window.relaunches};
   const save=()=>o.canvas.toDataURL('image/png');
   const selected=tracked?['approach18','lost','age9']:view==='away'?['boarded','lost']:eye?['boarded','approach15','lost','age9','age24','age39','returned']:['drive','disabled','drain','boarded','sail42','approach18','lost','age3','age30','age150','returned','again','expired'];
   if(selected.includes(tag))pictures['']=save();
   if((view==='home'&&name!=='late'&&['disabled','drain','lost','age30','sail42'].includes(tag))||(eye&&['age9','age24'].includes(tag))){
     // Matched same-camera/raster control. Only one tear uniform changes; simulation and pose are untouched.
     const active=cut.clone(),actual=raw(o);
     if(active.w>0)cut.w=0;else if(priorCut)cut.copy(priorCut);
     r.render(o.scene,o.camera);const control=raw(o);pictures['-cut-control']=save();
     cut.copy(active);r.render(o.scene,o.camera);
     info.cutControl=diff(actual,control);info.restored=diff(actual,raw(o));
     if(priorCut){const center=world.clone().set(priorCut.x,priorCut.y,priorCut.z).applyMatrix4(part[5].matrixWorld);info.cutWorld=xyz(center);info.cutPixel=mark(o,center);}
   }
   if(view==='home'&&['age3','age30','lost'].includes(tag)&&wr){
     const before=raw(o);o.wreckage.mesh.visible=false;r.render(o.scene,o.camera);
     info.platePixels=diff(before,raw(o));o.wreckage.mesh.visible=true;r.render(o.scene,o.camera);
   }
   return {...info,pictures};
 };
}
