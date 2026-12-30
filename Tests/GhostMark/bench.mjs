// Pair complete held Flight scene draws, with independent but equally jittered histories.
export async function bench(){
 const {r,post,gl,camera,scene,arm,require,check}=window.trial;
 const timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');require(timer,'GPU timer unavailable');
 const raf=()=>new Promise(done=>requestAnimationFrame(done));
 const b=window.ghostOptics??=new window.lib.Optics(r);
 if(!b.w)b.size(post.w,post.h,post.level);
 const passes=[post,b],batch=8,report={batch};
 for(const [kind,n] of [['AA',24],['AB',48]]){
  const queue=[],pairs=[];
  for(const p of passes){p.step=0;p.flow.reset()}
  for(let j=0;j<8;j++)for(let i=0;i<2;i++){
   arm(kind==='AA'?0:i);passes[i].draw(scene,camera,1/60);
  }
  gl.getParameter(timer.GPU_DISJOINT_EXT);
  for(let j=0;j<n;j++){
   await raf();const pair={order:j%2?'BA':'AB'};pairs.push(pair);
   for(const id of pair.order){
    const i=Number(id==='B'),p=passes[i],q=gl.createQuery();arm(kind==='AA'?0:i);r.info.reset();
    gl.beginQuery(timer.TIME_ELAPSED_EXT,q);const t=performance.now();
    for(let j=0;j<batch;j++)p.draw(scene,camera,1/60);
    const submit=performance.now()-t;gl.endQuery(timer.TIME_ELAPSED_EXT);
    const {calls,triangles}=r.info.render;
    const record=pair[id]={calls,triangles,submit,step:p.step};queue.push({record,q});
   }
   require(pair.A.calls===pair.B.calls&&pair.A.triangles===pair.B.triangles&&pair.A.step===pair.B.step,'unequal work');
  }
  gl.flush();for(let j=0;j<120&&!gl.getQueryParameter(queue.at(-1).q,gl.QUERY_RESULT_AVAILABLE);j++)await raf();
  require(!gl.getParameter(timer.GPU_DISJOINT_EXT),'timer disjoint');
  for(const {record,q} of queue){
   require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'missing timer result');
   record.ns=gl.getQueryParameter(q,gl.QUERY_RESULT);gl.deleteQuery(q);require(record.ns>0,'empty timer result');
  }
  report[kind]=pairs;check();
 }
 arm(0);return report;
}
