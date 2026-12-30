import assert from 'node:assert/strict';
import {join} from 'node:path';
import {readFileSync} from 'node:fs';
import {sha} from '../FleetPerf/site.mjs';
import {output} from './inputs.mjs';
import {summarize} from './timing.mjs';
import {stats} from '../FleetPerf/metrics.mjs';

// Offline verification of the delivered evidence, no GPU or browser required.
const dir=process.argv[2]??'matchedVK';
const read=(folder,file)=>readFileSync(join(output,folder,file));
const json=(folder,file)=>JSON.parse(read(folder,file+'.json'));
const baseline=json(dir,'inputs');
assert.match(baseline.environment.gpu,/Vulkan/);assert.equal(baseline.environment.samples,4);
for(const folder of [dir,'survey','settings','settingsVK','surfaces','baseline','baselineVK','precision','precisionGL','precisionVK','repeatD3D']){
  const inputs=json(folder,'inputs'),status=json(folder,'status');
  assert.equal(inputs.provenance.checkedFiles,75);assert.equal(status.resources,Object.keys(inputs.hashes).length);assert.deepEqual(status.errors,[]);
  for(const k of ['manifest','staged','dll','tape','published'])assert.deepEqual(inputs.provenance[k],baseline.provenance[k]);
  assert.deepEqual(inputs.hashes,baseline.hashes);
}
const precision=Object.values(json('precisionVK','precision')).flat();assert.equal(precision.length,16);
for(const p of precision)assert(p.encode&&!p.sameFrame.count&&!p.redraw.count&&!p.rAF?.count);
let checked=0;
const names=['range','packed','launch','cabin','market','deck','keel','gun','watch','board','sidearm','invasion','return','defend'];
for(const name of names){
  const [a,b]=json(dir,name);assert.deepEqual(a,b);
  assert.deepEqual(a.map(r=>r.tick),['range','packed'].includes(name)?[21,45,77]:['gun','watch'].includes(name)?[6]:[1]);
  if(['range','packed'].includes(name))for(const [i,row] of a.entries()){
    assert.equal(row.verified.visible,name==='range'?8:12);assert.equal(row.verified.full,4);
    assert.equal(row.fov,51);assert(row.shots>0);
    assert(row.rows.filter(r=>r.loaded).every(r=>r.sections===7&&r.depthPassingDraws>0));
    if(i)for(const [id,key,version]of row.panels){
      const last=a[i-1].panels.find(([p,k])=>p===id&&k===key);
      assert(last&&last[2]<version,'curtain must still animate: '+key);
    }
  }
  if(['gun','watch'].includes(name))assert(a[0].layers.salvos.passed>0&&a[0].shots>0);
  if(['board','defend','sidearm'].includes(name))assert(a[0].crew>=2&&a[0].layers.grapnels.passed>0);
  if(name==='sidearm')assert(a[0].layers.fencing.passed>0);
  for(const row of a){
    for(const letter of ['A','B'])assert.equal(sha(read(dir,`${name}-${row.tick}-${letter}.png`)),row.sha);
    assert.equal(row.level,0);assert.equal(row.glError,0);assert.equal(row.shadows,false);
    assert.deepEqual(row.buffer,[1280,720]);
    if(row.verified){assert.deepEqual(row.verified.issues,[]);assert.equal(row.panels.length,20);assert(row.layers.salvos.passed>0);}
    checked++;
  }
}
assert.equal(checked,18);
const work=json(dir,'work');
for(const [key,{raw,summary}]of Object.entries(work)){
  assert.deepEqual(summarize(raw.full),summary.full);assert.equal(raw.full.length,24);
  for(const pair of raw.full)for(const k of ['calls','triangles','points','lines'])assert.equal(pair.A[k],pair.B[k]);
  for(const k of ['damage','scene']){
    const diffs=raw[k].rows.map(row=>row.A-row.B);assert.equal(diffs.length,24);
    assert.deepEqual(summary[k].saved,stats(diffs));assert(diffs.filter(v=>v>0).length>=18);
    assert(summary[k].AB>0&&summary[k].BA>0);
  }
  const count=raw.count;assert(count.B.compositions<.7*count.A.compositions);
  console.log(key,'matrix work saved %',100*(1-count.B.compositions/count.A.compositions),'update ms saved',summary.scene.saved.p50,'GL submit ms saved',summary.full.submit.saved.p50);
}
console.log('Verified',checked,'identical A/B PNG pairs plus camera, game, ship, effect and timing checks.');
