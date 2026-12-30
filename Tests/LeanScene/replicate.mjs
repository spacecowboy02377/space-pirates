import assert from 'node:assert/strict';
import {run,save} from './bench.mjs';
import {pairHook} from './candidate.mjs';
import {installTiming,summarize} from './timing.mjs';

// Interleave equal-work controls with A/B on the default backend. Same camera,
// renderer, packet, damage revisions, mesh identities and render targets.
await run(process.argv[2]??'repeatD3D',async({page,dir,validate})=>{
  const out={};await page.evaluate(installTiming);
  for(const name of ['packed','range']){
    const row=await page.evaluate(async name=>{
      const {o,raf,trim,enter,emit,pairs,audit,require}=lab;
      chooseClass(true);await enter(name);emit(name,76);o.draw(1/60,false,trim);
      const fleet=Array.from(o.fleet.values());
      function draw(b){
        for(const boat of fleet)boat.damage.update=b?leanCandidate.prototype.update:leanStock.prototype.update;
        o.draw(0,false,trim);
      }
      for(let i=0;i<10;i++){await raf();draw(i%2===1);}
      const test=i=>[1,2,4,7].includes(i%8);
      const trials=await pairs(48,(b,i)=>draw(test(i)&&b));
      for(const {A,B} of trials)for(const k of ['calls','triangles','lines','points'])require(A[k]===B[k],k+' changed');
      return {audit:await audit(),test:trials.filter((_,i)=>test(i)),control:trials.filter((_,i)=>!test(i))};
    },name);
    row.audit.verified=validate(name,row.audit);assert.equal(row.audit.tick,77);assert.equal(row.audit.panels.length,20);
    row.summary={};out[name]=row;
    for(const key of ['test','control']){
      const pairs=row[key];assert.equal(pairs.filter(p=>p.order==='AB').length,12);assert.equal(pairs.filter(p=>p.order==='BA').length,12);
      const {gpu,submit}=row.summary[key]=summarize(pairs);
      console.log(name,key,'GPU A B paired savings, wins, by order',gpu.A.p50,gpu.B.p50,gpu.saved.p50,gpu.wins,gpu.AB,gpu.BA,'submit',submit.saved.p50);
    }
    save(dir,'repeat.json',out);
  }
},pairHook);
