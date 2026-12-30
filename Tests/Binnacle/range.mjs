// Controlled offline comparison. A and B have distinct material/program caches
// and post histories; both draw the same loaded meshes, poses, lamps and targets.
export async function compare([view,q,variant,control,batch]){
 const {o,enter,render,check,visible}=window.bench;
 const {scene,camera,post,r,canvas}=o,gl=r.getContext(),timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');
 check(timer,'timer unsupported');enter(view,q);
 check(visible(o.weather)+visible(o.cabin)>0,'no light bank');
 const T=window.T;
 const anchor='getPointLightInfo( pointLight, geometryPosition, directLight );';
 const match=/RE_Direct\( directLight, [^;]+;/;
 function adjust(src,policy){
  if(policy==='control')return src;
  const pos=src.indexOf(anchor);check(pos>0,'point marker absent');
  const before=src.slice(0,pos),rest=src.slice(pos);
  const at=rest.search(match);check(at>0&&at<rest.indexOf('#pragma unroll_loop_end'),'BRDF moved');
  if(policy==='visible')return before+rest.replace(match,'if (directLight.visible) $&');
  if(policy==='radius'){
   const guard='if (pointLight.distance<=0.0 || distance(pointLight.position, geometryPosition)<pointLight.distance) {\n';
   return before+guard+rest.replace(match,'$&\n}');
  }
  if(policy==='dark')return before+rest.replace(match,'');
  throw Error('bad variant');
 }
 let replacements=0;
 const bindings=[],clones=new Map();
 function fork(mat){
  if(!mat.isMeshStandardMaterial)return mat;
  if(clones.has(mat))return clones.get(mat);
  const copy=mat.clone();clones.set(mat,copy);
  copy.onBeforeCompile=function(s,r){
   mat.onBeforeCompile.call(this,s,r);
   if(!s.fragmentShader.includes('visibleSun('))return;
   replacements++;
   s.fragmentShader=adjust(s.fragmentShader,control?'control':variant);
  };
  copy.customProgramCacheKey=()=>mat.customProgramCacheKey()+'-test-'+variant+(control?'-aa':'-ab');
  return copy;
 }
 scene.traverseVisible(node=>{
  if(!node.isMesh)return;
  const a=node.material,b=Array.isArray(a)?a.map(fork):fork(a);
  if(a!==b)bindings.push([node,a,b]);
 });
 const use=key=>{for(const [node,a,b] of bindings)node.material=key==='A'?a:b;};
 // r174 sorts opaque ties by material.id. A clone has a new id, so sorting
 // by it would flip coplanar winners even in an A/A control.
 const ids=new Map([...clones].map(([from,to])=>[to,from.id]));
 const id=m=>ids.get(m)??m.id;
 r.setOpaqueSort((a,b)=>a.groupOrder-b.groupOrder||a.renderOrder-b.renderOrder||id(a.material)-id(b.material)||a.z-b.z||a.id-b.id);
 const other=window.bench.alternate;other.size(canvas.width,canvas.height,q);
 const raf=()=>new Promise(requestAnimationFrame),pending=[],pairs=[];
 try{
  use('A');const a=render();use('B');const b=render();use('A');const c=render();
  check(replacements>0,'no affected programs');
  check(a.calls===b.calls&&a.tris===b.tris,'geometry mismatch');
  let sum=0,worst=0,over=0,noise=0;
  for(let i=0;i<a.buf.length;i++){
   if(i%4===3)continue;
   const err=Math.abs(a.buf[i]-b.buf[i]);sum+=err;worst=Math.max(err,worst);
   if(err>1)over++;if(Math.abs(a.buf[i]-c.buf[i])>1)noise++;
  }
  const quality={programs:replacements,materials:clones.size,mean:sum/(canvas.width*canvas.height*3),worst,over,noise};
  const record={name:view,q,same:control,w:canvas.width,h:canvas.height,variant,batch,pairs,quality};
  if(variant==='dark'||!batch)return record;
  post.step=other.step=0;post.flow.reset();other.flow.reset();
  function paint(key,query){
   use(key);r.info.reset();const pipeline=key==='A'?post:other;
   if(query)gl.beginQuery(timer.TIME_ELAPSED_EXT,query);
   const start=performance.now();for(let i=0;i<batch;i++)pipeline.draw(scene,camera,1/60);
   if(query)gl.endQuery(timer.TIME_ELAPSED_EXT);
   return {submit:performance.now()-start,calls:r.info.render.calls,tris:r.info.render.triangles};
  }
  for(let i=0;i<6;i++){paint('A');paint('B');}
  await raf();gl.getParameter(timer.GPU_DISJOINT_EXT);
  for(let k=0;k<32;k++){
   await raf();const pair={order:k%2?'BA':'AB'};
   for(const key of pair.order){
    const query=gl.createQuery();pair[key]=paint(key,query);pending.push([query,pair[key]]);
   }
   check(pair.A.calls===pair.B.calls&&pair.A.tris===pair.B.tris&&post.step===other.step,'unmatched cost');pairs.push(pair);
  }
  gl.flush();
  for(let k=0;k<200&&!gl.getQueryParameter(pending.at(-1)[0],gl.QUERY_RESULT_AVAILABLE);k++)await raf();
  check(!gl.getParameter(timer.GPU_DISJOINT_EXT),'disjoint');
  for(const [query,sample] of pending){
   check(gl.getQueryParameter(query,gl.QUERY_RESULT_AVAILABLE),'timer not ready');
   sample.ns=gl.getQueryParameter(query,gl.QUERY_RESULT);gl.deleteQuery(query);check(sample.ns>0,'empty interval');
  }
  check(!gl.isContextLost()&&!gl.getError(),'GPU error');return record;
 }finally{
  use('A');r.setOpaqueSort(null);for(const m of clones.values())m.dispose();other.size(1,1,0);o.reset();
 }
}
