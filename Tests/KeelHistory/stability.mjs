// Static jitter, a stall on a live moving frame and an isolated temporal-pass
// timer. The latter repeats the same matched stock buffers, never its own output.
import {lab,out,save,tape} from './lab.mjs';
import {setup} from './start.mjs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
const label=process.argv[2]||'stability';assert(/^[\w-]+$/.test(label));
async function hold({level,packets}){
  const {o,p,b,r,gl,w,h,ok,px,reset,check,push,scene,camera}=window.lab;
  const ext=gl.getExtension('EXT_disjoint_timer_query_webgl2');ok(ext,'timer');
  const raf=()=>new Promise(fn=>requestAnimationFrame(fn));
  reset(level,88,30,54);const stable=[],timing=[];
  const stats=(a,b)=>{
    let changed=0,ge8=0,peak=0,rss=0;
    for(let i=0;i<a.length;i+=4){let d=0;for(let j=0;j<3;j++){
      const delta=Math.abs(a[i+j]-b[i+j]);rss+=delta*delta;d=Math.max(d,delta);
    }if(d)changed++;if(d>=8)ge8++;peak=Math.max(peak,d);}
    return {changed,ge8,peak,rms:Math.sqrt(rss/(w*h*3))};
  };
  async function bench(snap){
    const a=p.taa,c=b.taa,target=p.b.clone(),oldA={...a.uniforms},oldC={...c.uniforms};
    Object.assign(a.uniforms,{previous:{value:snap.before}});Object.assign(c.uniforms,a.uniforms);
    const batch=24,items=[];gl.getParameter(ext.GPU_DISJOINT_EXT);
    function draw(mat){mat.uniformsNeedUpdate=true;for(let i=0;i<batch;i++)p.pass(target,mat);}
    try{
      draw(a);draw(c);gl.flush();await raf();
      for(let k=0;k<48;k++){
        const aa=k%3===0,reverse=k%2===1,ns=[];
        const entry={frame:snap.frame,aa,reverse,ns};timing.push(entry);
        for(const j of reverse?[1,0]:[0,1]){
          const q=gl.createQuery();gl.beginQuery(ext.TIME_ELAPSED_EXT,q);draw(j&&!aa?c:a);gl.endQuery(ext.TIME_ELAPSED_EXT);items.push([entry,j,q]);
        }
        if(k%6===5){gl.flush();await raf();}
      }
      let left=360;gl.flush();while(!gl.getQueryParameter(items.at(-1)[2],gl.QUERY_RESULT_AVAILABLE)){ok(--left>0,'timer timeout');await raf();}
      ok(!gl.getParameter(ext.GPU_DISJOINT_EXT),'GPU disjoint');
      for(const [e,j,q]of items){ok(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'incomplete');e.ns[j]=gl.getQueryParameter(q,gl.QUERY_RESULT)/batch;ok(e.ns[j]>0,'query zero');gl.deleteQuery(q);}
    }finally{
      Object.assign(a.uniforms,oldA);Object.assign(c.uniforms,oldC);a.uniformsNeedUpdate=c.uniformsNeedUpdate=true;r.setRenderTarget(null);target.dispose();
    }
  }
  for(let i=0;i<=142;i++){
    if(i>=10&&i<30){o.az-=2;o.el+=1.15;}
    if(i===102){o.az=85;o.el=55;o.zoom=56;}
    const snap=push(i,i%2===0?packets[i/2]:null,1/60,i>=112&&i<120);if(p.step===1)b.step=0;b.draw(scene,camera,1/60);
    if([28,45,142].includes(i))await bench(snap);
  }
  // Drop the existing histories with a genuine >90 ms delta; then hold the
  // actual broken hull, effects and camera stationary through four jitter cycles.
  let first,second;
  for(let j=0;j<=32;j++){
    const dt=j?1/60:.12;p.draw(scene,camera,dt);const a=px();b.draw(scene,camera,dt);const c=px();
    const x=p.taa.uniforms,y=b.taa.uniforms;
    ok(x.hold.value===y.hold.value&&x.shutter.value===y.shutter.value&&x.hold.value===(j?1:0)&&!!x.shutter.value===!!j&&p.last.equals(b.last),'stall or jitter');
    stable.push({j,hold:x.hold.value,shutter:x.shutter.value,jitter:p.last.toArray(),ab:stats(a,c),aa:j&&stats(first,a),bb:j&&stats(second,c)});
    first=a;second=c;
  }
  check();return {level,stable,timing};
}
function summary(items){
  const out={n:items.length};for(const key of ['A','B','delta']){
    const t=items.map(({ns:[a,b]})=>(key==='A'?a:key==='B'?b:b-a)/1e6).sort((a,b)=>a-b);
    const q=f=>+t[Math.floor((t.length-1)*f)].toFixed(5);out[key]=q(.5);out[key+'95']=q(.95);
  }return out;
}
await lab('both',async(page,meta)=>{
  const env=await page.evaluate(setup),sets=[],stats=[];
  for(const level of [1,2]){
    const result=await page.evaluate(hold,{level,packets:tape().slice(0,72)});sets.push(result);
    for(const frame of [28,45,142])for(const aa of [true,false])stats.push({level,frame,aa,...summary(result.timing.filter(x=>x.frame===frame&&x.aa===aa))});
    console.log(level,result.stable.map(s=>s.ab.ge8),result.stable.at(-1));
  }
  console.table(stats);save(join(out,label+'.json'),{env,meta,sets,stats});
  for(const s of sets){assert.equal(s.stable[0].ab.changed,0);assert.equal(new Set(s.stable.map(x=>x.jitter.join())).size,8);for(const f of s.stable.slice(1))assert(f.ab.ge8<=5&&f.bb.rms<=f.aa.rms+.005,'stationary flicker');}
});