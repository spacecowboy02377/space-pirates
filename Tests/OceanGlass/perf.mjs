// Warm independent histories. AB/BA with all times saved and no readback while queries are running.
export async function profile({view,frames=48,direct=false}){
  const {r,scene,camera,posts,gl,timer,raf,quality,sys,stock,trial,haze,fog,enter,check,require,w,h}=window.lab;
  require(timer,'GPU timer unavailable');
  const results=[];
  const jobs=direct?[['lean',true,1],['lean',false,1],['lean',false,1]]:[['high',true,1],['high',false,1],['surface',true,4],['surface',false,4],['lean',true,1],['lean',false,1],['high',false,1]];
  for(const [mode,control,count] of jobs){
    quality(mode==='lean'?0:1);enter(view);
    const visible=scene.children.map(m=>m.visible),inside=sys.air.children.map(m=>m.visible);
    if(mode==='surface'){
      for(const obj of scene.children)obj.visible=obj===sys.air||!!obj.isLight;
      for(const obj of sys.air.children)obj.visible=obj===sys.earth;
    }
    const draw=arm=>{
      r.info.reset();sys.earth.material=arm&&!control?trial:stock;haze.material=fog[arm&&!control?1:0];
      if(mode==='surface'){
        r.setRenderTarget(posts[arm].color);for(let i=0;i<count;i++)r.render(scene,camera);
      }else posts[arm].draw(scene,camera,1/60);
    };
    for(let j=0;j<12;j++){draw(0);draw(1);}
    gl.getParameter(timer.GPU_DISJOINT_EXT);
    const samples=[],pending=[];
    for(let j=0;j<frames;j++){
      const pair={order:j%2?'BA':'AB'};samples.push(pair);
      for(const id of pair.order){
        await raf();
        const q=gl.createQuery();gl.beginQuery(timer.TIME_ELAPSED_EXT,q);const t=performance.now();
        draw(+(id==='B'));const submit=performance.now()-t;gl.endQuery(timer.TIME_ELAPSED_EXT);gl.flush();
        const {calls,triangles}=r.info.render;const record=pair[id]={submit,calls,triangles};pending.push({q,record});
      }
      require(pair.A.calls===pair.B.calls&&pair.A.triangles===pair.B.triangles,'unequal work');
      require(mode!=='surface'||pair.A.calls===count,'isolation failed');
    }
    gl.flush();for(let i=0;i<200&&!gl.getQueryParameter(pending.at(-1).q,gl.QUERY_RESULT_AVAILABLE);i++)await raf();
    require(!gl.getParameter(timer.GPU_DISJOINT_EXT),'disjoint');
    for(const {q,record} of pending){
      require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'missing timing');
      record.ns=gl.getQueryParameter(q,gl.QUERY_RESULT);gl.deleteQuery(q);require(record.ns>0,'zero timing');
    }
    scene.children.forEach((m,i)=>m.visible=visible[i]);sys.air.children.forEach((m,i)=>m.visible=inside[i]);r.setRenderTarget(null);check();
    results.push({mode,control,count,w,h,samples});
  }
  return results;
}

export function summarize(p){
  const dist=selector=>{const a=p.samples.map(x=>selector(x)/1e6/p.count).sort((a,b)=>a-b);return {p50:(a[a.length/2-1]+a[a.length/2])/2,p95:a[Math.ceil(a.length*.95)-1]};};
  return {mode:p.mode,control:p.control,batch:p.count,before:dist(x=>x.A.ns),after:dist(x=>x.B.ns),pair:dist(x=>x.B.ns-x.A.ns)};
}
