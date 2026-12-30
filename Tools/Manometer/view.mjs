// The WebGL pass uses the game's real walk camera, scene, crew, controls and optics.
// The second pass replays the C# mesh record and C# walk camera; it is NOT HDRP.
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {Readout,$} from '../../Playtest/src/hud.js';
const ui=new Readout(),g=new Ocean($('sky'),$('scope'),0),mirror=new T.Vector3(-1,1,1);
let replay,crewHeight;
const need=(ok,msg)=>{if(!ok)throw new Error(msg);};
window.prepare=async parts=>{
 $('menu').hidden=true;$('game').hidden=false;await g.prepare(()=>{});await document.fonts.ready;
 const gl=g.r.getContext(),ext=gl.getExtension('WEBGL_debug_renderer_info');
 const backend=gl.getParameter(ext.UNMASKED_RENDERER_WEBGL);
 replay=new T.Group();replay.position.fromArray(parts.pos);replay.quaternion.fromArray(parts.q);replay.scale.copy(mirror);
 const map=new T.DataTexture(Uint8Array.from(parts.rgba),10,1);map.needsUpdate=true;
 const mat=new T.MeshBasicMaterial({map});
 for(const m of parts.meshes){
  const geo=new T.BufferGeometry();geo.setAttribute('position',new T.Float32BufferAttribute(m.xyz,3));
  geo.setAttribute('uv',new T.Float32BufferAttribute(m.uv,2));geo.setIndex(m.index);
  replay.add(new T.Mesh(geo,mat));
 }
 g.cabin.add(replay);replay.visible=false;
 crewHeight=Math.max(...['Captain','Officer','Crew'].map(n=>new T.Box3().setFromObject(g.yard.models[n],true).max.y));
 const minY=new T.Box3().setFromObject(g.manometer.root,true).min.y;
 need(crewHeight>1.5&&minY>crewHeight+.5,'insufficient crown clearance');
 return {backend,crewHeight,dialBottom:minY,cabin:g.yard.cabin.length};
};
function walkCamera({eye,forward,up,fov}){
 const lens=new T.PerspectiveCamera(fov,g.camera.aspect,.1,12000),axis=a=>new T.Vector3(...a).multiply(mirror);
 lens.position.copy(g.cabin.localToWorld(axis(eye)));
 lens.up.copy(axis(up).applyQuaternion(g.cabin.quaternion));
 lens.lookAt(axis(forward).applyQuaternion(g.cabin.quaternion).add(lens.position));lens.updateMatrixWorld();return lens;
}
function measure(mount,lens){
 const w=g.canvas.width,h=g.canvas.height;
 const pixel=(x,y,z=0)=>{
  const v=mount.localToWorld(new T.Vector3(x,y,z)).project(lens);
  return [(1+v.x)*w*.5,(1-v.y)*h*.5];
 };
 const [x,y]=pixel(0,0),width=pixel(.5,0)[0]-pixel(-.5,0)[0],height=pixel(0,-.5)[1]-pixel(0,.5)[1];
 const tip=mount.children[1].localToWorld(new T.Vector3(0,.362,-.021)).project(lens);
 const [tx,ty]=[(1+tip.x)*w*.5,(1-tip.y)*h*.5];
 const bounds=new DOMRect((x-.5*width)*innerWidth/w,(y-.5*height)*innerHeight/h,width*innerWidth/w,height*innerHeight/h);
 const covered=Array.from(document.querySelectorAll('#hud > :not([hidden])')).filter(o=>{
  const b=o.getBoundingClientRect();return b.width&&b.height&&b.left<bounds.right&&b.right>bounds.left&&b.top<bounds.bottom&&b.bottom>bounds.top;
 }).map(o=>o.id);
 const data=g.ctx.getImageData(Math.floor(bounds.left),Math.floor(bounds.top),Math.ceil(bounds.width),Math.ceil(bounds.height)).data;
 const labels=data.some((c,i)=>i%4===3&&c>0);
 need(width>40&&height>40&&x>width&&x<w-width&&y>height*.5&&y<h-height,'face not in walk view');
 return {x,y,width,height,tx,ty,covered,labels};
}
const step=()=>g.draw(1/60,false,{x:0,y:0});
window.capture=async({packet:p,quality})=>{
 g.reset();need(!g.manometer.root.visible,'stale dial on reset');g.quality(quality);ui.reset();
 const hand=p.world.people.find(h=>h.id===p.id),home=p.world.ships.find(s=>s.id===hand.ship);
 g.snapshot(p,home,hand);ui.paint(p,home,hand,'',0,{x:0,y:0});await document.fonts.ready;
 const dial=g.manometer;need(Math.abs(g.s.pressure-(50-dial.needle.rotation.z*180/Math.PI/2.5))<.001,'occupied vessel');
 need(dial.root.visible&&dial.flag.visible===p.low,'stage draw hook');
 for(let i=0;i<(quality?5:1);i++)step();
 const images={Flight:g.canvas.toDataURL()},Flight=measure(dial.root,g.camera);
 const lens=walkCamera(p.camera);
 dial.root.visible=false;replay.visible=true;replay.children[1].quaternion.fromArray(p.needle);replay.children[2].visible=p.low;
 g.post.step=0;g.r.info.reset();for(let i=0;i<(quality?5:1);i++)g.post.draw(g.scene,lens,1/60);
 const UnityData=measure(replay,lens);images.UnityData=g.canvas.toDataURL();
 replay.visible=false;dial.root.visible=true;g.post.step=0;step();
 return {images,Flight,UnityData,quality:g.post.level,gl:g.r.getContext().getError(),crews:g.people.size,kpa:g.s.pressure,air:g.s.air,low:p.low};
};
// Crop the original walk framebuffer after submitting each actual packet. No
// replacement geometry, magnifying lens or interpolation of pressure values.
const crop=document.createElement('canvas');crop.width=248;crop.height=184;
const ink=crop.getContext('2d');
window.sample=p=>{
 const hand=p.world.people.find(h=>h.id===p.id),home=p.world.ships.find(s=>s.id===hand.ship);
 g.snapshot(p,home,hand);step();
 const dial=g.manometer,{x,y}=measure(dial.root,g.camera);
 need(dial.root.visible&&dial.flag.visible===(g.s.pressure<=28),'alarm during playback');
 need(Math.abs(g.s.pressure-(50-dial.needle.rotation.z*180/Math.PI/2.5))<.001,'hand during playback');
 ink.drawImage(g.canvas,Math.round(x)-124,Math.round(y)-59,248,184,0,0,248,184);
 return {png:crop.toDataURL(),frame:p.world.frame,kpa:g.s.pressure,low:dial.flag.visible};
};
window.release=()=>{
 const before={...g.r.info.memory},dial=g.manometer;
 const {calls,triangles}=g.r.info.render;
 dial.dispose();step();
 const result={calls:calls-g.r.info.render.calls,triangles:triangles-g.r.info.render.triangles,
  textures:before.textures-g.r.info.memory.textures,geometries:before.geometries-g.r.info.memory.geometries};
 need(result.calls===3&&result.triangles>0&&result.textures===1&&result.geometries===3,'release '+JSON.stringify(result));
 return result;
};
