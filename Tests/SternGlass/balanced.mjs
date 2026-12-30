// Run real matched postFx work. The original side-by-side windows showed strong
// order bias in A/A and A/B. Balance each position and every ordered predecessor.
export async function balanced(settings){
  const {r,mat,post,w,h,scene,camera,gl,timer,require,check}=window.lab;
  require(timer,'timer unavailable');
  const raf=()=>new Promise(requestAnimationFrame),names='ABCD',histories={};
  for(const id of names){const p=id==='A'?post:new post.constructor(r);if(p!==post)p.size(w,h,1);p.step=0;p.flow.reset();histories[id]=p;}
  function prepare(id){const s=settings[+(id==='B')];mat.emissive.fromArray(s.e);r.info.reset();}
  const order=['ABDC','BCAD','CDBA','DACB'];
  const pending=[],rows=[];
  for(let n=0;n<12;n++)for(const id of order[n%4]){prepare(id);histories[id].draw(scene,camera,1/60);}
  gl.getParameter(timer.GPU_DISJOINT_EXT);
  for(let n=0;n<96;n++){
    await raf();const row={order:order[(n+(n>>2))%4]};rows.push(row);
    for(const id of row.order){
      prepare(id);const q=gl.createQuery();gl.beginQuery(timer.TIME_ELAPSED_EXT,q);
      histories[id].draw(scene,camera,1/60);gl.endQuery(timer.TIME_ELAPSED_EXT);
      const {calls,triangles}=r.info.render;pending.push({q,out:row[id]={calls,triangles}});
    }
    require([...names].every(c=>row[c].calls===row.A.calls&&row[c].triangles===row.A.triangles),'unequal work');
  }
  gl.flush();for(let i=0;i<120&&!gl.getQueryParameter(pending.at(-1).q,gl.QUERY_RESULT_AVAILABLE);i++)await raf();
  require(!gl.getParameter(timer.GPU_DISJOINT_EXT),'GPU disjoint');
  for(const {q,out} of pending){
    require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'lost query');out.ns=gl.getQueryParameter(q,gl.QUERY_RESULT);
    require(out.ns>0,'invalid timing');gl.deleteQuery(q);
  }
  check();return {rows,settings};
}
