// Replay evidence only. No staged executable is launched and no save is read.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync,readdirSync,statSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {isDeepStrictEqual as same} from 'node:util';
const root=fileURLToPath(new URL('../../',import.meta.url));
const dir=join(root,'Evidence/Mooring'), builds=join(root,'Evidence/Builds');
const stageName=/^Stage-[\w-]+$/;
const latest=()=>readdirSync(builds).filter(x=>stageName.test(x)&&['SolarCutthroats.dll','flight-build.json'].every(file=>statSync(join(builds,x,file),{throwIfNoEntry:false})?.isFile())).sort((a,b)=>statSync(join(builds,b,'SolarCutthroats.dll')).mtimeMs-statSync(join(builds,a,'SolarCutthroats.dll')).mtimeMs)[0];
const name=process.argv[2]||latest();assert(stageName.test(name),'missing staged player');
const digest=p=>createHash('sha256').update(readFileSync(p)).digest('hex');
const checked=new Map(),files={};
function load(id){
  const p=join(dir,id+'.json'), o=JSON.parse(readFileSync(p));
  assert.equal(o.label,id);files[id]=digest(p);
  for(const [path,sha] of Object.entries(o.inputs)){
    if(!checked.has(path))checked.set(path,digest(join(root,path)));
    assert.equal(checked.get(path),sha,'stale input in '+id+': '+path+'; rerun affected checks');
  }
  if(o.rows){
    assert.equal(o.rows.length,o.summary.probes);
    assert.equal(o.rows.filter(x=>x.faults.length).length,o.summary.affected);
    const totals={};
    for(const r of o.rows)for(const fault of r.faults){const line=totals[fault]??={count:0,first:r.id};line.count++;}
    assert.deepEqual(totals,o.summary.issues);assert.equal(Object.keys(totals).length,o.summary.findings);
  }
  return o;
}
const stage=load(name), source=load('source'), preview=load('candidate');
assert.deepEqual(stage.rings,source.rings);assert.deepEqual(stage.rings,preview.rings);
assert.deepEqual(stage.summary,source.summary,'staged UX differs from checked-out source');
assert.equal(preview.summary.findings,0);assert.equal(preview.rows.length,source.rows.length);
for(const [f,hash] of Object.entries(source.inputs))assert.equal(preview.inputs[f],hash,'preview base: '+f);
const counts={accepted:0,refused:0,exact99:0,exact100:0,changedMerchantEdges:0,quarantines:0,homeOrdersReleased:0};
const cues={},otherDifferences={};
for(const [i,a] of stage.rows.entries()){
  const b=source.rows[i], c=preview.rows[i];
  assert.equal(b.id,a.id);assert.equal(c.id,a.id);assert.equal(b.frame,a.frame);assert.equal(c.frame,a.frame);
  // The unreleased source can have different weapon readiness text. Compare it too, but
  // segregate non-market weapon text from the spatial and merchant parity requirement.
  if(a.kind==='dock' && a.screen.readiness!==b.screen.readiness){
    const delta=a.screen.readiness.split('   /')[0]+' -> '+b.screen.readiness.split('   /')[0];
    otherDifferences[delta]=(otherDifferences[delta]??0)+1;
    assert.equal(a.screen.readiness.split('   /').slice(1).join('/'),b.screen.readiness.split('   /').slice(1).join('/'));
    assert.deepEqual({...a,screen:{...a.screen,readiness:b.screen.readiness}},b,a.id+' stage vs source');
  }else assert.deepEqual(a,b,a.id+' stage vs source');
  assert.equal(c.screen.signal,a.screen.signal);assert.equal(c.after.signal,a.after.signal);
  assert.equal(c.after.docked,a.after.docked);assert.equal(c.after.room,a.after.room);
  const expectedAfter=a.faults.includes('stale-key-only-names-vendor')?{...a.after,toast:c.after.toast}:a.after;
  if(a.kind==='dock'){
    assert.deepEqual(c.info,a.info);assert.deepEqual(c.position,a.position);assert.equal(c.speed,a.speed);
    const signal=a.screen.signal;cues[signal]=(cues[signal]??0)+1;
    assert.equal(signal==='Clear',a.info.accepted);assert.equal(a.after.docked,a.info.accepted);
    counts[a.info.accepted?'accepted':'refused']++;
    if(a.id.includes('/axis/')){const r=Number(a.id.split('/')[3]);assert.equal(a.info.range,r);counts['exact'+r]++;}
    if(a.info.corrupt)counts.quarantines++;
    else for(const k of ['credits','cargo','gold','ammo','speed'])assert.equal(c.after[k],a.after[k],a.id+' '+k);
  }else if(a.kind==='shop'){
    assert.equal(c.x,a.x);assert.equal(c.z,a.z);
    if(!same(a.info,c.info)){
      assert(a.faults.includes('stall-inclusive-edge')&&!a.info.accepted&&c.info.accepted&&a.info.inside,a.id);
      counts.changedMerchantEdges++;
    }else assert.deepEqual(c.after,expectedAfter,a.id);
  }else if(a.kind==='fleet' && a.info.target===-1 && a.after.order!==c.after.order){
    assert.equal(c.after.order,0);counts.homeOrdersReleased++;
  }else assert.deepEqual(c.after,expectedAfter,a.id);
}
const adjacent={};
for(const suite of ['Berth','ShopActions','TradeAudit','FirstWatch']){
  const audit=load('candidate-'+suite);assert(audit.runs.length>0&&audit.runs.every(r=>r.exit===0));
  assert.equal(audit.inputs['Tests/Mooring/preview.patch'],preview.inputs['Tests/Mooring/preview.patch']);
  adjacent[suite]=audit.runs.map(r=>r.output.trim().split(/\r?\n/).at(-1));
}
const comparison={stage:name,probes:stage.rows.length,sourceSpatialParity:true,rawFramesIdentical:stage.framesSha256===source.framesSha256,
  unrelatedReadinessDifferences:otherDifferences,counts,cues,rings:stage.rings,affected:stage.summary.affected,issues:stage.summary.issues,
  candidateAffected:preview.summary.affected,adjacent,sha256:files};
writeFileSync(join(dir,'comparison.json'),JSON.stringify(comparison,null,2)+'\n');
console.log(name,'vs source: spatial parity;',stage.rows.length,'cases,',stage.summary.affected,'flagged; private preview clean.');
console.log({counts,cues,otherDifferences,adjacent});
