import * as T from 'three';
import {Optics} from '../../Playtest/src/optics.js';
import {CanvasWind} from '../../Playtest/src/canvas-wind.js';

const W=256,H=144,scale=64;
const r=new T.WebGLRenderer({antialias:true}),gl=r.getContext(),post=new Optics(r);
r.setSize(W,H);r.toneMapping=T.ACESFilmicToneMapping;r.info.autoReset=false;post.size(W,H,2);
if(!post.level)throw Error('WebGL HDR unavailable');
const gpu=gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info')?.UNMASKED_RENDERER_WEBGL??gl.RENDERER);
const round=n=>+n.toFixed(6),vec=(...args)=>new T.Vector3(...args);
function read(target,x,y,w=1,h=1){
 const data=new Uint16Array(w*h*4);r.readRenderTargetPixels(target,x,y,w,h,data);
 return Float32Array.from(data,T.DataUtils.fromHalfFloat);
}
function flow(x,y){
 const [u,v,z,active]=read(post.velocity,x,y);return {dx:round(u*W),dy:round(v*H),z,active};
}
function reset(){post.step=0;post.flow.reset();}
const stripes=new T.ShaderMaterial({
 vertexShader:'varying vec2 xy;void main(){xy=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
 fragmentShader:`varying vec2 xy;void main(){float t=.5+.49*sin(76.*xy.x+31.*xy.y);
  gl_FragColor=vec4(t,.1+.75*(1.-t),.55+.4*sin(41.*xy.y-52.*xy.x),1.);}`});

// The grid has fixed edges and a moving central patch. Within that patch a
// rigid mesh shifted by the same amount is an independent temporal oracle.
function pair(rigid,deckShift,pan,travel){
 const scene=new T.Scene(),deck=new T.Group();scene.add(deck);
 const cam=new T.PerspectiveCamera(2*Math.atan(H/(2*scale*8))*180/Math.PI,W/H,.14,12000);cam.position.z=8;
 const pair=[-1,1].map(sign=>{
  const m=new T.Mesh(new T.PlaneGeometry(1.625,1.625,4,4),stripes);
  m.name='Curtain_Paired';m.position.x=sign;
  if(!rigid)m.geometry.attributes.position.setUsage(T.DynamicDrawUsage);
  deck.add(m);return m;
 });
 reset();post.draw(scene,cam,1/60);
 deck.position.x=deckShift/scale;cam.position.x=pan/scale;
 for(const [i,m] of pair.entries()){
  const [x,y]=travel[i],p=m.geometry.attributes.position;
  if(rigid)m.position.add(vec(x/scale,y/scale,0));
  else{
   for(let j=0;j<p.count;j++)if(Math.max(Math.abs(p.getX(j)),Math.abs(p.getY(j)))<.8){
    p.setXY(j,p.getX(j)+x/scale,p.getY(j)+y/scale);
   }
   p.needsUpdate=true;
  }
 }
 post.draw(scene,cam,1/60);
 const samples=pair.map((m,i)=>{
  const x=i?192:64,y=72;
  return {flow:flow(x,y),rgb:read(post.b,x-12,y-12,24,24)};
 });
 pair.forEach(m=>m.geometry.dispose());return samples;
}
window.synthetic=()=>{
 const inputs=[['fixed deck',0,0,[[4,2],[-4,-2]]],['moving deck + camera',6,2,[[4,2],[-4,-2]]],
  ['tracking camera',6,6,[[4,2],[-4,-2]]],['cancel deck',8,0,[[-8,0],[-8,0]]]];
 const canvas=document.createElement('canvas');canvas.width=630;canvas.height=350;
 const ctx=canvas.getContext('2d');ctx.fillStyle='#122030';ctx.fillRect(0,0,630,350);ctx.fillStyle='#fff';ctx.font='14px sans-serif';
 ctx.imageSmoothingEnabled=false;
 const cases=inputs.map(([name,deck,pan,travel],k)=>{
  const ref=pair(true,deck,pan,travel),actual=pair(false,deck,pan,travel);
  const expected=travel.map(([x,y])=>[x+deck-pan,y]);
  const errorPx=Math.max(...actual.map(({flow:f},i)=>Math.hypot(f.dx-expected[i][0],f.dy-expected[i][1])));
  let diff=0;
  for(const [i,{rgb}] of actual.entries())for(let j=0;j<rgb.length;j++)if(j%4!==3)diff+=Math.abs(rgb[j]-ref[i].rgb[j]);
  const x=158*k+10;ctx.fillText(name,x,22);
  for(const [j,row] of [actual,ref].entries()){
   const thumb=document.createElement('canvas');thumb.width=thumb.height=24;
   const c=thumb.getContext('2d'),pixels=c.createImageData(24,24);
   pixels.data.set(row[0].rgb.map((v,i)=>i%4===3?255:255*Math.sqrt(v)));c.putImageData(pixels,0,0);
   ctx.drawImage(thumb,x,33+159*j,132,132);ctx.fillText(j?'rigid reference':'deforming patch',x,181+159*j);
  }
  return {name,expected,actual:actual.map(q=>q.flow),errorPx:round(errorPx),meanTemporalError:round(diff/(24*24*3*2))};
 });
 return {gpu,webgl:gl.getParameter(gl.VERSION),cases,image:canvas.toDataURL()};
};

// Project the material point hit by the *current* pixel through the previous
// panel and camera. This includes perspective, depth, rotation and TAA jitter.
function checkPanel(panel,scene,wind,ship,moving){
 const {mesh,live:g}=panel,p=g.attributes.position;
 wind.update({frame:69,holes:[]},ship,30);
 const old=p.clone();wind.update({frame:72,holes:[]},ship,30);
 let best=0,k=0;
 for(let i=0;i<panel.count;i++){
  const delta=vec().fromBufferAttribute(old,i).distanceTo(vec().fromBufferAttribute(p,i));
  if(delta>best){best=delta;k=i;}
 }
 const target=vec().fromBufferAttribute(p,k),normal=vec().fromBufferAttribute(g.attributes.normal,k).normalize();
 const across=vec().crossVectors(normal,vec(0,1,0)).normalize();
 const cam=new T.PerspectiveCamera(46,W/H,.14,12000);
 cam.position.copy(target).addScaledVector(normal,2.5).addScaledVector(across,2.5);cam.lookAt(target);
 reset();wind.update({frame:69,holes:[]},ship,30);post.draw(scene,cam,1/60);
 const prior=post.current.clone().multiply(mesh.matrixWorld);
 wind.update({frame:72,holes:[]},ship,30);
 if(moving){scene.rotation.y=.006;scene.position.set(.11,.025,.02);cam.position.x+=.065;}
 post.draw(scene,cam,1/60);
 const x=W/2,y=H/2,uv=new T.Vector2((x+.5)/W,(y+.5)/H);
 const ray=new T.Raycaster(cam.position,vec(2*uv.x-1,2*uv.y-1,0).applyMatrix4(post.inverse).sub(cam.position).normalize());
 const hit=ray.intersectObject(mesh,false)[0];if(!hit)throw Error(`No cloth at ${mesh.name}`);
 const {a,b,c}=hit.face;
 const oldPoint=T.Triangle.getInterpolatedAttribute(old,a,b,c,hit.barycoord,vec());
 const clip=new T.Vector4(...oldPoint.toArray(),1).applyMatrix4(prior);
 const dx=W*(uv.x-.5*(clip.x/clip.w+1)-post.jitter.x),dy=H*(uv.y-.5*(clip.y/clip.w+1)-post.jitter.y);
 const f=flow(x,y);scene.rotation.y=0;scene.position.set(0,0,0);
 return {moving,expected:[dx,dy,clip.w].map(round),...f,errorPx:round(Math.hypot(dx-f.dx,dy-f.dy)),errorZ:round(Math.abs(clip.w-f.z))};
}
window.fleet=({design,rows})=>{
 const scene=new T.Scene(),loader=new T.BufferGeometryLoader(),mat=new T.MeshBasicMaterial({side:T.DoubleSide});
 for(const name of ['ForeSail','AftSail']){const bank=new T.Group();bank.name=name;scene.add(bank);}
 for(const row of rows){
  const mesh=new T.Mesh(loader.parse(row.geometry),mat);mesh.name=row.name;mesh.visible=false;scene.getObjectByName(row.bank).add(mesh);
 }
 const wind=new CanvasWind(scene,{update(){},rev:'',anchor:new Map()});
 const ship={id:7,design,mode:0,throttle:1,p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1}};
 wind.update({frame:68,holes:[]},ship,30);
 const report=wind.panels.map(panel=>{
  const m=panel.mesh;m.visible=true;
  const samples=[false,true].map(moving=>checkPanel(panel,scene,wind,ship,moving));
  m.visible=false;return {design,name:m.name,samples};
 });
 const benchmark=design===24?profile(scene,wind,ship):null;
 reset();wind.dispose();mat.dispose();return {report,benchmark};
};

// Time only the velocity pass submission (not GPU execution). Count exact
// uploads during that pass; the colour pass uploads CanvasWind separately.
function profile(scene,wind,ship){
 const cam=new T.PerspectiveCamera(51,W/H,.14,12000);
 cam.position.set(45,16,-24);cam.lookAt(0,11,0);
 for(const p of wind.panels)p.mesh.visible=true;
 const {bufferData,bufferSubData}=gl,draw=post.flow.draw;
 let bytes=0,calls=0,ms=0;
 gl.bufferData=function(target,array,...args){bytes+=array.byteLength||0;return bufferData.call(this,target,array,...args);};
 gl.bufferSubData=function(target,offset,array,...args){bytes+=array.byteLength;return bufferSubData.call(this,target,offset,array,...args);};
 post.flow.draw=function(...args){
  const startCalls=r.info.render.calls,prev=bytes,start=performance.now();
  draw.apply(this,args);
  ms+=performance.now()-start;calls+=r.info.render.calls-startCalls;bytes-=prev;
 };
 const stats={};let frame=100;
 for(const [name,range,tick,move] of [['held',30,0,0],['gust',30,1,0],['tracking',30,1,1],['rigid',30,0,1],['far',200,1,0]]){
  const batch=8,elapsed=[];let uploaded=0,draws=0;
  for(let b=-1;b<6;b++){
   ms=0;
   for(let j=0;j<batch;j++){
    wind.update({frame:frame+=tick,holes:[]},ship,range);
    scene.position.x+=move*.01;cam.position.x+=move*.01;
    bytes=calls=0;post.draw(scene,cam,1/60);
    if(b>=0){uploaded+=bytes;draws+=calls;}
   }
   if(b>=0)elapsed.push(ms*1000/batch);
   read(post.velocity,128,72); // fence outside the timed region
  }
  elapsed.sort((a,b)=>a-b);
  stats[name]={frames:elapsed.length*batch,medianBatchUs:round((elapsed[2]+elapsed[3])*.5),
   bytesPerFrame:uploaded/(elapsed.length*batch),callsPerFrame:draws/(elapsed.length*batch)};
 }
 gl.bufferData=bufferData;gl.bufferSubData=bufferSubData;post.flow.draw=draw;
 for(const p of wind.panels)p.rest.dispose();
 return stats;
}
// Reuse one live mesh through real renderer swaps, cuts and visibility changes.
// Count GL buffers, not just Three's geometry cache: disposing a shared index or
// position by accident would also lower the count until the next colour draw.
window.lifecycle=()=>{
 reset();const buffers=new Set(),{createBuffer,deleteBuffer}=gl;
 gl.createBuffer=function(){const b=createBuffer.call(this);buffers.add(b);return b;};
 gl.deleteBuffer=function(b){buffers.delete(b);deleteBuffer.call(this,b);};
 const scene=new T.Scene(),cam=new T.PerspectiveCamera(2*Math.atan(H/(2*scale*8))*180/Math.PI,W/H,.14,12000);cam.position.z=8;
 const mat=new T.ShaderMaterial({vertexShader:'void main(){gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
  fragmentShader:'void main(){if(abs(gl_FragCoord.x-148.)<4.)discard;gl_FragColor=vec4(1.);}'});
 const rest=new T.PlaneGeometry(1.5,1.5),live=rest.clone(),mesh=new T.Mesh(live,mat);
 mesh.name='Curtain_Scope';live.attributes.position.setUsage(T.DynamicDrawUsage);scene.add(mesh);
 const cover=new T.Mesh(new T.PlaneGeometry(.2,.2),stripes);cover.position.set(-.35,0,1);scene.add(cover);
 const samples={};
 function draw(label,shift=0,dt=1/60){
  if(shift)mesh.geometry.translate(shift/scale,0,0);
  post.draw(scene,cam,dt);samples[label]=flow(128,72);
 }
 draw('seed');const base=buffers.size;
 draw('changed',3);const active=buffers.size-base;
 samples.occluded=flow(103,72);samples.hole=flow(148,72);
 draw('held');mesh.position.x+=2/scale;draw('rigid');draw('again',-4);
 live.index.needsUpdate=true;draw('topology',2);
 draw('stall',8,.3);draw('resume',-1);post.step=0;draw('cut',-5);draw('uncut',2);
 mesh.visible=false;draw('hidden',7);mesh.visible=true;draw('shown',-7);draw('seen',1);
 const keys=Object.keys(live.attributes);post.flow.reset();const released=buffers.size-base;
 draw('reset',-4);draw('next',-3);
 const swapped=live.clone();swapped.translate(.3,0,0);mesh.geometry=swapped;draw('swapped');draw('swapTick',2);
 mesh.geometry=rest;draw('rest',3);mesh.geometry=live;draw('near',1);draw('nearTick',2);
 mesh.name='Wake';draw('other',2);mesh.name='Curtain_Scope';mat.transparent=true;draw('transparent',2);mat.transparent=false;
 mesh.layers.set(1);draw('offLayer',2);mesh.layers.set(0);draw('backOnLayer',-2);
 post.size(W,H,1);draw('resize',-4);draw('resized',-1);
 post.size(W,H,0);post.draw(scene,cam,1/60);const lean=!post.velocity;
 scene.clear();for(const g of [rest,live,swapped,cover.geometry])g.dispose();mat.dispose();
 const leftover=buffers.size;post.size(W,H,2);
 // Exceed each limit with shared source geometry so only the private history
 // costs scale with instance count. Repeat cleanup without disposing the owner.
 const limits=[];
 for(const count of [3,2048]){
  const g=new T.BufferGeometry(),p=new T.BufferAttribute(new Float32Array(count*3),3).setUsage(T.DynamicDrawUsage);
  p.array.set([-.01,-.01,0,.01,-.01,0,0,.01,0]);g.setAttribute('position',p);g.setIndex([0,1,2]);
  const shared=new T.MeshBasicMaterial();
  for(let i=0;i<100;i++){const m=new T.Mesh(g,shared);m.name='Curtain_Cap';scene.add(m);}
  reset();post.draw(scene,cam,1/60);const source=buffers.size;
  p.setX(0,-.02);p.needsUpdate=true;post.draw(scene,cam,1/60);
  const extra=buffers.size-source;scene.clear();post.draw(scene,cam,1/60);
  limits.push({count,extra,bytes:extra*p.array.byteLength,retained:buffers.size-source});
  g.dispose();shared.dispose();
 }
 gl.createBuffer=createBuffer;gl.deleteBuffer=deleteBuffer;
 return {samples,active,released,keys,lean,leftover,limits,unreleased:buffers.size};
};
window.finish=()=>{post.size(W,H,0);return {gl:gl.getError(),geometries:r.info.memory.geometries};};
