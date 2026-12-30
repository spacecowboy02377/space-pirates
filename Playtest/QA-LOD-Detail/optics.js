import * as T from 'three';
import {Motion} from './motion.js';
// Accumulate in scene-linear light. Reproject previous samples with depth, reject disocclusions
// against a local colour box, then integrate a capped shutter and a quarter-resolution glow.
const vs=`varying vec2 vUv;
void main(){vUv=uv;gl_Position=vec4(position.xy,0.,1.);}`;
const temporal=`varying vec2 vUv;
uniform sampler2D current,history,zbuffer,velocity;
uniform vec2 px,jitter;
uniform mat4 previous,world;
uniform float hold,shutter;
void main(){
 vec3 center=texture2D(current,vUv).rgb;
 float depth=texture2D(zbuffer,vUv).x;
 vec4 pt=world*vec4(vUv*2.-1.,depth*2.-1.,1.);
 vec4 old=previous*pt;
 float linearZ=min(65000.,1./max(.000001,pt.w));
 vec4 flow=texture2D(velocity,vUv);
 vec2 prev=flow.a>.5?vUv-flow.xy-jitter:.5*(old.xy/max(.00001,old.w)+1.);
 vec2 motion=vUv-prev-jitter;
 float expected=flow.a>.5?flow.z:old.w*linearZ;
 vec4 sampleBefore=texture2D(history,clamp(prev,0.,1.));
 float valid=step(.0,min(prev.x,prev.y))*step(max(prev.x,prev.y),1.)*step(.001,expected)*step(-.5,flow.a);
 valid*=step(abs(expected-sampleBefore.a),.06+.024*expected);
 vec3 low=center,high=center;
 float occ=0.;
 for(int i=0;i<4;i++){
  vec2 o=i==0?vec2(0.,1.):i==1?vec2(-1.,0.):i==2?vec2(1.,0.):vec2(0.,-1.);
  vec3 tap=texture2D(current,vUv+o*px).rgb;low=min(low,tap);high=max(high,tap);
  float z=texture2D(zbuffer,vUv+o*px*3.5).x;
  float localZ=(depth-z)/max(.0001,1.-depth);
  occ+=smoothstep(.006,.041,localZ)*(1.-smoothstep(.09,.29,localZ));
 }
 vec3 back=clamp(sampleBefore.rgb,low,high);
 float error=length(center-back)/(1.+length(center));
 vec3 color=mix(center,back,valid*hold*clamp(.855-error*.28,.2,.855));
 float speed=length(motion/px);
 if(shutter>0. && speed>.85 && depth<.999997){
  vec2 stepUv=motion*min(shutter,10./speed);
  vec3 trail=vec3(0.);float count=0.;
  for(int j=0;j<4;j++){
   vec2 q=vUv+(float(j)/3.-.5)*stepUv;
   float z=texture2D(zbuffer,q).x;
   float w=1.-smoothstep(.07,.32,abs(depth-z)/max(.000001,1.-depth));
   trail+=texture2D(current,q).rgb*w;count+=w;
  }
  if(count>.1)color=mix(color,trail/count,min(.53,speed*.034));
 }
 color*=1.-occ*.035;
 gl_FragColor=vec4(max(vec3(0.),color),linearZ);
}`;
const glow=`varying vec2 vUv; uniform sampler2D tex;uniform vec2 px;
void main(){vec3 s=vec3(0.);for(int j=-1;j<=1;j++)for(int k=-1;k<=1;k++){
 vec3 c=texture2D(tex,vUv+vec2(float(k),float(j))*px).rgb;
 s+=min(vec3(7.),max(vec3(0.),c-.87));}
 gl_FragColor=vec4(s/9.,1.);
}`;
const resolve=`varying vec2 vUv;uniform sampler2D tex,halo;uniform vec2 px;
void main(){
 vec3 a=texture2D(tex,vUv).rgb;vec3 light=vec3(0.);
 for(int k=0;k<10;k++){float z=float(k)*2.39996;vec2 uv=vec2(cos(z),sin(z));light+=texture2D(halo,vUv+uv*px*(2.+float(k)*1.8)).rgb;}
 vec2 delta=vUv-.5;
 a=(a+light*.013+texture2D(halo,vUv).rgb*.08)*(1.-.43*dot(delta,delta));
 gl_FragColor=vec4(a,1.);
 #include <tonemapping_fragment>
 #include <colorspace_fragment>
}`;
const shader=(fs,uniforms)=>new T.ShaderMaterial({vertexShader:vs,fragmentShader:fs,depthTest:false,depthWrite:false,uniforms:Object.fromEntries(Object.entries(uniforms).map(([k,value])=>[k,{value}]))});
export class Optics {
 constructor(renderer){
  this.r=renderer;this.step=0;this.level=0;
  this.px=new T.Vector2();this.current=new T.Matrix4();this.previous=new T.Matrix4();this.inverse=new T.Matrix4();
  this.jitter=new T.Vector2();this.last=new T.Vector2();this.flow=new Motion(this.px,this.jitter);
  this.taa=shader(temporal,{current:null,history:null,zbuffer:null,velocity:null,jitter:this.jitter,px:this.px,previous:this.previous,world:this.inverse,hold:0,shutter:.35});
  this.glow=shader(glow,{tex:null,px:this.px});this.present=shader(resolve,{tex:null,halo:null,px:this.px});
  this.screen=new T.Scene();this.cam=new T.OrthographicCamera(-1,1,1,-1,0,1);this.tri=new T.Mesh(new T.PlaneGeometry(2,2),this.taa);this.tri.frustumCulled=false;this.screen.add(this.tri);
  this.hdr=renderer.extensions.has('EXT_color_buffer_float');
 }
 size(w,h,quality){
  this.level=this.hdr?quality:0;this.step=0;this.w=w;this.h=h;this.px.set(1/w,1/h);
  this.flow.reset();
  for(const t of [this.color,this.a,this.b,this.halo,this.velocity])t?.dispose();
  this.velocity=this.color=this.a=this.b=this.halo=null;
  if(!this.level)return;
  const make=(d=1,z=false)=>new T.WebGLRenderTarget(Math.max(1,Math.floor(w/d)),Math.max(1,Math.floor(h/d)),{type:T.HalfFloatType,depthBuffer:z,depthTexture:z?new T.DepthTexture(w,h,T.UnsignedIntType):null});
  this.color=make(1,true);this.a=make();this.b=make();this.halo=make(4);this.velocity=make();
  this.velocity.texture.minFilter=this.velocity.texture.magFilter=T.NearestFilter;
 }
 pass(target,mat){this.tri.material=mat;this.r.setRenderTarget(target);this.r.render(this.screen,this.cam);}
 draw(scene,camera,dt){
  if(!this.level){this.r.setRenderTarget(null);this.r.render(scene,camera);return;}
  const index=this.step%8,ox=[0,-.25,.25,-.375,.125,-.125,.375,-.4375][index],oy=[-.167,.167,-.389,-.056,.278,-.278,.056,.389][index];
  camera.projectionMatrix.elements[8]+=ox*2/this.w;camera.projectionMatrix.elements[9]+=oy*2/this.h;
  camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();camera.updateMatrixWorld();
  this.current.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse);this.inverse.copy(this.current).invert();
  const live=!!this.step&&dt>0&&dt<.09;
  if(!live)this.previous.copy(this.current);
  this.jitter.set(live?(this.last.x-ox)/this.w:0,live?(this.last.y-oy)/this.h:0);this.last.set(ox,oy);
  this.r.setRenderTarget(this.color);this.r.render(scene,camera);
  this.flow.draw(this.r,scene,camera,this.velocity,this.color.depthTexture,this.previous,live);
  const u=this.taa.uniforms;u.current.value=this.color.texture;u.zbuffer.value=this.color.depthTexture;u.history.value=this.b.texture;
  u.velocity.value=this.velocity.texture;u.hold.value=live?1:0;u.shutter.value=live?Math.min(.48,.005/Math.max(.006,dt)):0;
  this.pass(this.a,this.taa);this.glow.uniforms.tex.value=this.a.texture;this.pass(this.halo,this.glow);
  this.present.uniforms.tex.value=this.a.texture;this.present.uniforms.halo.value=this.halo.texture;this.pass(null,this.present);
  this.previous.copy(this.current);[this.a,this.b]=[this.b,this.a];this.step++;
  camera.projectionMatrix.elements[8]-=ox*2/this.w;camera.projectionMatrix.elements[9]-=oy*2/this.h;camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();
 }
}
