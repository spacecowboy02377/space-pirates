// Alternating AB/BA elapsed queries, not wall FPS. No readback in a sample.
export async function bench(){
  const {stock,trial,gl,timer,draw,r,raf,require,check,reset}=window.lab;
  require(timer,'EXT_disjoint_timer_query_webgl2 unavailable');
  reset();
  const run=(kind,p)=>{
    if(kind!=='resolve')draw(p);
    else{
      r.info.reset();
      for(let i=0;i<12;i++)p.pass(null,p.present);
    }
  };
  for(let i=0;i<4;i++){draw(stock);draw(trial);}
  const out={};
  // Route both chains through the same original resolve for A/A, keeping
  // independent histories with identical jitter. Restore the candidate for A/B.
  const candidate=trial.present;
  for(const kind of ['control','frame','resolve']){
    trial.present=kind==='control'?stock.present:candidate;
    if(kind==='frame'){
      reset();for(let i=0;i<4;i++){draw(stock);draw(trial);}
    }
    gl.getParameter(timer.GPU_DISJOINT_EXT);
    const pending=[],pairs=[];
    for(let i=0;i<16;i++){
      await raf();
      const pair={order:i%2?'BA':'AB'};pairs.push(pair);
      for(const id of pair.order){
        const p=id==='A'?stock:trial,q=gl.createQuery();
        gl.beginQuery(timer.TIME_ELAPSED_EXT,q);const start=performance.now();run(kind,p);
        const submit=performance.now()-start;gl.endQuery(timer.TIME_ELAPSED_EXT);
        const {calls,triangles}=r.info.render;
        const record=pair[id]={calls,triangles,submit};pending.push({q,record});
      }
      require(pair.A.calls===pair.B.calls&&pair.A.triangles===pair.B.triangles,'work mismatch');
      if(kind==='resolve')require(pair.A.calls===12,'unexpected resolve draw count');
    }
    gl.flush();
    for(let i=0;i<90&&!gl.getQueryParameter(pending.at(-1).q,gl.QUERY_RESULT_AVAILABLE);i++)await raf();
    require(!gl.getParameter(timer.GPU_DISJOINT_EXT),'timer disjoint');
    for(const {q,record} of pending){
      require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'missing timer result');
      record.ns=gl.getQueryParameter(q,gl.QUERY_RESULT);gl.deleteQuery(q);require(record.ns>0,'empty query');
    }
    check();out[kind]={batch:kind==='resolve'?12:1,pairs};
  }
  return out;
}

export function summary({pairs,batch}){
  function stats(values){
    const v=values.map(t=>t/1e6/batch).sort((a,b)=>a-b);
    return {p50:(v[v.length/2-1]+v[v.length/2])/2,p95:v[Math.ceil(v.length*.95)-1]};
  }
  return {before:stats(pairs.map(p=>p.A.ns)),after:stats(pairs.map(p=>p.B.ns)),diff:stats(pairs.map(p=>p.B.ns-p.A.ns))};
}
