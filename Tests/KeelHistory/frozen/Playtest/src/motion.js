import * as T from 'three';

// One position-only pass for surfaces which moved since the last rendered frame.
// Static geometry uses the camera + depth reconstruction in Optics. There is no
// second lighting pass. Match the actual depth sample so that opaque occluders,
// alpha-tested holes and torn sail gaps never receive the motion behind them.
const vertexShader=`uniform mat4 priorClip;
#ifdef CLOTH
attribute vec3 priorPosition;
#else
#define priorPosition position
#endif
varying vec4 old;
void main(){
 old=priorClip*vec4(priorPosition,1.);
 gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);
}`;
const fragmentShader=`uniform sampler2D zbuffer;
uniform vec2 px,jitter;
varying vec4 old;
void main(){
 vec2 coord=gl_FragCoord.xy*px;
 if(abs(texture2D(zbuffer,coord).r-gl_FragCoord.z)>0.00000024)discard;
 if(old.w<=0.){gl_FragColor=vec4(0.,0.,0.,-1.);return;}
 vec2 prev=.5*(old.xy/old.w+1.);
 gl_FragColor=vec4(coord-prev-jitter,min(65000.,old.w),1.);
}`;
function upload(renderer,scene,camera,geometry,material){
 material.uniforms.priorClip.value=this.prior;
 material.uniformsNeedUpdate=true;
}
const solid=mat=>mat.visible&&mat.depthWrite&&!mat.transparent&&!mat.wireframe;
// Twelve ships, at most eight panels each. Even twelve of the densest rig
// fit in 2 MiB of previous positions (one CPU copy and at most one VBO).
const maxPanels=12*8,maxBytes=2*1024*1024;
export class Motion {
 constructor(px,jitter){
  this.previous=new WeakMap();this.pass=new T.Scene();this.blank=new T.BufferGeometry();
  this.panels=new Map();this.bytes=0;
  const pass={vertexShader,fragmentShader,depthWrite:false,depthTest:false,side:T.DoubleSide,
   uniforms:{priorClip:{value:new T.Matrix4()},px:{value:px},jitter:{value:jitter},zbuffer:{value:null}}};
  this.material=new T.ShaderMaterial(pass);
  this.cloth=new T.ShaderMaterial({...pass,defines:{CLOTH:1}});
  this.saved=new T.Color();this.epoch=0;this.visit=this.collect.bind(this);
 }
 deform(obj){
  // CanvasWind swaps in a private dynamic position buffer only at close range.
  const source=obj.geometry,p=source.attributes.position;
  if(p?.usage!==T.DynamicDrawUsage||p.itemSize!==3||p.isInterleavedBufferAttribute||!(p.array instanceof Float32Array))return null;
  let h=this.panels.get(obj);
  if(h&&(h.source!==source||h.position!==p||h.view.index!==source.index||h.indexVersion!==source.index?.version)){
   this.release(obj,h);h=null;
  }
  if(!h){
   if(this.panels.size>=maxPanels||this.bytes+p.array.byteLength>maxBytes)return null;
   const view=new T.BufferGeometry(),prior=p.clone();
   view.setIndex(source.index);view.setAttribute('position',p);view.setAttribute('priorPosition',prior);
   view.boundingSphere=source.boundingSphere;view.drawRange=source.drawRange;
   h={source,view,position:p,prior,version:p.version,indexVersion:source.index?.version};
   this.panels.set(obj,h);this.bytes+=prior.array.byteLength;
  }
  h.epoch=this.epoch;
  return h.version!==p.version?h.view:null;
 }
 release(obj,h){
  // Only priorPosition belongs to the pass. Three deletes all buffers still
  // attached at dispose time, including any borrowed from the colour mesh.
  h.view.setIndex(null);h.view.deleteAttribute('position');h.view.dispose();
  this.bytes-=h.prior.array.byteLength;this.panels.delete(obj);
 }
 advance(){
  for(const [obj,h] of this.panels){
   if(h.epoch!==this.epoch){this.release(obj,h);continue;}
   if(h.version===h.position.version)continue;
   // The draw must consume the old sample first. Held ticks need neither a
   // copy nor an upload; a cut or stall still seeds the next rendered frame.
   h.prior.array.set(h.position.array);h.prior.needsUpdate=true;h.version=h.position.version;
  }
 }
 collect(obj){
  if(!obj.isMesh||obj.isInstancedMesh||obj.isSkinnedMesh||!obj.layers.test(this.camera.layers))return;
  if(Array.isArray(obj.material)?!obj.material.every(solid):!solid(obj.material))return;
  let record=this.previous.get(obj);
  if(!record){record={matrix:new T.Matrix4(),epoch:-1};this.previous.set(obj,record);}
  const cloth=obj.name.startsWith('Curtain_')&&this.deform(obj);
  if(this.ready&&record.epoch===this.epoch-1&&(cloth||!record.matrix.equals(obj.matrixWorld))){
   let proxy=this.pass.children[this.used++];
   if(!proxy){
    proxy=new T.Mesh(this.blank,this.material);proxy.prior=new T.Matrix4();proxy.matrixAutoUpdate=false;
    proxy.onBeforeRender=upload;this.pass.add(proxy);
   }
   proxy.visible=true;proxy.geometry=cloth||obj.geometry;proxy.material=cloth?this.cloth:this.material;
   proxy.frustumCulled=obj.frustumCulled;
   proxy.matrix.copy(obj.matrixWorld);proxy.matrixWorldNeedsUpdate=true;proxy.prior.multiplyMatrices(this.transform,record.matrix);
  }
  record.matrix.copy(obj.matrixWorld);record.epoch=this.epoch;
 }
 draw(renderer,scene,camera,target,depth,previous,ready){
  this.used=0;this.epoch++;this.ready=ready;this.transform=previous;this.camera=camera;
  scene.traverseVisible(this.visit);
  const objects=this.pass.children;
  for(let i=this.used;i<objects.length&&objects[i].visible;i++){
   objects[i].visible=false;objects[i].geometry=this.blank;
  }
  this.material.uniforms.zbuffer.value=depth;
  const alpha=renderer.getClearAlpha();renderer.getClearColor(this.saved);
  renderer.setClearColor(0,0);renderer.setRenderTarget(target);
  try{renderer.render(this.pass,camera);}finally{renderer.setClearColor(this.saved,alpha);}
  if(this.panels.size)this.advance();
 }
 reset(){
  for(const [obj,h] of this.panels)this.release(obj,h);
  this.epoch++;this.pass.clear();this.previous=new WeakMap();this.material.uniforms.zbuffer.value=null;
 }
}
