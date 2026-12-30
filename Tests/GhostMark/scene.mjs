// Browser-only packet: no bridge, no player. All production render modules remain intact.
export async function boot(control){
 const {Ocean,T}=window.lib, canvas=document.querySelector('#sky'),scope=document.querySelector('#scope');
 scope.getContext('2d',{willReadFrequently:true});
 const o=new Ocean(canvas,scope,1);await o.prepare(()=>{});
 const {camera,r,post,scene}=o,gl=r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
 const timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');
 const require=(v,msg)=>{if(!v)throw Error(msg)};
 require(gl instanceof WebGL2RenderingContext&&post.level===1&&o.yard.lods.size===4,'requires WebGL2, High with HDR, both tiers');
 const names=['24','lod/24'],maps={};
 for(const name of names){
  const mesh=model=>model.getObjectByName('Curtain_PixelSkull');
  const original=mesh(o.yard.models[name]||o.yard.lods.get(name)).material;
  const trial=control?original:mesh((await o.yard.glb.loadAsync('candidate/'+name+'.glb')).scene).material;
  const info=m=>[m.map.image.width,m.map.image.height,m.map.flipY,m.map.colorSpace,m.map.minFilter,m.map.magFilter,m.map.wrapS,m.map.wrapT,m.map===m.emissiveMap];
  require(original.map===original.emissiveMap&&JSON.stringify(info(original))===JSON.stringify(info(trial)),'unexpected map response');
  maps[name]=[original.map,trial.map];
 }
 const check=()=>require(!gl.isContextLost()&&gl.getError()===gl.NO_ERROR,'WebGL error or context loss');
 const render=()=>{r.info.reset();post.draw(scene,camera,1/60)};
 const reset=()=>{post.step=0;post.flow.reset()};
 const arm=i=>{const {material,variant}=window.trial;material.map=material.emissiveMap=maps[variant][i]};
 const digest=async b=>Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',b)),n=>n.toString(16).padStart(2,'0')).join('');
 window.trial={o,camera,scene,r,post,gl,timer,render,reset,check,arm,digest,require};
 check();return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),webgl:gl.getParameter(gl.VERSION),timer:!!timer,w:canvas.width,h:canvas.height,level:post.level,exposure:r.toneMappingExposure};
}

export async function stage({az,el,zoom,cut=false,far=false}){
 const {o,camera,gl,post,r,check,digest,require}=window.trial,{T}=window.lib;
 const p={x:0,y:1250,z:0},zero={x:0,y:0,z:0},f={x:0,y:0,z:1},port={x:1312,y:0,z:0};
 const s={id:1,design:24,p,f,v:zero,throttle:.53,mode:0,docked:false,pressure:100,drive:100,fore:100,aft:100};
 const h={id:101,ship:1,room:1,hp:100,slot:0,rank:2,x:0,z:-7};
 const world={frame:1080,ships:[s],people:[h],holes:[],shots:[],events:[],nodes:[]};
 const ui={point:port,moon:{x:0,y:0,z:2850},port};
 let target=s;
 if(far){
  const a=az*Math.PI/180,dir={x:-Math.sin(a),y:0,z:Math.cos(a)};
  const p={x:-dir.x*234-dir.z*98,y:1242,z:dir.z*234-dir.x*98};
  const tangent=new T.Vector3(0,-p.z,p.y).normalize();
  target={...s,id:2,p,f:{x:tangent.x,y:tangent.y,z:tangent.z}};
  world.ships.push(target);s.design=2;
 }
 if(cut)world.holes.push({id:18,ship:target.id,zone:6,at:{x:-3.09,y:11.59,z:-.913},loss:2,open:true,skin:true,worker:0});
 const rand=Math.random;let seed=173;
 try{
  performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
  o.reset();o.snapshot({world,ui,id:h.id},s,h);Object.assign(o,{az,el,zoom});
  for(let i=0;i<3;i++)o.draw(1/60,false,{x:0,y:0});
 }finally{delete performance.now;Math.random=rand}
 const boat=o.fleet.get(target.id),mesh=boat.model.getObjectByName('Curtain_PixelSkull');
 require(boat.distant===far&&mesh.visible&&mesh.parent.visible&&mesh.parent.name==='AftSail','wrong tier or sail');
 window.trial.material=mesh.material;window.trial.variant=far?'lod/24':'24';
 const {position,uv,normal}=mesh.geometry.attributes,w=gl.drawingBufferWidth,H=gl.drawingBufferHeight;
 const pt=new T.Vector3(),box=new T.Box2();
 for(let i=0;i<position.count;i++){
  if(uv.getX(i)<.17||uv.getX(i)>.83)continue;
  pt.fromBufferAttribute(position,i).applyMatrix4(mesh.matrixWorld).project(camera);
  box.expandByPoint(new T.Vector2((1+pt.x)*w/2,(1-pt.y)*H/2));
 }
 const m=mesh.material;check();
 return {az,el,zoom,cut,far,fov:camera.fov,camera:camera.matrixWorld.toArray(),projection:camera.projectionMatrix.toArray(),world:mesh.matrixWorld.toArray(),
  tier:boat.distant?'lod':'near',distanceToOrigin:camera.position.distanceTo(boat.root.position),
  pos:await digest(position.array),normals:await digest(normal.array),uv:await digest(uv.array),
  map:[m.map.image.width,m.map.image.height],response:[m.userData.finished,m.color.toArray(),m.emissive.toArray(),m.roughness,m.metalness,m.envMapIntensity,m.normalScale.toArray(),m.alphaTest,m.transparent,m.side],
  hole:boat.damage.holes[1][0].toArray(),bounds:[...box.min.toArray(),...box.max.toArray()]};
}

export async function capture(index){
 const {o,r,post,gl,arm,reset,render,digest,check}=window.trial;
 arm(index);reset();for(let i=0;i<8;i++)render();
 const png=o.canvas.toDataURL('image/png').split(',')[1];
 const {w,h}=post,buf=new Uint16Array(w*h*4),depth=new Uint16Array(w*h);
 r.readRenderTargetPixels(post.b,0,0,w,h,buf);
 for(let k=0;k<depth.length;k++)depth[k]=buf[k*4+3];
 const {calls,triangles,lines,points}=r.info.render;check();
 return {png,budget:{calls,triangles,points,lines,programs:r.info.programs.length,...r.info.memory},depth:await digest(depth)};
}
