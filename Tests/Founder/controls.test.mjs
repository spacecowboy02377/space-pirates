// Negative controls only touch an in-memory copy of a completed two-crew recording.
import assert from 'node:assert/strict';
import {existsSync,readFileSync,readdirSync} from 'node:fs';
import {join} from 'node:path';
import test from 'node:test';
import {root,split,air} from './verify.mjs';

function latest(){
  for(const dir of readdirSync(root).sort().reverse()){
    const file=join(root,dir,'match.json');if(!dir.startsWith('run-')||!existsSync(file))continue;
    const r=JSON.parse(readFileSync(file,'utf8'));
    if(r.result==='PASS'&&r.views['air-log'])return r;
  }
  assert.fail('Run node Playtest/qa/founder.mjs first');
}
const recording=latest();
test('real two-way fight passes',()=>{split(recording);air(recording);});
function reject(title,check,mutate){
  test(title,()=>{
    const copy=structuredClone(recording);mutate(copy);
    assert.throws(()=>check(copy),assert.AssertionError);
  });
}
reject('missing Stage-J identity',split,r=>{delete r.hashes['SolarCutthroats.dll'];});
reject('missing visible winner notice',split,r=>{r.views['split-loss'].host.log='';});
reject('victim loses reserve before split',split,r=>{r.views['split-loss'].rival.air=0;});
reject('duplicate salvage signal on peer',air,r=>{
  const e=r.trace.rival.events;e.push(e.find(x=>x.text==='Salvaged Keelwing'));
});
reject('lost time at positive reserve',air,r=>{r.views['air-zero'].host.loss='premature loss';});
reject('incorrect debit while unattended',air,r=>{
  r.trace.host.samples.find(s=>s.leaks===1&&s.pressure===0).air-=1;
});
reject('bad ship claims despite a correct voyage log',air,r=>{
  const samples=r.trace.rival.samples;
  samples.find(s=>s.cargo===32).claims=0;
});
reject('no personal loss in the voyage log',air,r=>{r.views['air-log'].host.choices='';});
reject('reusing the wreck as a fresh ship',air,r=>{r.views['air-back'].host.ownCode=r.views['air-loss'].host.ownCode;});
