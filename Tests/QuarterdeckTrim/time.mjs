// Mounted by Playwright *after* the screenshots. No GPU readback in the timed region.
export async function timeScene(parts){
 const {o}=window.deckLab,{r,scene,camera,weather,yard,post}=o,gl=r.getContext();
 const ext=gl.getExtension('EXT_disjoint_timer_query_webgl2');
 if(!ext)return {reason:'EXT_disjoint_timer_query_webgl2 unavailable'};
 const raf=()=>new Promise(resolve=>requestAnimationFrame(resolve));
 const require=(v,msg)=>{if(!v)throw Error(msg)};
 require(weather.visible,'no deck');
 const deck=weather.children.filter(m=>m.isMesh),stock=deck.map(m=>m.geometry);
 yard.trimProbe=parts;const trial=yard.interior('trimProbe');delete yard.trimProbe;
 const next=deck.map(p=>trial.children.find(q=>p.material===q.material)?.geometry);
 require(next.length===7&&next.every(g=>g?.index),'finish mismatch');
 const assign=which=>deck.forEach((m,i)=>m.geometry=which[i]);
 const previous=r.getRenderTarget(),samples={};
 try{
  r.setRenderTarget(post.color);
  const draw=()=>{r.info.reset();r.render(scene,camera);};
  for(let i=0;i<10;i++){assign(stock);draw();assign(next);draw();}
  gl.getParameter(ext.GPU_DISJOINT_EXT);
  const pending=[];
  // Interleave A/A and A/B. Average adjacent AB and BA to expose first-draw bias.
  for(let i=0;i<32;i++){
   for(const key of (i%2?['AB','AA']:['AA','AB'])){
    const pairs=samples[key]??=[];
    await raf();
    for(const order of (i%2?['BA','AB']:['AB','BA'])){
    const pair={order};pairs.push(pair);
    for(const id of pair.order){
     assign(id==='A'||key==='AA'?stock:next);
     const q=gl.createQuery();gl.beginQuery(ext.TIME_ELAPSED_EXT,q);draw();gl.endQuery(ext.TIME_ELAPSED_EXT);
     const {calls,triangles}=r.info.render;const obs=pair[id]={calls,triangles};pending.push({q,obs});
    }
    require(pair.A.calls===pair.B.calls,'timing draw count changed');
    const count=set=>set.reduce((n,g)=>n+g.index.count/3,0);
    require(pair.B.triangles-pair.A.triangles===(key==='AA'?0:2*(count(next)-count(stock))),'wrong geometry or pass count');
    }
   }
  }
  gl.flush();
  for(let i=0;i<90&&!gl.getQueryParameter(pending.at(-1).q,gl.QUERY_RESULT_AVAILABLE);i++)await raf();
  require(!gl.getParameter(ext.GPU_DISJOINT_EXT),'timer disjoint');
  for(const {q,obs} of pending){
   require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'timer unavailable');
   obs.ns=gl.getQueryParameter(q,gl.QUERY_RESULT);gl.deleteQuery(q);require(obs.ns>0,'bad time');
  }
  require(gl.getError()===0,'WebGL error');return {samples,pass:'Held hatch RGB + shadow; no temporal/post or HUD'};
 }finally{assign(stock);r.setRenderTarget(previous);for(const g of next)g.dispose();}
}
