import * as T from 'three';
import {Vessel} from '../../Playtest/src/ships.js';
import {Shipyard,point} from '../../Playtest/src/assets.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import fleet from '../../Art/Anchors/fleet.json' with {type:'json'};

const N=256;
function check(ok,why){if(!ok)throw Error(why);}
function sample(frames,offset=0){
 const k=((N/2+offset)*N+N/2+offset)*4;
 return frames.map(f=>({alpha:f.color[k+3],packed:[...f.map.slice(k,k+4)],receiver:f.light[k]}));
}
function plate(frames,title){
 const canvas=document.createElement('canvas');canvas.width=3*N+136;canvas.height=3*N+84;
 const c=canvas.getContext('2d');c.fillStyle='#0d1623';c.fillRect(0,0,canvas.width,canvas.height);
 c.font='bold 18px sans-serif';c.fillStyle='#edf5ff';c.fillText(title,16,29);
 c.font='15px monospace';c.fillStyle='#a9cfe8';
 for(const [i,tag] of ['Intact','Hit','Repaired'].entries())c.fillText(tag,124+i*N,60);
 for(const [j,tag] of ['Cloth','Map mask','Receiver'].entries()){
  c.fillText(tag,16,72+j*N+N/2);
  for(const [i,frame] of frames.entries()){
   const raw=[frame.color,frame.map,frame.light][j],image=c.createImageData(N,N);
   for(let y=0;y<N;y++)for(let x=0;x<N;x++){
    const p=((N-1-y)*N+x)*4,k=(y*N+x)*4;
    for(let h=0;h<3;h++)image.data[k+h]=j===1?(raw[p]===255?255:0):raw[p+h];
    image.data[k+3]=255;
   }
   c.putImageData(image,120+i*N,72+j*N);
  }
 }
 return canvas.toDataURL();
}
async function digest(bytes){return Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)),n=>n.toString(16).padStart(2,'0')).join('');}
async function score([before,hit,after]){
 let holes=0,blocked=0,excess=0,lit=0,restored=true,control=0;
 for(let p=0;p<hit.color.length;p+=4){
  const opaque=before.color[p+3]>0,casts=before.map[p]!==255;
  if(opaque!==casts)control++;
  if(opaque&&!hit.color[p+3]){
   holes++;if(hit.map[p]!==255)blocked++;if(hit.light[p]>128&&before.light[p]<128)lit++;
  }
  if(hit.color[p+3]&&hit.map[p]===255)excess++;
  for(let i=p;i<p+4;i++)if(before.color[i]!==after.color[i]||before.light[i]!==after.light[i]||before.map[i]!==after.map[i])restored=false;
 }
 const center=sample([before,hit,after]);
 const ok=control<=5&&holes>200&&blocked<=5&&excess<=5&&lit>holes*.96&&restored&&center[0].receiver<10&&center[1].receiver>220;
 const alpha=hit.color.filter((_,i)=>i%4===3);
 return {holes,blocked,excess,lit,control,restored,center,alphaHash:await digest(alpha),mapHash:await digest(hit.map),ok};
}
window.measure=async({trials,quick})=>{
 const r=new T.WebGLRenderer({alpha:true});r.setClearColor(0,0);r.shadowMap.enabled=true;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
 const gl=r.getContext(),ext=gl.getExtension('WEBGL_debug_renderer_info');
 const renderer=gl.getParameter(ext?ext.UNMASKED_RENDERER_WEBGL:gl.RENDERER);
 const yard=new Shipyard(r);await yard.load(()=>{},{lod:true});
 // Use Flight's actual key and PCFSoft. Isolate one real curtain to exclude other
 // blockers and align the light with its measured normal to see both silhouettes.
 const sky=new T.Scene(),system=new Orrery(sky,yard),sun=system.sun;
 const scene=new T.Scene();scene.add(sun,sun.target);scene.environment=sky.environment;
 const camera=sun.shadow.camera,full=camera.clone(),half=4;
 Object.assign(camera,{left:-half,right:half,top:half,bottom:-half});camera.updateProjectionMatrix();
 sun.shadow.mapSize.set(N,N);
 const receiver=new T.Mesh(new T.PlaneGeometry(32,32),new T.MeshLambertMaterial());
 receiver.receiveShadow=true;scene.add(receiver);
 const target=new T.WebGLRenderTarget(N,N,{colorSpace:T.SRGBColorSpace});r.setRenderTarget(target);
 function read(rt,x=0,y=0){const buf=new Uint8Array(4*N*N);r.readRenderTargetPixels(rt,x,y,N,N,buf);return buf;}
 const keys=new Set();let peak=0,submissions=0;
 const live=()=>r.info.programs.filter(p=>[...keys].some(k=>p.cacheKey.includes(k))).length;
 function capture(caster,view,focus,axis,x=0,y=0){
  r.shadowMap.autoUpdate=true;receiver.visible=false;r.info.reset();r.render(scene,view);
  const {calls,triangles}=r.info.render;submissions++;
  if(caster.customDepthMaterial)keys.add(caster.customDepthMaterial.customProgramCacheKey());
  peak=Math.max(peak,live());
  const color=read(target),map=read(sun.shadow.map,x,y);
  // Hold that exact shadow map. Put a white diffuse receiver behind the cloth,
  // then hide only the camera-side obstruction, not the shadow it just cast.
  r.shadowMap.autoUpdate=false;caster.visible=false;receiver.visible=true;
  receiver.position.copy(focus).addScaledVector(axis,-36);receiver.quaternion.copy(view.quaternion);
  r.render(scene,view);const light=read(target);check(!gl.getError(),'WebGL failure');
  caster.visible=true;receiver.visible=false;r.shadowMap.autoUpdate=true;
  return {color,map,light,calls,triangles};
 }
 function draw(boat,mark,at){
  const mesh=boat.model.getObjectByName(mark.mesh);check(mesh.castShadow,'inert curtain');
  boat.model.traverse(m=>{if(m.isMesh)m.visible=m===mesh;});
  const bank=boat.model.getObjectByName(mark.group),focus=at.clone().applyMatrix4(bank.matrixWorld);
  const axis=point({x:mark.direction[0],y:mark.direction[1],z:mark.direction[2]}).transformDirection(bank.matrixWorld);
  sun.target.position.copy(focus);sun.position.copy(focus).addScaledVector(axis,117);
  sun.updateMatrixWorld();sun.target.updateMatrixWorld();sun.shadow.updateMatrices(sun);
  const shot=capture(mesh,camera,focus,axis);
  check(shot.calls===2,'expected one color draw + one shadow draw');return shot;
 }
 const rows=[];let proof;
 for(const t of trials){
  const mark=fleet[String(t.design).padStart(2,'0')].sails.find(s=>s.mesh===t.name);
  const boat=new Vessel(scene,yard,t.ship);
  for(const far of quick?[false]:[false,true]){
   const tick=holes=>boat.frame({frame:t.frame,holes},0,false,false,false,far?320:30);
   tick([]);check(boat.distant===far,'wrong tier');
   const mesh=boat.model.getObjectByName(t.name),geo=mesh.geometry;
   const at=point(t.hit.at),before=draw(boat,mark,at);
   tick([t.hit]);check(boat.damage.anchor.has(t.hit.id),'missing contact');
   const hit=draw(boat,mark,at);tick([]);const after=draw(boat,mark,at);
   check(mesh.geometry===geo&&!boat.damage.anchor.size,'changed mesh or stale scar');
   const frames=[before,hit,after];
   rows.push({design:t.design,name:t.name,far,loss:t.hit.loss,...await score(frames)});
   if(!far&&t.name==='Curtain_PixelSkull')proof=plate(frames,`24   /   ${t.name}   ·   ${t.trial}   ·   camera, packed-depth mask and PCF receiver`);
  }
  boat.dispose();check(!live(),'retained a torn shadow program');
 }
 const split=[],hull=[];let hullProof;
 if(!quick){
  const t=trials.find(t=>t.name==='Curtain_PixelSkull'),mark=fleet['24'].sails.find(m=>m.mesh===t.name);
  const boat=new Vessel(scene,yard,t.ship);
  boat.frame({frame:t.frame,holes:[t.hit]},0,false,false,false,40);
  boat.snap({...t.ship,mode:3,wreck:26});
  for(const range of [40,320,40]){
   boat.frame({frame:t.frame+1,holes:[]},0,false,false,false,range);
   check(boat.damage.anchor.has(t.hit.id)&&boat.sections[t.hit.zone].position.length()>1,'lost witnessed cut');
   const hit=draw(boat,mark,point(t.hit.at));
   let wrong=0,holes=0;
   for(let i=0;i<hit.color.length;i+=4){if((!hit.color[i+3])!==(hit.map[i]===255))wrong++;if(!hit.color[i+3])holes++;}
   const center=hit.light[(N/2*N+N/2)*4];split.push({range,wrong,holes,center,ok:wrong<=5&&holes>200&&center>220});
  }
  boat.dispose();check(!live(),'split kept shadow program');

  // No mesh isolation, no redirected sun or reduced map. Read the contact crop
  // from a real High/Cinema shadow pass covering the entire 02 rig.
  camera.copy(full);
  const wing=trials.find(t=>t.name==='Curtain_WingForePort'),rig=new Vessel(scene,yard,wing.ship);
  for(const quality of [1,2]){
   const world={frame:wing.frame,holes:[],nodes:[]};
   const tick=holes=>{world.holes=holes;rig.frame(world,0,false,false,false,40);};tick([]);
   system.configure(quality);system.frame({world,ui:{moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0}}},wing.ship,rig.root.position,camera,false);
   sun.updateMatrixWorld();sun.target.updateMatrixWorld();sun.shadow.updateMatrices(sun);
   const size=sun.shadow.mapSize.x,axis=sun.position.clone().sub(sun.target.position).normalize();
   const focus=point(wing.hit.at).applyMatrix4(rig.sections[wing.hit.zone].matrixWorld),uv=focus.clone().project(camera);
   const x=Math.floor((1+uv.x)*size/2)-N/2,y=Math.floor((1+uv.y)*size/2)-N/2;
   const view=camera.clone();view.setViewOffset(size,size,x,size-y-N,N,N);
   const frames=[[],[wing.hit],[]].map(holes=>{tick(holes);return capture(rig.model,view,focus,axis,x,y);});
   const {holes,blocked,lit,restored,center,alphaHash,mapHash}=await score(frames);
   const calls=frames.map(f=>f.calls),triangles=frames.map(f=>f.triangles);
   // Real rigging crosses this impact's centre. It must remain a blocker.
   // Require full transmission in a separate open patch, 45 cm right and up.
   const offset=Math.round(.45*size/(camera.right-camera.left)),open=sample(frames,offset);
   const spar=center[1].alpha===255&&center[1].packed[0]!==255&&center[1].receiver<220;
   const through=open[0].receiver<10&&open[1].alpha===0&&open[1].packed.every(c=>c===255)&&open[1].receiver>220;
   const ok=spar&&through&&restored&&holes>200&&lit>=holes*.99&&blocked<=5&&new Set(calls).size===1&&new Set(triangles).size===1;
   hull.push({quality,size,holes,blocked,lit,restored,center,offset,open,spar,through,alphaHash,mapHash,calls,triangles,ok});
   if(quality===2)hullProof=plate(frames,'02   /   WingForePort   ·   complete rig   ·   Cinema   ·   256 px crop of 3072 px sun map');
  }
  rig.dispose();check(!live(),'full hull kept shadow program');
 }
 receiver.material.dispose();receiver.geometry.dispose();sun.shadow.dispose();target.dispose();yard.ibl.dispose();r.dispose();
 return {renderer,three:T.REVISION,rows,plate:proof,hullProof,hull,split,submissions,depthKeys:[...keys],peak};
};
