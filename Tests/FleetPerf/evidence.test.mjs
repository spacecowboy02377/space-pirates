import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync,existsSync} from 'node:fs';
import {join} from 'node:path';
import {evidence,sha} from './site.mjs';
import {compare,expected,stats,inspectField} from './metrics.mjs';
import {fields,markdown} from './report.mjs';

// Validate actual output, including the captured framebuffer, without opening another GPU session.
const dir=join(evidence,process.env.FLEET_PERF_RUN||'reference');
const read=name=>readFileSync(join(dir,name));
test('captured occupied combat, frame-time, GPU and replacement resources',()=>{
  assert.ok(existsSync(join(dir,'result.json')),'Run the isolated reference first');
  const report=JSON.parse(read('result.json'));
  assert.deepEqual(report.errors,[]);
  assert.deepEqual(report.warnings,[]);
  assert.equal(report.tapeSHA,sha(read('replay.tsv.gz')));
  assert.equal(report.bundleSHA,sha(read('flight.original.js')));
  assert.equal(report.rows.length,report.plan.levels.length*2);
  for(const r of report.rows){
    const n=expected(r.name,r.level);
    const trace=JSON.parse(read(r.key+'.json'));
    assert.equal(trace.frames.length,report.plan.frames*report.plan.rounds);
    assert.ok(trace.frames.every(f=>f.frameMs>0&&f.submitMs>0&&f.loaded===n&&f.triangles>0&&f.calls>0&&f.shots>0));
    assert.ok(trace.frames.every(f=>f.people===144&&f.combat===12));
    assert.ok(trace.frames.at(-1).tick>trace.frames[0].tick);
    assert.equal(stats(trace.frames.map(f=>f.frameMs)).p95,report.metrics[r.key].p95);
    for(const audit of r.audits){
      assert.equal(audit.count.visible,n);
      assert.equal(audit.count.full+audit.count.lod,n);
      assert.ok(audit.count.near&&audit.count.far);
      assert.equal(audit.glError,0);
      assert.equal(audit.rows.filter(x=>x.depthPassingDraws>0).length,n);
      assert.equal(audit.rows.filter(x=>x.sections===7&&x.triangles>0&&x.onscreen).length,n);
    }
    assert.ok(r.live.heapMiB>0&&r.live.backingMiB>0&&r.live.textures>0&&r.live.geometries>0&&r.live.programs>0);
    const png=read(r.key+'.png');
    assert.equal(png.subarray(1,4).toString(),'PNG');
    assert.equal(png.readUInt32BE(16),report.plan.width);
    assert.equal(png.readUInt32BE(20),report.plan.height);
    assert.ok(png.byteLength>30000,'empty screenshot');
  }
  for (const life of report.lifecycle){
    assert.equal(life.cycles.length,report.plan.cycles);
    for(const c of life.cycles){
      assert.equal(c.respawn.visible,12);
      assert.equal(c.replaced,12);
      assert.equal(c.empty.craft+c.empty.people+c.empty.retainedRoots,0);
    }
  }
  assert.equal(report.lifecycle.length,report.plan.levels.length);
  if(report.before) assert.equal(report.comparison.valid,true);
});

test('saved audits survive re-evaluation, and real repeat windows exercise the comparison path',()=>{
  const r=JSON.parse(read('result.json'));
  for (const row of r.rows) for (const a of row.audits) {
    assert.deepEqual(inspectField(a,row.name,row.level,{...r.plan,near:r.near,far:r.far,expect:r.expect},r.full),a.count);
  }
  if(r.plan.rounds<2) return;
  // This is a repeatability check of one build, not evidence of an LOD improvement.
  const window=i=>({...r,metrics:Object.fromEntries(r.rows.map(row=>[row.key,fields(row.windows[i])]))});
  const a=window(0),b=window(1);
  const comparison=compare(a,b);
  assert.ok(comparison.valid);
  for(const key of Object.keys(a.metrics)) {
    assert.equal(comparison.delta[key].p95.change,b.metrics[key].p95-a.metrics[key].p95);
    assert.equal(comparison.delta[key].heapMiB.before,a.metrics[key].heapMiB);
  }
  assert.match(markdown({...b,before:'same-build window 1',comparison}),/## Before \/ after/);
});
