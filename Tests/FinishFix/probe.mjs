// Runs only on the private offline page. Observe the real GL objects, not just Three's counters.
export function install(){
 localStorage.setItem('sc-quality','0');localStorage.setItem('sc-muted','1');
 window.orders=[];
 window.__fleetSocket=class {
  constructor(){this.readyState=1;window.wire=this;queueMicrotask(()=>this.onopen());}
  send(text){const m=JSON.parse(text);if(m.op==='start')window.started=true;if(m.op==='press')orders.push(m.key);}
  close(){this.readyState=3;}
 };
 window.__fleetFrame=fn=>window.drawFlight=fn;
 // Three breaks equal-depth ties by asynchronous material creation order. Deliver the 22 real
 // decoded GLB images in the same order on both sides; no bitmap or sampler is substituted.
 const decode=window.createImageBitmap.bind(window),batch=[];
 window.createImageBitmap=async(blob,...args)=>{
  const bitmap=await decode(blob,...args);
  return new Promise(resolve=>{
   batch.push({size:blob.size,bitmap,resolve});
   if(batch.length===22){
    window.createImageBitmap=decode;
    batch.sort((a,b)=>a.size-b.size);window.decodes=batch.map(t=>t.size);
    for(const entry of batch)entry.resolve(entry.bitmap);batch.length=0;
   }
  });
 };
 const gl2=WebGL2RenderingContext.prototype,ids=new WeakMap(),bound=[];
 let unit=0,serial=0;window.stepName='prepare';
 function observe(name,record){
  const real=gl2[name];gl2[name]=function(...a){
   const v=real.apply(this,a);if(this.canvas.id==='sky')record(this,a,v);return v;
  };
 }
 observe('activeTexture',(g,[u])=>unit=u-g.TEXTURE0);
 observe('bindTexture',(g,[target,t])=>{
  if(target!==g.TEXTURE_2D)return;
  if(t&&!ids.has(t))ids.set(t,{id:++serial,uploads:[],mips:0});bound[unit]=ids.get(t);
 });
 observe('texStorage2D',(g,[target,levels,format,width,height])=>{
  if(target!==g.TEXTURE_2D)return;
  // Three passes log2(max)+1, fractional for 192px canvas. Query the actual GL integer level count.
  const stored=g.getTexParameter(target,g.TEXTURE_IMMUTABLE_LEVELS);
  if(stored!==Math.trunc(levels))throw Error('Storage mismatch: '+levels+' / '+stored);
  Object.assign(bound[unit],{levels:stored,format,width,height,first:window.stepName});
 });
 observe('texSubImage2D',(g,[target,level])=>{if(target===g.TEXTURE_2D&&level===0)bound[unit].uploads.push(window.stepName);});
 observe('generateMipmap',(g,[target])=>{if(target===g.TEXTURE_2D)bound[unit].mips++;});
 window.allocation=t=>ids.get(t);
}

export function attach(){
 const o=window.__fleetOcean,r=o.r,gl=r.getContext(),yard=o.yard;
 const check=(ok,msg)=>{if(!ok)throw Error(msg);};
 const debug=gl.getExtension('WEBGL_debug_renderer_info');
 const backend=gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER);
 check(/SwiftShader/i.test(backend),'Software rendering required: '+backend);
 check(yard.lods.size===4,'missing LOD');
 const slots=['map','normalMap','roughnessMap','aoMap','metalnessMap','emissiveMap'];
 const finishes=new Map(),embedded=new Map(),handles=new Map();
 const templates=new Map([...Object.entries(yard.models),...yard.lods]);
 for(const [family,bank] of Object.entries(yard.parts)){
  for(const [key,t] of Object.entries(bank))finishes.set(t,family+'/'+key.split('_')[0]);
 }
 for(const [k,model] of templates){
  if(!/^(lod\/)?\d\d$/.test(k))continue;
  model.traverse(m=>{
   const t=m.material?.map;
   if(t&&!finishes.has(t)){
    const name=(k.startsWith('lod/')?'far/':'near/')+t.name;
    embedded.set(t,name);handles.set(name,t);
   }
  });
 }
 check(handles.size===22&&embedded.size===22,'embedded maps misidentified');
 const drone=new Set(o.fx.robot.children.map(x=>x.geometry));
 const view=t=>r.properties.get(t).__webglTexture;
 function allocation(t){
  const w=view(t);if(!w)return null;
  const v=window.allocation(w);
  check(v&&v.levels&&v.uploads.length===1&&v.mips===1,'missing or repeated upload: '+JSON.stringify(v));
  check([gl.SRGB8_ALPHA8,gl.RGBA8].includes(v.format),'unexpected texture format');
  let bytes=0;for(let i=0;i<v.levels;i++)bytes+=4*Math.max(1,v.width>>i)*Math.max(1,v.height>>i);
  return {...v,bytes};
 }
 function storage(){
  const entries={},views=[];
  for(const [t,name] of [...finishes,...embedded]){
   const meta=allocation(t);if(!meta)continue;
   entries[meta.id]={name,...meta};views.push({name,id:meta.id,flip:t.flipY,matrix:t.matrix.toArray(),auto:t.matrixAutoUpdate});
  }
  return {entries:Object.values(entries),views};
 }
 const draws=r.renderBufferDirect;
 let row,queries=[],uv=0,clock=0;
 // No change to any loaded image, geometry or material. Count real matrix refreshes via Three's prototype.
 const proto=Object.getPrototypeOf(yard.parts.metal.base),update=proto.updateMatrix;
 proto.updateMatrix=function(){if(finishes.has(this))uv++;return update.call(this);};
 function group(obj){
  if(drone.has(obj.geometry))return 'drone';
  if(obj.parent===o.cabin)return 'cabin';
  if(obj.parent===o.weather)return 'deck';
  if(obj===o.field.mesh)return 'field';
  for(let x=obj;x;x=x.parent)if(row.roots.has(x))return row.roots.get(x);
 }
 r.renderBufferDirect=function(camera,scene,g,m,obj){
  if(!row||camera!==o.camera||scene!==o.scene)return draws.apply(this,arguments);
  const key=group(obj);if(!key)return draws.apply(this,arguments);
  const layer=row.layers[key]??={calls:0,triangles:0,passed:0,finish:[],paint:[],paintPassed:[],cut:0};
  const q=gl.createQuery(),n=r.info.render.triangles,c=r.info.render.calls;
  gl.beginQuery(gl.ANY_SAMPLES_PASSED,q);
  try{return draws.apply(this,arguments);}finally{
   gl.endQuery(gl.ANY_SAMPLES_PASSED);const paint=embedded.get(m.map);
   layer.calls+=r.info.render.calls-c;layer.triangles+=r.info.render.triangles-n;
   for(const slot of slots){const t=m[slot],name=finishes.get(t);if(name)layer.finish.push(name);}
   if(paint)layer.paint.push(paint);
   if(m.customProgramCacheKey()==='perforated-cloth-v3')layer.cut++;
   queries.push({q,layer,paint});
  }
 };
 function projection(){
  const crew=[];for(const [id,scar] of o.fx.scars){
   const {drone,burn,ring}=scar.userData;
   if(!scar.visible)continue;
   crew.push({id,robot:drone.visible,burn:burn.visible,ring:ring.visible,inside:scar.parent===o.cabin,
    screen:scar.getWorldPosition(scar.position.clone()).project(o.camera).toArray()});
  }
  return crew;
 }
 function render({name,text,key,reset,orbit,level}){
  if(key)check(orders.at(-1)===key,'Flight did not send '+key);
  window.stepName=name;
  if(level!==undefined&&o.level!==level)document.querySelector('#menu .quality').click();
  if(reset)o.reset();
  // A later host packet must cross Flight's HUD refresh gate, even without another key.
  clock+=name==='working'||name==='sealed'?100:1000/60;
  const now=Object.getOwnPropertyDescriptor(performance,'now'),random=Math.random;
  // Freeze snapshot extrapolation and particle variance, not GL calls or the simulator.
  let seed=4907+Math.round(clock);Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
  Object.defineProperty(performance,'now',{configurable:true,value:()=>clock});
  try{
   window.wire.onmessage({data:text});
   if(orbit)[o.az,o.el,o.zoom]=orbit;
   row={name,roots:new Map(),layers:{}};uv=0;
   for(const [id,b] of o.fleet)row.roots.set(b.model,(b.distant?'far':'near')+'-'+b.design+'-'+id);
   drawFlight(clock);
  }finally{
   Math.random=random;if(now)Object.defineProperty(performance,'now',now);else delete performance.now;
  }
  const png=o.canvas.toDataURL('image/png').split(',')[1];
  const {world:w,ui:u}=o.packet;
  const meta={name,level:o.level,post:o.post.level,shadow:r.shadowMap.enabled,tick:w.frame,room:o.hand.room,tab:u.tab,
   tabOpen:!document.querySelector('#tray').hidden,heading:document.querySelector('#sheet').textContent,rows:document.querySelector('#choices').childElementCount,
   cabin:o.cabin.visible,deck:o.weather.visible,scars:projection(),field:o.field.count,shield:o.s.shield,
   ships:[...o.fleet.values()].map(b=>({id:b.id,design:b.design,distant:b.distant,visible:b.root.visible,holes:b.damage.rev,
    cuts:b.damage.holes.flat().filter(x=>x.w>0).map(x=>x.toArray()),plumes:b.wake.jets.filter(j=>j.mesh.visible).length,
    sections:b.sections.filter(x=>x.visible).length,range:b.root.position.distanceTo(o.camera.position)})),
   camera:[...o.camera.position.toArray(),...o.camera.quaternion.toArray(),o.camera.fov],
   counts:{calls:r.info.render.calls,triangles:r.info.render.triangles,programs:r.info.programs.length,...r.info.memory},
   finishMatrixCalls:uv,layers:row.layers,png};
  row=null;gl.flush();return meta;
 }
 async function resolve(){
  const last=queries.at(-1)?.q;
  // The scoped lookout camera intentionally hides its own hull and field.
  if(!last&&o.hand.room===4){check(!gl.getError()&&!gl.isContextLost(),'WebGL error');return;}
  check(last,'No observed draws in '+window.stepName);
  for(let i=0;i<90&&!gl.getQueryParameter(last,gl.QUERY_RESULT_AVAILABLE);i++)await new Promise(requestAnimationFrame);
  for(const {q,layer,paint} of queries){
   check(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'unresolved visibility');
   if(gl.getQueryParameter(q,gl.QUERY_RESULT)){layer.passed++;if(paint)layer.paintPassed.push(paint);}
   gl.deleteQuery(q);
  }
  queries=[];check(!gl.getError()&&!gl.isContextLost(),'WebGL error');
 }
 async function step(opts){
  // Keep the references to the layer rows until visibility results arrive.
  const v=render(opts);await resolve();
  for(const a of Object.values(v.layers))for(const k of ['finish','paint','paintPassed'])a[k]=[...new Set(a[k])].sort();
  return v;
 }
 function mipProof(){
  const old=gl.getParameter(gl.FRAMEBUFFER_BINDING),reader=gl.createFramebuffer(),details=[];
  gl.bindFramebuffer(gl.FRAMEBUFFER,reader);
  function read(t,i){
   gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,view(t),i);
   check(gl.checkFramebufferStatus(gl.FRAMEBUFFER)===gl.FRAMEBUFFER_COMPLETE,'unreadable mip');
   const w=t.image.width>>i,h=t.image.height>>i,a=new Uint8Array(4*w*h);
   gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,a);return a;
  }
  try{for(const [name,t] of handles){
   if(!name.startsWith('far/'))continue;
   const a=allocation(t),near=handles.get(name.replace('far/','near/'));
   const d={name,width:a.width,height:a.height,mipBytes:a.bytes};details.push(d);
   if(!near){d.match='unique trim atlas';continue;}
   const hero=allocation(near);
   const level=Array.from({length:hero.levels},(_,i)=>i).find(i=>(hero.width>>i)===a.width&&(hero.height>>i)===a.height);
   if(level===undefined){d.match='no equal-size hero mip';continue;}
   const x=read(t,0),y=read(near,level);let changed=0,total=0,max=0;
   for(let i=0;i<x.length;i++)if(i%4!==3){const delta=Math.abs(x[i]-y[i]);if(delta)changed++;total+=delta;max=Math.max(max,delta);}
   Object.assign(d,{match:'different texels',level,changedChannels:changed,meanChannelError:total/(x.length*.75),max});
  }}finally{gl.bindFramebuffer(gl.FRAMEBUFFER,old);gl.deleteFramebuffer(reader);}
  check(!gl.getError()&&!gl.isContextLost(),'mip readback error');return details.sort((a,b)=>a.name.localeCompare(b.name));
 }
 window.finishLab={step,storage,mipProof};
 return {backend,viewport:[gl.drawingBufferWidth,gl.drawingBufferHeight],samples:gl.getParameter(gl.SAMPLES),hdr:o.post.hdr};
}
