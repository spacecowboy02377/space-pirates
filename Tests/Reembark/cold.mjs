// Same tape, two cold starts. Change only whether Cancel's pending asset settles
// before retry, or while the retry is at market. No replacement assets or clocks.
import assert from 'node:assert/strict';
import {join} from 'node:path';
function watch(){
  const bind=bench.bind;
  bench.bind=o=>{
    const prepare=o.prepare,load=o.yard.load;
    const log=bench.cold={issued:0,loads:0,finished:[]};
    // Isolate first-asset rejection on a receiver with no renderer or active voyage.
    bench.rejectRetry=async()=>{
      let loads=0;
      const isolated=Object.assign(Object.create(Object.getPrototypeOf(o)),{yard:{load:async()=>{throw Error('fixture-'+(++loads));}}});
      const start=()=>prepare.call(isolated,()=>{});
      const pair=await Promise.allSettled([start(),start()]),again=await Promise.allSettled([start()]);
      return {loads,reasons:[...pair,...again].map(r=>r.reason?.message)};
    };
    o.yard.load=function(...a){log.loads++;return load.apply(this,a);};
    o.prepare=function(...a){
      const call=++log.issued,promise=prepare.apply(this,a);
      promise.then(()=>log.finished.push({call,at:performance.now(),market:o.market.id,children:o.scene.children.length,packet:!!o.packet}));
      return promise;
    };
    bench.roots=old=>{
      const present=o.scene.children.map(c=>c.id),previous=o.scene.children.find(c=>c.id===old);
      return {children:present,market:o.market.id,marketVisible:o.market.visible,oldMarket:!!previous,oldVisible:!!previous?.visible,
        wreckWitnesses:o.wreckage.witnesses?.size,packet:!!o.packet,game:!document.querySelector('#game').hidden,log};
    };
    return bind(o);
  };
}
export async function exercise(page,groups,checkpoint,out){
  const arm=async overlap=>{
    const r={overlap};await page.evaluate(watch);
    let release;const gate=new Promise(ok=>release=ok);
    let requests=0;
    const match='**/hull/cabin.json';
    await page.route(match,async route=>{if(++requests===1)await gate;await route.fallback();});
    const step=async (tag,key)=>{
      const row=groups.find(g=>g.route===tag).rows.findLast(s=>s.step===key),host=tag==='host';
      return page.evaluate(data=>bench.step(data),{...row,tag,name:'Pilot 1',mode:host?'host':'solo',design:host?5:2,raid:false});
    };
    const settled=n=>page.waitForFunction(n=>bench.cold.finished.length===n,n,{timeout:60000});
    try{
      await page.click('[data-design="5"]');await Promise.all([page.waitForRequest(match),page.click('#launch')]);
      await page.waitForFunction(()=>bench.cold?.loads===1);
      await page.click('#loading button');r.cancel=await page.evaluate(()=>({ui:bench.ui(),ops:bench.ops()}));
      assert(r.cancel.ui.menu&&!r.cancel.ui.game&&!r.cancel.ui.loading&&!r.cancel.ui.disabled);
      assert.deepEqual(r.cancel.ops.map(m=>m.op),['stop']);
      if(!overlap){release();await settled(1);}
      const retry=step('free','launch');
      if(overlap){
        await page.waitForFunction(()=>bench.cold.issued===2);
        if(await page.evaluate(()=>bench.cold.loads===1))release(); // Shared startup: no independent second fetch.
      }
      r.launch=await retry;assert.equal(r.launch.design,2);
      await step('free','dock');r.market=await step('free','market');assert(r.market.world.market);
      r.before=await page.evaluate(()=>bench.roots(null));release();await settled(2);
      r.settled=await page.evaluate(id=>bench.roots(id),r.before.market);
      await step('free','forward');await step('free','still');
      r.watched=await page.evaluate(()=>bench.remember());r.exit=await page.evaluate(()=>bench.finish());
      r.menu=await checkpoint(true);r.post=await page.evaluate(id=>bench.roots(id),r.before.market);
      r.next=await step('host','launch');assert.equal(r.next.design,5);
      await page.screenshot({path:join(out,overlap?'retry-05.png':'control-05.png')});
      await page.evaluate(()=>bench.remember());await page.evaluate(()=>bench.finish());
      r.nextMenu=await checkpoint(true);r.final=await page.evaluate(id=>bench.roots(id),r.before.market);
      r.ops=await page.evaluate(()=>bench.ops());r.requests=requests;
      assert.deepEqual(r.ops.filter(x=>x.op==='start').map(x=>x.design),[2,5]);
      assert.equal(r.ops.filter(x=>x.op==='stop').length,2);
      console.log(overlap?'Immediate retry':'Settled retry',JSON.stringify({requests,log:r.final.log,roots:r.final.children.length,orphanVisible:r.final.oldVisible}));
      return r;
    }finally{release();await page.unroute(match);}
  };
  const control=await arm(false);await page.reload();const immediate=await arm(true);
  const rejection=await page.evaluate(()=>bench.rejectRetry());
  return {control,immediate,rejection};
}
export function verify({control,immediate,rejection}){
  assert.equal(control.final.log.loads,1);assert(!control.final.oldVisible);
  for(const row of [control,immediate])for(const menu of [row.post,row.final]){
    if(menu.wreckWitnesses!==undefined)assert.equal(menu.wreckWitnesses,0,'Held per-voyage wreck witnesses');
  }
  for(const k of ['menu','nextMenu']){
    assert.deepEqual(control[k].alive,[]);assert.deepEqual(immediate[k].alive,[]);
    assert.equal(immediate[k].world.sceneChildren,control[k].world.sceneChildren,'Cold retry left duplicate scene roots');
  }
  assert(control.before.packet&&control.settled.packet&&immediate.before.packet&&immediate.settled.game);
  assert(immediate.settled.packet,'Cancelled prepare reset the successful retry');
  assert(!immediate.final.oldVisible,'Stale market still visible after switching hull');
  assert.equal(immediate.before.market,immediate.settled.market);
  assert.equal(immediate.final.log.loads,1);assert.equal(immediate.requests,1);
  assert.deepEqual(immediate.final.log.finished.map(f=>f.call),[1,2,3]);
  assert.deepEqual(rejection,{loads:2,reasons:['fixture-1','fixture-1','fixture-2']});
}
