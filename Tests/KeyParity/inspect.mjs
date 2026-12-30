// Validate, reconstruct and inspect the trace without another build.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {advertised} from './contracts.mjs';
const bytes=readFileSync(new URL('../../Evidence/KeyParity/results.json',import.meta.url));
const obj=JSON.parse(bytes);
const {cases,summary,failures}=obj;
const table=readFileSync(new URL('../../Evidence/KeyParity/cases.tsv',import.meta.url),'utf8').trimEnd().split('\n').slice(1).map(row=>row.split('\t'));
assert.deepEqual(table.map(row=>row[0]),cases.map(c=>c.id));
for(const [i,c] of cases.entries()){
  const row=table[i];
  assert.equal(c.events.length,Number(row[5]));assert.equal(c.checks.length,Number(row[6])+Number(row[7]));
  assert.equal(c.checks.filter(([,ok])=>!ok).length,+row[7]);assert.equal(c.worldParity,row[8]==='yes');
}
assert.equal(summary.cases,cases.length);
assert.equal(new Set(cases.map(c=>c.id)).size,cases.length);
assert.equal(summary.steps,cases.reduce((n,c)=>n+c.events.length,0));
assert.equal(summary.checks,cases.reduce((n,c)=>n+c.checks.length,0));
assert.equal(summary.failed,cases.reduce((n,c)=>n+c.checks.filter(([,ok])=>!ok).length,0));
assert.deepEqual(summary.divergentWorlds,cases.filter(c=>c.events.some(e=>!e.equal)).map(c=>c.id));
assert.deepEqual(summary.controls,[...advertised].sort());
assert.deepEqual(failures.map(f=>[f.id,f.what]),cases.flatMap(c=>c.checks.filter(([,ok])=>!ok).map(([s])=>[c.id,s])));
const entered=new Set();
const selected=process.argv.slice(2);
for(const k of selected)assert(['--first','--failures'].includes(k)||cases.some(c=>c.id===k),'unknown case: '+k);
if(selected.includes('--failures'))for(const f of failures){
  const {id,what,step,observed,...data}=f;
  const fields=['press','order','room','viewDeck','slot','frame','x','z','kind','tab','focus','lock','strip','holdLit','docked','nav','trim','shots','ammo','notice'];
  console.log(id,step,what,JSON.stringify(observed?observed.map(a=>Object.fromEntries(fields.map(k=>[k,a[k]]))):data));
}
for(const c of cases){
  let n=c.initial;
  const verbose=selected.includes(c.id);
  if(verbose)console.log(c.id,'initial',JSON.stringify(n));
  for(const [i,e] of c.events.entries()){
    if(!n.menu){for(const key of e.keys)entered.add(key);if(e.mouse)entered.add(e.mouse==='wheel'?'Wheel':'Right-drag');}
    n={...n,...e.unityDelta};const w={...n,...e.webOverrides};
    if(verbose || (selected.includes('--first')&&c.differingSteps[0]===i+1)){
      const difference=Object.fromEntries(Object.keys(e.webOverrides).filter(k=>k!=='active'&&(k!=='pose'||c.id.startsWith('camera.'))).map(k=>[k,[n[k],w[k]]]));
      console.log(c.id,i+1,e.keys.join('+')||e.click||e.mouse||'up',e.ms,'ms',n.press,n.order,verbose?JSON.stringify(e.unityDelta):'',JSON.stringify(difference),e.equal?'':'WORLD DIFF');
    }
  }
}
assert.deepEqual([...entered].sort(),summary.controls,'key exercised only while blocked');
console.log('results.json sha256:',createHash('sha256').update(bytes).digest('hex'));
const group=prefix=>{const selected=cases.filter(c=>c.id.startsWith(prefix));return {cases:selected.length,checks:selected.flatMap(c=>c.checks).length,red:selected.filter(c=>c.checks.some(([,ok])=>!ok)).length};};
console.log(JSON.stringify({controls:entered.size,cases:summary.cases,steps:summary.steps,checks:summary.checks,pass:summary.checks-summary.failed,fail:summary.failed,failedCases:new Set(failures.map(f=>f.id)).size,worldDiffs:summary.divergentWorlds,matchingWorlds:summary.cases-summary.divergentWorlds.length,sourceHashes:Object.keys(obj.hashes).length,pause:group('pause.'),fresh:group('fresh.'),burst:group('burst.'),guest:group('guest.')}));
