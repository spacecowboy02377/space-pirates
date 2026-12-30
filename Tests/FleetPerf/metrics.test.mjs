import test from 'node:test';
import assert from 'node:assert/strict';
import {stats, inspectField, drift, compare, assertMatch} from './metrics.mjs';

test('nearest-rank tails retain hitches and rates use elapsed time',()=>{
  const times=[100,...Array(19).fill(10)];
  const s=stats(times);
  assert.deepEqual([s.n,s.p50,s.p95,s.p99,s.max,s.mean],[20,10,10,100,100,14.5]);
  assert.equal(times[0],100);
  assert.throws(()=>stats([1,NaN]));
  assert.throws(()=>stats([]));
});

test('active high/low quality requires actual visible hull submissions, not fleet.size',()=>{
  const probe={level:0,post:0,shadows:false,viewport:[1280,720],buffer:[1280,720],
    rows:Array.from({length:12},(_,i)=>({id:i+1,design:2,range:i<8?50+i*73:760+(i-8)*200,
      distance:i*73+102,loaded:i<8,onscreen:i<8,triangles:i<4?145854:i<8?10596:0,sections:i<8?7:0}))};
  const opts={expect:'lod',width:1280,height:720,near:170,far:350};
  const check=()=>inspectField(probe,'range',0,opts,{2:145854});
  assert.deepEqual(check().issues,[]);
  assert.equal(check().lod,4);
  probe.rows[7].depthPassingDraws=0;
  assert.match(check().issues.join(),/depth/i);
  probe.rows[7].depthPassingDraws=1;
  probe.rows[7].triangles=0;
  assert.match(check().issues.join(),/missing|incomplete/i);
  probe.rows[7].triangles=145854;
  assert.match(check().issues.join(),/LOD/);
  probe.rows[7].triangles=10596;
  probe.rows[0].triangles=145854+10596;
  assert.match(check().issues.join(),/unexpected triangle count/,'simultaneous near and LOD meshes');
  probe.rows[0].triangles=145854;
  probe.rows[8].loaded=true;
  assert.match(check().issues.join(),/cull/i);
  probe.level=1;
  assert.match(check().issues.join(),/quality/i);
});

test('post-GC growth is compared after first full replacement, not to prewarm',()=>{
  const cycles=[1,2,3,4].map(i=>({empty:{heapMiB:10+i*3,backingMiB:4,geometries:i+500,textures:50,programs:10}}));
  assert.equal(drift(cycles).delta.heapMiB,9);
  assert.ok(drift(cycles).issues.length>=2);
  assert.deepEqual(drift(cycles.map(()=>cycles[0])).issues,[]);
});

test('refuse mismatched workloads or renderers and do not pass a faster, culled run',()=>{
  const common={schema:1,tapeSHA:'fixture',plan:{width:1280,height:720,frames:120,levels:[0,1]},browser:'test',gpu:'test',probeSHA:'fixture'};
  assert.doesNotThrow(()=>assertMatch(common,{...common}));
  for(const patch of [{tapeSHA:'other'},{gpu:'other'},{probeSHA:'other'},{plan:{...common.plan,width:900}}])
    assert.throws(()=>assertMatch(common,{...common,...patch}));
  const m={p50:10,p95:20,p99:30,frameMean:12,submitP95:6,calls:700,triangles:2000000,
    heapMiB:40,backingMiB:80,geometries:300,textures:50,programs:15};
  const before={...common,metrics:{packed:m},warnings:[]};
  const after={...before,metrics:{packed:{...m,p95:28,heapMiB:75,triangles:800000}}};
  const result=compare(before,after);
  assert.equal(result.delta.packed.triangles.percent,-60);
  assert.ok(result.regressions.length>=2);
  assert.equal(compare(before,{...before,warnings:['culled #3']}).valid,false);
  assert.throws(()=>assertMatch({...common,full:{2:145854}},{...common,full:{2:10596}}));
});
