import * as T from 'three';
import {Shipyard,point} from '../../Playtest/src/assets.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Slipstream} from '../../Playtest/src/slipstream.js';

const width=1440,height=810;

// Render Flight's real Lean scene once. Retain the depth buffer and draw only
// the isolated dust over it, so the A/B cannot include the ship's animations.
window.study=async (row,probeOnly=false)=>{
 const {w,eye,at}=row,s=w.ships[0],h=w.people[0];
 const canvas=document.querySelector('canvas');
 const renderer=new T.WebGLRenderer({canvas,antialias:true,preserveDrawingBuffer:true});
 renderer.setSize(probeOnly?480:width,probeOnly?270:height);renderer.toneMapping=T.ACESFilmicToneMapping;
 renderer.toneMappingExposure=1.02;renderer.outputColorSpace=T.SRGBColorSpace;
 const gl=renderer.getContext(),camera=new T.PerspectiveCamera(51,width/height,.14,12000);
 camera.position.copy(point(eye));camera.up.copy(point(s.p)).normalize();camera.lookAt(point(at));camera.updateMatrixWorld();
 const dustScene=new T.Scene(),dust=new Slipstream(dustScene);
 dust.draw(w,s,h,0);
 const report={webgl:gl.getParameter(gl.VERSION),design:s.design,frame:w.frame,wind:row.wind};
 if(probeOnly){
  const debug=gl.getExtension('WEBGL_debug_renderer_info');
  report.renderer=debug&&gl.getParameter(debug.UNMASKED_RENDERER_WEBGL);
  if(!/SwiftShader/i.test(report.renderer))throw Error('Expected a CPU renderer');
  renderer.render(dustScene,camera);
  const {calls,triangles}=renderer.info.render;
  Object.assign(report,{calls,triangles,probePeak:probeGlint(dustScene,dust,renderer,camera),error:gl.getError()});
  dust.dispose();renderer.dispose();return {report};
 }
 const pixels=()=>{const a=new Uint8Array(width*height*4);gl.readPixels(0,0,width,height,gl.RGBA,gl.UNSIGNED_BYTE,a);return a;};
 const yard=new Shipyard(renderer);await yard.load(()=>{});
 const scene=new T.Scene(),sky=new Orrery(scene,yard),boat=new Vessel(scene,yard,s);
 boat.frame(w,0,false,false,true);sky.configure(0);sky.frame({world:w,ui:row},s,boat.root.position,camera,false);
 renderer.render(scene,camera);
 const before=pixels(),base=canvas.toDataURL(),sceneTriangles=renderer.info.render.triangles;
 renderer.autoClear=false;renderer.info.reset();renderer.render(dustScene,camera);
 const after=pixels(),image=canvas.toDataURL(),{calls,triangles}=renderer.info.render;
 let changed=0,center=0,peak=0,legible=0;
 for(let i=0;i<before.length;i+=4){
  const d=Math.max(Math.abs(before[i]-after[i]),Math.abs(before[i+1]-after[i+1]),Math.abs(before[i+2]-after[i+2]));
  if(!d)continue;
  changed++;peak=Math.max(peak,d);if(d>=12)legible++;
  const x=(i/4)%width-width/2,y=Math.floor(i/4/width)-height/2;
  if(x*x+y*y<70*70)center++;
 }
 Object.assign(report,{width,height,sceneTriangles,calls,triangles,changed,center,legible,peak,
  probePeak:probeGlint(dustScene,dust,renderer,camera),error:gl.getError()});
 dust.dispose();boat.dispose();renderer.dispose();return {report,base,image};
};

// The software fixture and the optional scene pass exercise exactly the same shader.
function probeGlint(dustScene,dust,renderer,camera){
 const gl=renderer.getContext();
 const geometry=dust.mesh.geometry,{uv,position}=geometry.attributes;
 let best=0,brightness=0;
 for(let i=0;i<position.count;i+=8){
  const a=(4*uv.getY(i+4)-.5)%2;
  if(a>brightness){brightness=a;best=i;}
 }
 geometry.setDrawRange(best/8*18,18);
 const head=new T.Vector3().fromBufferAttribute(position,best+4).add(dust.mesh.position);
 const right=dust.flow.clone(),axis=new T.Vector3(right.z,0,-right.x).normalize();
 // Keep the original projection scale. At 270 lines this ribbon is only one
 // pixel wide and the horizontal centreline falls between two sample rows.
 // Read a tiny native-scale tile, not a downsampled image of the entire frustum.
 const tw=128,th=32,data=new Uint8Array(tw*th*4);
 renderer.autoClear=true;renderer.setSize(tw,th);camera.up.crossVectors(right,axis).normalize();
 function probe(distance,offset){
  camera.position.copy(head).addScaledVector(axis,-distance).addScaledVector(right,-distance*offset);
  camera.lookAt(camera.position.clone().add(axis));camera.updateMatrixWorld();camera.clearViewOffset();
  const p=head.clone().project(camera);
  camera.setViewOffset(width,height,Math.round((1+p.x)*width/2)-tw/2,Math.round((1-p.y)*height/2)-th/2,tw,th);
  renderer.render(dustScene,camera);
  if(renderer.info.render.triangles!==6)throw Error('Glint culled during probe');
  gl.readPixels(0,0,tw,th,gl.RGBA,gl.UNSIGNED_BYTE,data);
  let signal=0;for(let i=0;i<data.length;i+=4)signal=Math.max(signal,data[i],data[i+1],data[i+2]);
  return signal;
 }
 return {open:probe(65,.33),aim:probe(65,0),lens:probe(14,.33),aimFade:probe(65,.175),lensFade:probe(37,.33)};
}
