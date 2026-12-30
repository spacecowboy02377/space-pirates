// Wakes-style offline Flight renderer. Captures are fixed optical studies, not a live player.
import * as T from 'three';
import {Shipyard,v} from '../../Playtest/src/assets.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Wreckage} from '../../Playtest/src/wreckage.js';
import {BreachFX} from '../../Playtest/src/breach-fx.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Optics} from '../../Playtest/src/optics.js';
import native from './trial-frame.json';
// Use the recorded managed vertex, UV and triangle streams, not a second JS
// reconstruction. Light, shell, camera and post stay in Flight for this diagnostic.
function transplant(boat,design){
 const data=new DataView(Uint8Array.from(atob(native[design]),x=>x.charCodeAt(0)).buffer);
 let cursor=0;
 const int=()=>{cursor+=4;return data.getInt32(cursor-4,true);},value=()=>{cursor+=4;return data.getFloat32(cursor-4,true);};
 for(const part of boat.sections.slice(0,3)){
  const g=part.getObjectByName('Riven').geometry,vertices=int(),indices=int();
  if(g.attributes.position.count!==vertices||g.index.count!==indices)throw Error('Recorded stream length');
  for(let i=0;i<vertices;i++){
   g.attributes.position.setXYZ(i,-value(),value(),value());g.attributes.uv.setXY(i,value(),value());
  }
  for(let i=0;i<indices;i+=3){const a=int(),b=int(),c=int();g.index.array.set([a,c,b],i);}
 }
 if(cursor!==data.byteLength)throw Error('Unconsumed managed mesh');
}
const canvas=document.querySelector('canvas'),r=new T.WebGLRenderer({canvas,antialias:true,alpha:false,preserveDrawingBuffer:true});
const camera=new T.PerspectiveCamera(51,16/9,.14,12000),scene=new T.Scene();
r.setSize(1440,810);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
r.outputColorSpace=T.SRGBColorSpace;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const gl=r.getContext(),post=new Optics(r),yard=new Shipyard(r),xyz=(x=0,y=0,z=0)=>({x,y,z});
// Compare outer coverage without post, glare, sky, accessories, or one section
// masking another. Independent clones of the true donor and live buffers.
function outline(boat){
 const w=1200,h=800,target=new T.WebGLRenderTarget(w,h),mask=new T.Scene(),flat=new T.MeshBasicMaterial({color:0xffffff,side:T.DoubleSide,toneMapped:false});
 const cam=new T.OrthographicCamera(-12,12,8,-8,.1,100),stats=[];
 const a=new Uint8Array(w*h*4),b=new Uint8Array(w*h*4),prior=r.getRenderTarget();
 const read=buffer=>{r.setRenderTarget(target);r.render(mask,cam);r.readRenderTargetPixels(target,0,0,w,h,buffer);};
 mask.background=new T.Color(0);
 for(const [i,{iron,clean,back,ribs}] of boat.riven.owned.entries()){
  mask.clear();const part=iron.parent,center=v(0,-1,[13.5,0,-13.5][i]);
  const plate=new T.Mesh(clean,flat),tear=new T.Mesh(ribs.geometry,flat);
  mask.add(plate,tear,new T.Mesh(part.getObjectByName(part.name+'_shell').geometry,flat));
  for(const view of [[1,0,0],[0,1,0],[0,0,1],[1,.1,1],[1,.1,-1],[1,-.4,.4],[1,-.4,-.4],[.3,1,1],[.3,1,-1]]){
   cam.up.set(0,1,0);if(view[1]===1&&view[0]===0)cam.up.set(0,0,1);
   cam.position.copy(center).addScaledVector(v(...view).normalize(),40);cam.lookAt(center);
   plate.geometry=clean;tear.visible=false;read(a);plate.geometry=back;tear.visible=true;read(b);
   let gained=0,lost=0,pixels=0,rows=0;
   for(let y=0;y<h;y++){
    let l=w,r=-1,u=w,t=-1;
    for(let x=0;x<w;x++){
     const j=(y*w+x)*4;
     if(a[j]){pixels++;l=Math.min(l,x);r=x;if(!b[j])lost++;}
     if(b[j]){u=Math.min(u,x);t=x;if(!a[j])gained++;}
    }
    if(l!==u||r!==t)rows++;
   }
   stats.push({part:part.name,view,pixels,gained,lost,rows});
  }
 }
 r.setRenderTarget(prior);target.dispose();flat.dispose();return stats;
}
window.ready=yard.load(()=>{}).then(()=>{
 const sky=new Orrery(scene,yard),wr=new Wreckage(scene),fx=new Debris(scene,yard.interior('robot')),bleed=new BreachFX(scene);
 bleed.bind(fx.scars,null);sky.configure(1);r.shadowMap.enabled=true;post.size(1440,810,1);
 let boat;
 window.study=({design,hit,view,pose})=>{
  const masks=view==='masks';if(masks)view='quarter';
  boat?.dispose();wr.reset();fx.reset();bleed.reset();
  const split=['quarter','wide','broad','bow','stern','front','rear','rake','drift','break'].includes(view);
  const age=view==='break'?1.8:7;
  const s={id:41,design,mode:split?3:0,docked:false,wreck:split?30-age:0,pressure:100,p:xyz(0,1300,0),v:xyz(),f:xyz(0,0,1),throttle:0,yaw:0,pitch:0};
  const b={ship:s.id,id:812,skin:true,zone:1,loss:hit.loss,at:xyz(...hit.at),outlet:xyz(...hit.outlet),open:view!=='seal',inside:view==='seal'};
  const world={frame:split?120+Math.round(age*30):105,holes:split||view==='clean'?[]:[b],events:[],nodes:[],ships:[s]},h={room:1};
  const packet={world,ui:{moon:xyz(0,0,6200),port:xyz(0,-1300,0)}};
  boat=new Vessel(scene,yard,s,false,wr.witness(s));
  if(view==='break'){
   // Sample the event at release so Wreckage can age its real plates. Do not
   // seed Debris's random flash: we need identical backgrounds on both takes.
   const hit={...s,wreck:30};
   wr.draw({...world,ships:[hit],frame:120,events:[{id:1,kind:'explosion',ship:s.id,frame:120,at:s.p}]},hit,h,0);
  }
  fx.sync(world,s,h,new Map([[s.id,boat]]),null);boat.frame(world,0,false,false,false,45);fx.draw(0);wr.draw(world,s,h,0);bleed.draw(world,s,h,1/30);
  if(pose)pose.forEach(({p,q},i)=>{const o=boat.sections[i];o.position.set(-p[0],p[1],p[2]);o.quaternion.set(q[0],-q[1],-q[2],q[3]);});
  const recorded=!!(pose&&boat.sections[0].getObjectByName('Riven'));
  if(recorded)transplant(boat,design);
  const loc=boat.root.position,orientation=new T.Quaternion();let eye,aim,fov;
  const ends={bow:[0,7,-1],front:[1,7,1],rear:[1,-7,-1],stern:[2,-7,1],rake:[2,-7,1]};
  if(ends[view]){
   const [k,z,n]=ends[view],part=boat.sections[k];orientation.copy(part.quaternion);
   aim=v(0,-.85,z).applyQuaternion(orientation).add(part.position);
   const angle=view==='rake'?[15,1.8,6*n]:[7.5,2.1,14*n];
   eye=v(...angle).applyQuaternion(orientation).add(aim);fov=36;
  }else if(split){
   const high=9;
   [eye,aim,fov]=view==='wide'?[v(84,17,-52),v(4,5,4),35]:view==='broad'?[v(62,3,9),v(4,-4,4),41]:[v(47,high,-31),v(4,-5,2),39];
  }else{
   aim=v(-b.at.x,b.at.y,b.at.z);eye=aim.clone().add(v(12,2.2,-6));fov=33;
  }
  camera.position.copy(eye).add(loc);camera.up.set(0,1,0).applyQuaternion(orientation);camera.lookAt(aim.clone().add(loc));camera.fov=fov;camera.updateProjectionMatrix();camera.updateMatrixWorld();
  sky.frame(packet,s,loc,camera,false);post.step=0;
  for(let i=0;i<2;i++){
   if(i&&view==='drift'){s.wreck-=1/30;world.frame++;boat.frame(world,1/30,false,false,false,45);}
   r.info.reset();post.draw(scene,camera,view==='drift'?1/30:1/60);
  }
  if(view==='break'&&!wr.count)throw Error('Missing release plates');
  const image=canvas.toDataURL('image/png');
  let geometry=0,submits=0,insert=0;
  boat.model.traverseVisible(o=>{if(o.isMesh){const tris=(o.geometry.index?.count??o.geometry.attributes.position.count)/3;geometry+=tris;submits+=Array.isArray(o.material)?o.geometry.groups.length:1;if(o.name==='Riven')insert+=tris;}});
  const drawn={triangles:r.info.render.triangles,calls:r.info.render.calls};
  const coverage=masks?outline(boat):undefined;
  return {image,error:gl.getError(),drawn,coverage,velocity:post.flow.used,looseQuads:wr.count/4,geometry,submits,insert,recorded,eye:eye.toArray(),aim:aim.toArray(),fov};
 };
 return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,renderer:gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL),dimensions:[canvas.width,canvas.height]};
});
