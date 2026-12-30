import assert from 'node:assert/strict';
import {stats} from '../FleetPerf/metrics.mjs';
import {run,save,image} from './bench.mjs';
import {installTiming,summarize} from './timing.mjs';
import {pairHook} from './candidate.mjs';

// Untimed fidelity pass only: synchronize the extrapolation clock and spark RNG.
// Use each actual constructor on a new voyage, not swapped methods or a screenshot overlay.
async function witness({name,b,level}){
  const {o,cam,trim,quality,emit,selected,audit,require,raf}=lab;
  chooseClass(b);quality(level);o.reset();
  // Ocean.reset retains the previous view. The first lerp uses alpha=1, but
  // floating-point cancellation depends on the last eye. Replay that prior eye.
  if(!b)lab.beforeCut=cam.clone();else cam.copy(lab.beforeCut);
  const {tag,orbit}=selected(name),fleet=tag==='range'||tag==='packed';
  const realNow=performance.now.bind(performance);
  let now=0,seed=590381;
  const outputs=[];
  const indices=fleet?[12,14,16,18,20,22,24,26,28,30,32,34,36,38,40,42,44,46,48,50,52,54,56,58,60,62,64,66,68,70,72,74,76]:[0,0,0,0,0];
  for(const [i,t] of indices.entries()){
    await raf();now=10000+i*1000/60;
    performance.now=()=>now;
    window.sparkRandom=()=>((seed=Math.imul(1664525,seed)+1013904223>>>0)/4294967296);
    try{
      if(fleet||!i)emit(tag,t);
      if(orbit)[o.az,o.el,o.zoom]=orbit;
      now+=1;
      o.draw(1/60,false,trim);
    }finally{performance.now=realNow;delete window.sparkRandom;}
    if(i===indices.length-1||fleet&&[20,44].includes(t)){
      require([...o.fleet.values()].every(boat=>boat.damage.constructor===(b?leanCandidate:leanStock)),'wrong test class');
      const row=await audit(true);
      row.scars=Array.from(o.fx.scars,([id,item])=>[id,item.visible,item.userData.drone.visible,...item.position.toArray()]);
      row.anchors=Array.from(o.fleet,([id,boat])=>[id,Array.from(boat.damage.anchor,([k,p])=>[k,...p.toArray()]),boat.damage.inverse.toArray()]);
      delete row.total.frame;
      outputs.push(row);
    }
  }
  return outputs;
}
function installCPU(){
  const {o,r,cam,trim,raf,matrices,require,pairs}=lab;
  const stock=leanStock.prototype.update,candidate=leanCandidate.prototype.update;
  // For timings only: keep actor identities, damage revisions and GPU caches
  // identical. Candidate-created instances have the two extra pivot references.
  function select(b){for(const vessel of o.fleet.values())vessel.damage.update=b?candidate:stock;}
  lab.work=async name=>{
    chooseClass(true);await lab.enter(name);lab.emit(name,76);o.draw(1/60,false,trim);
    const count={};
    for(const key of ['A','B']){
      select(key==='B');const matrix=matrices();
      count[key]={matrix,compositions:Object.values(matrix).reduce((s,x)=>s+x.compositions,0),hidden:Object.values(matrix).reduce((s,x)=>s+x.hidden,0)};
    }
    const branches=[...o.fleet.values()],w=o.packet.world;
    const passes=()=>{for(const vessel of branches)vessel.damage.update(w,vessel.id);};
    const update=()=>o.draw(0,false,trim);
    const oldDraw=o.post.draw,oldScope=o.scopePaint;
    // Keep the same real scene traversal, excluding canvas work, GPU submission,
    // scope paint, decoder and HUD. A held frame should not advance the match.
    function batch(fn,n){const start=performance.now();for(let i=0;i<n;i++)fn();return (performance.now()-start)/n;}
    function paired(fn,n,N,aa){
      const rows=[];
      for(let i=0;i<N+6;i++){
        const row={order:i%2?'BA':'AB'};
        for(const key of row.order){select(!aa&&key==='B');row[key]=batch(fn,n);}
        if(i>=6)rows.push(row);
      }
      return {batch:n,rows};
    }
    let damage,scene,control;
    try{
      o.post.draw=scene=>scene.updateMatrixWorld();o.scopePaint=()=>{};
      damage=paired(passes,128,24,false);
      control=paired(update,32,12,true);
      scene=paired(update,32,24,false);
    }finally{o.post.draw=oldDraw;o.scopePaint=oldScope;}
    require(w===o.packet.world&&w.frame===77,'unexpected held state');
    for(let i=0;i<10;i++){await raf();select(i%2);update();}
    const full=await pairs(24,b=>{select(b);update();});
    for(const {A,B} of full)for(const k of ['calls','triangles','lines','points'])require(A[k]===B[k],k+' changed');
    return {count,damage,scene,control,full};
  };
}
function summarizeCPU({batch,rows}){
  const saved=rows.map(p=>p.A-p.B);
  return {batch,A:stats(rows.map(p=>p.A)),B:stats(rows.map(p=>p.B)),saved:stats(saved),wins:saved.filter(n=>n>0).length,
    AB:stats(saved.filter((_,i)=>rows[i].order==='AB')).p50,BA:stats(saved.filter((_,i)=>rows[i].order==='BA')).p50};
}
await run(process.argv[2]??'paired',async({page,dir,validate})=>{
  await page.evaluate(installTiming);await page.evaluate(installCPU);
  // Fill lazy material/renderer caches before the first independent voyage.
  await page.evaluate(async()=>{chooseClass(false);await lab.enter('packed');await lab.enter('cabin');await lab.enter('board');});
  const evidence={},mismatches=[];
  for(const name of ['range','packed','launch','cabin','market','deck','keel','gun','watch','board','sidearm','invasion','return','defend']){
    const rows=[];
    for(const b of [false,true]){
      const data=await page.evaluate(witness,{name,b,level:0});
      for(const a of data){
        const id=name+'-'+a.tick+'-'+(b?'B':'A');
        a.sha=image(dir,id,a.png);delete a.png;
        if(['range','packed'].includes(name)){
          a.verified=validate(name,a);assert.equal(a.panels.length,20);
          assert(a.shots>0&&a.layers.salvos.passed>0);
        }
        if(['gun','watch'].includes(name))assert(a.layers.salvos.passed>0);
        if(['board','defend','sidearm'].includes(name))assert(a.layers.grapnels.passed>0&&a.crew>=2);
        if(name==='sidearm')assert(a.layers.fencing.passed>0);
      }
      rows.push(data);
    }
    save(dir,name+'.json',rows);
    for(const [i,row] of rows[0].entries())for(const k of Object.keys(row)){
      try{assert.deepEqual(row[k],rows[1][i][k]);}catch{mismatches.push(`${name} tick ${row.tick} ${k} must match exactly`);}
    }
    console.log(name,rows[0].map(a=>`${a.tick}:${a.total.triangles}:${a.sha.slice(0,8)}`).join(' '),mismatches.filter(m=>m.startsWith(name+' ')));
  }
  for(const name of ['range','packed']){
    const raw=await page.evaluate(name=>lab.work(name),name);
    const row=evidence[name]={raw,summary:{control:summarizeCPU(raw.control),damage:summarizeCPU(raw.damage),scene:summarizeCPU(raw.scene),full:summarize(raw.full)}};
    save(dir,'work.json',evidence);
    console.log(name,'compositions',raw.count.A.compositions,raw.count.B.compositions);
    for(const [key,s] of Object.entries({...row.summary,full:row.summary.full.submit,gpu:row.summary.full.gpu}))console.log(key,'median',s.A.p50,s.B.p50,'paired saved',s.saved.p50,'wins',s.wins,'AB/BA',s.AB,s.BA);
    assert(raw.count.B.compositions<raw.count.A.compositions*.7);
    for(const metric of [row.summary.damage,row.summary.scene])assert(metric.wins>=18&&metric.AB>0&&metric.BA>0,'no stable CPU gain');
  }
  assert.deepEqual(mismatches,[]);
},pairHook);
