import {stats} from '../FleetPerf/metrics.mjs';

// Draw A and B on consecutive rAFs. Each pair uses the same camera and submitted
// state. No readPixels, screenshot, driver finish or intrusive hooks while timed.
export function installTiming(){
  const {gl,ext,r,raf,require}=lab;
  lab.pairs=async function(count,draw,before=()=>{}){
    require(ext,'EXT_disjoint_timer_query_webgl2 required for timing');
    gl.getParameter(ext.GPU_DISJOINT_EXT);
    const pending=[],samples=[];
    for(let i=0;i<count;i++){
      before(i);
      const pair={order:i%2?'BA':'AB'};samples.push(pair);
      for(const variant of pair.order){
        const ts=await raf(),q=gl.createQuery();
        gl.beginQuery(ext.TIME_ELAPSED_EXT,q);
        const start=performance.now();draw(variant==='B',i);const submit=performance.now()-start;
        gl.endQuery(ext.TIME_ELAPSED_EXT);
        const {calls,triangles,lines,points}=r.info.render;
        const record=pair[variant]={ts,submit,calls,triangles,lines,points};pending.push([record,q]);
      }
    }
    gl.flush();
    for(let i=0;i<40&&!gl.getQueryParameter(pending.at(-1)[1],gl.QUERY_RESULT_AVAILABLE);i++)await raf();
    require(!gl.getParameter(ext.GPU_DISJOINT_EXT),'GPU timer disjoint');
    for(const [record,q] of pending){
      require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'GPU timer missing');
      record.gpu=gl.getQueryParameter(q,gl.QUERY_RESULT)/1e6;gl.deleteQuery(q);
      require(record.gpu>0,'invalid time');
    }
    require(gl.getError()===0&&!gl.isContextLost(),'GL error in pair');return samples;
  };
}
export function summarize(pairs){
  const table={};
  for(const k of ['gpu','submit','triangles','calls']){
    const a=pairs.map(p=>p.A[k]),b=pairs.map(p=>p.B[k]),saved=a.map((x,i)=>x-b[i]);
    table[k]={A:stats(a),B:stats(b),saved:stats(saved),wins:saved.filter(n=>n>0).length,
      AB:stats(saved.filter((_,i)=>pairs[i].order==='AB')).p50,BA:stats(saved.filter((_,i)=>pairs[i].order==='BA')).p50};
  }
  return table;
}
