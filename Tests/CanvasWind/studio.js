import * as T from 'three';
import {Shipyard,v} from '../../Playtest/src/assets.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Optics} from '../../Playtest/src/optics.js';
const canvas=document.querySelector('canvas'),r=new T.WebGLRenderer({canvas,antialias:true,alpha:false});
const scene=new T.Scene(),camera=new T.PerspectiveCamera(51,16/9,.14,12000);
r.setSize(1280,720);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
r.outputColorSpace=T.SRGBColorSpace;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const gl=r.getContext(),post=new Optics(r),yard=new Shipyard(r);
const packet={world:{frame:60,holes:[],nodes:[]},ui:{moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0}}};
const view={2:[[24,11,-4],[1,9.57,-1.2],28],5:[[24,15,-9],[4,13,-3.5],41],10:[[22,13,-10],[4,12,-3.8],43],24:[[23,11,-4],[1.8,10.45,-2.7],31]};
window.ready=yard.load(()=>{}).then(()=>{
 const sky=new Orrery(scene,yard);let boat,s,hit,w,mark,original;
 window.setup=trial=>{
  boat?.dispose();s=trial.ship;hit=trial.hit;w={frame:0,holes:[]};boat=new Vessel(scene,yard,s);
  mark=boat.model.getObjectByName(trial.mark);original=mark.geometry;post.step=0;
 };
 window.capture=({frame,torn=false,off=false,quality=0,wide=false,clip=false})=>{
  const [eye,at,fov]=wide?[[49,16,-30],[0,9.7,0],42]:view[s.design];
  camera.position.copy(boat.root.position).add(v(...eye));camera.lookAt(boat.root.position.clone().add(v(...at)));
  camera.fov=fov;camera.updateProjectionMatrix();camera.updateMatrixWorld();sky.configure(quality);r.shadowMap.enabled=!!quality;
  if(post.level!==quality)post.size(1280,720,quality);
  if(!clip)post.step=0;
  // Freeze the sky, camera and hull. Only the canvas clock and cut change.
  sky.frame(packet,s,boat.root.position,camera,false);
  w.frame=frame;w.holes=torn?[hit]:[];
  boat.frame(w,1/30,false,false,true,off?185:0);
  if((mark.geometry===original)!==!!off)throw Error('Wind hook missing');
  if(boat.sections[5].rotation.x!==0||boat.sections[6].rotation.x!==0)throw Error('Moving rigid sail assembly');
  r.info.reset();post.draw(scene,camera,1/30);
  const anchor=boat.damage.anchor.get(hit.id),atPixel=anchor&&boat.root.localToWorld(anchor.clone()).project(camera);
  if(torn&&!atPixel)throw Error('No damage anchor');
  return {url:clip?canvas.toDataURL('image/jpeg',.98):canvas.toDataURL(),calls:r.info.render.calls,triangles:r.info.render.triangles,
    error:gl.getError(),anchor:anchor?.toArray(),pixel:atPixel&&[Math.round((1+atPixel.x)*640),Math.round((1-atPixel.y)*360)]};
 };
 window.exercise=()=>{
  // At the wide shot all sheets are in view and already resident. Count only
  // live cloth arrays, excluding sky, wakes, velocity proxies and post passes.
  const moving=new Set(),fixed=new Set();let bytes=0,expected=0,calls=0;
  boat.model.traverse(m=>{
   if(!m.isMesh||!m.name.startsWith('Curtain_'))return;
   const g=m.geometry;
   for(const a of [g.attributes.position,g.attributes.normal]){moving.add(a.array);expected+=a.array.byteLength;}
   for(const a of [g.index,g.attributes.uv,g.attributes.tangent])if(a)fixed.add(a.array);
  });
  const sub=gl.bufferSubData,create=gl.bufferData;
  gl.bufferSubData=function(target,start,array,...range){
   if(fixed.has(array))throw Error('Static cloth stream uploaded');
   if(moving.has(array)){bytes+=(range[1]??array.length)*array.BYTES_PER_ELEMENT;calls++;}
   return sub.call(this,target,start,array,...range);
  };
  gl.bufferData=function(target,array,...args){
   if(moving.has(array)||fixed.has(array))throw Error('Reallocated cloth buffer');
   return create.call(this,target,array,...args);
  };
  const trace=[];
  try{
   w.frame+=3;w.holes=[hit];
   for(let i=0;i<12;i++){
    bytes=0;calls=0;boat.frame(w,1/60,false,false,true,0);post.draw(scene,camera,1/60);
    const draw=i===0||i===2||i===4;
    if(bytes!==(draw?expected:0)||calls!==(draw?moving.size:0))throw Error(`upload #${i}: ${bytes} B, ${calls} writes vs ${expected} B, ${moving.size} streams`);
    trace.push(bytes);
   }
   if(gl.getError()!==0)throw Error('WebGL sparse playback');
  }finally{gl.bufferSubData=sub;gl.bufferData=create;}
  const frame=(deck=false,metres=0)=>{w.frame++;boat.frame(w,1/30,false,deck,true,metres);};
  frame(true);if(boat.sections[5].visible||mark.geometry!==original)throw Error('Deck masking');
  frame(false,700);if(mark.geometry!==original)throw Error('Far clone');
  frame();if(mark.geometry===original)throw Error('Near restore');
  s.mode=3;s.wreck=24;frame();if(mark.geometry!==original||boat.sections[6].position.length()<1)throw Error('Split lost');
  boat.dispose();if(boat.root.parent)throw Error('Root leaked');boat=null;
  return {status:'pass',streams:moving.size,bytesPerPose:expected,bytesPerDraw:trace};
 };
 return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,models:Object.keys(yard.models),gpu:gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info')?.UNMASKED_RENDERER_WEBGL??gl.RENDERER)};
});
