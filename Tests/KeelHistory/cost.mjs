// Queries span actual Optics.draw calls. The same Ocean advances once per pair.
// Neither readPixels nor any diagnostics run inside the timed loop.
import {lab,out,save,tape} from './lab.mjs';
import {setup} from './start.mjs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
const label=process.argv[2]||'timing';assert(/^[\w-]+$/.test(label));
async function timing({packets,level,control,reverse}){
  const {o,p,b,r,gl,w,h,ok,reset,check,push}=window.lab;
  const raf=()=>new Promise(fn=>requestAnimationFrame(fn));
  const ext=gl.getExtension('EXT_disjoint_timer_query_webgl2');ok(ext,'no timer');
  reset(level,88,30,54);const other=control?new window.lib.Stock(r):b;
  if(control){b.size(w,h,0);other.size(w,h,level);}
  const draw=p.draw,queries=[],rows=[];let frame=0;
  gl.getParameter(ext.GPU_DISJOINT_EXT);
  p.draw=function(scene,camera,dt){
    if(!p.step)other.step=0;
    const first=!!(frame%2)!==reverse?1:0,entry={frame,first,room:o.hand.room,split:o.s.mode===3,ns:[]};
    for(const n of [first,1-first]){
      const q=gl.createQuery();gl.beginQuery(ext.TIME_ELAPSED_EXT,q);
      if(n===0)draw.call(p,scene,camera,dt);else other.draw(scene,camera,dt);
      gl.endQuery(ext.TIME_ELAPSED_EXT);queries.push([q,entry,n]);
    }
    ok(p.step===other.step&&other.last.equals(p.last),'jitter mismatch');entry.step=p.step;rows.push(entry);
  };
  try{
    for(;frame<=175;frame++){
      await raf();if(frame>=10&&frame<30){o.az-=2;o.el+=1.15;}
      if(frame===102){o.az=85;o.el=55;o.zoom=56;}
      push(frame,frame%2===0?packets[frame/2]:null,1/60,frame>=112&&frame<120);
    }
    gl.flush();let left=360;
    while(!gl.getQueryParameter(queries.at(-1)[0],gl.QUERY_RESULT_AVAILABLE)){ok(--left>0,'timer timeout');await raf();}
    ok(!gl.getParameter(ext.GPU_DISJOINT_EXT),'GPU disjoint');
    for(const [q,entry,n] of queries){
      ok(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'incomplete');
      entry.ns[n]=gl.getQueryParameter(q,gl.QUERY_RESULT);ok(entry.ns[n]>0,'timer returned zero');gl.deleteQuery(q);
    }
    check();return rows;
  }finally{p.draw=draw;if(control)other.size(w,h,0);}
}
const packets=tape().slice(0,89),stats=[];
function summary(rows){
  const out={n:rows.length};for(const key of ['A','B','delta']){
    const t=rows.map(({ns:[a,b]})=>(key==='A'?a:key==='B'?b:b-a)/1e6).sort((a,b)=>a-b);
    const q=f=>+t[Math.floor((t.length-1)*f)].toFixed(4);out[key]=q(.5);out[key+'95']=q(.95);
  }return out;
}
await lab('both',async(page,meta)=>{
  const env=await page.evaluate(setup),sets=[];
  for(const level of [1,2])for(const mode of ['warm','AA','AB','BA']){
    const rows=await page.evaluate(timing,{packets,level,control:mode==='AA',reverse:mode==='BA'});
    sets.push({level,mode,rows});console.log(level,mode,summary(rows.slice(10)));
  }
  for(const level of [1,2])for(const control of [true,false]){
    const usable=sets.filter(s=>s.level===level&&(control?s.mode==='AA':['AB','BA'].includes(s.mode))).flatMap(x=>x.rows).filter(s=>s.frame>=10&&s.step>1);
    for(const [segment,rows]of [['all',usable],['exterior',usable.filter(x=>x.room===1)],['walk',usable.filter(x=>x.room!==1)]])stats.push({level,control,segment,...summary(rows)});
  }
  console.table(stats);save(join(out,label+'.json'),{env,meta,stats,sets});
});