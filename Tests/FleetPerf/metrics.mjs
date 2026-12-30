import assert from 'node:assert/strict';

export function stats(values) {
  assert.ok(values.length && values.every(Number.isFinite),'No finite samples');
  const list=[...values].sort((a,b)=>a-b);
  const q=p=>list[Math.ceil(p*list.length)-1];
  return {n:list.length,mean:list.reduce((a,b)=>a+b,0)/list.length,min:list[0],p50:q(.5),p95:q(.95),p99:q(.99),max:list.at(-1)};
}

export const expected=(name,level)=>name==='packed'?12:level===0?8:10;

export function inspectField(probe,name,level,options,full) {
  const {expect,width,height,near,far}=options;
  const issues=[];
  if (probe.level!==level || probe.post!==level || probe.shadows!==(level>0)) issues.push('quality/post/shadow mismatch');
  for(const key of ['viewport','buffer']) if(probe[key][0]!==width || probe[key][1]!==height) issues.push(`${key} is ${probe[key].join('x')}`);
  const result={loaded:0,visible:0,full:0,lod:0,near:0,far:0,issues};
  const ids=new Set();
  for (const row of probe.rows) {
    ids.add(row.id);
    const wanted=row.range<=(level?1000:640);
    if(row.loaded) result.loaded++;
    if(row.loaded!==wanted) issues.push(`cull #${row.id}: ${row.loaded?'retained':'dropped'} at ${row.range.toFixed(1)} m`);
    if(!wanted) continue;
    const fraction=row.triangles/full[row.design];
    if(!row.onscreen || !row.loaded || row.sections!==7 || !(fraction>=.02)) {
      issues.push(`missing/incomplete #${row.id}: ${row.triangles} triangles, ${row.sections}/7 parts`);
      continue;
    }
    if(row.depthPassingDraws===0) {
      issues.push(`no depth-passing hull draws for #${row.id} (${row.unresolved??0} queries unresolved)`);
      continue;
    }
    result.visible++;
    // Full + distant simultaneously is only ~7% above the full GLB. Allow
    // accessories such as ion plumes, but do not count this double draw as full.
    const kind=fraction>=.95&&fraction<=1.05?'full':fraction>=.045&&fraction<=.115?'lod':'unknown';
    if(kind==='unknown') issues.push(`unexpected triangle count for #${row.id}: ${row.triangles}`);
    else result[kind]++;
    if(row.distance<=near) result.near++;
    if(row.distance>=far) result.far++;
    if((expect==='full'||row.distance<=near) && kind!=='full') issues.push(`full detail expected for #${row.id}`);
    if(expect==='lod' && row.distance>=far && kind!=='lod') issues.push(`LOD expected for #${row.id} at ${row.distance.toFixed(1)} m`);
  }
  const n=expected(name,level);
  if(ids.size!==12 || result.loaded!==n || result.visible!==n) issues.push(`cull: expected ${n}/12; loaded ${result.loaded}, visible ${result.visible}`);
  if(!result.near || !result.far || result.full+result.lod!==n) issues.push('incomplete near/distant quality count');
  return result;
}

const leakBudget={heapMiB:4,backingMiB:2,geometries:0,textures:0,programs:1};
export function drift(cycles) {
  const issues=[],delta={};
  for(const [key,budget] of Object.entries(leakBudget)) {
    const diff=cycles.at(-1).empty[key]-cycles[0].empty[key];
    delta[key]=diff;
    if(!Number.isFinite(diff)||diff>budget) issues.push(`retained ${key}: ${diff} (budget +${budget})`);
  }
  return {delta,issues};
}

export function assertMatch(before,after) {
  for(const key of ['schema','tapeSHA','plan','browser','gpu','probeSHA']) {
    assert.ok(before[key]!=null,`Missing ${key}`);
    assert.deepEqual(after[key],before[key],`Incompatible ${key}; retake the reference`);
  }
  assert.deepEqual(after.full,before.full,'The full-detail GLB triangle budgets changed');
}

// Alert only above both relative and absolute noise floors. Counts here are renderer
// resources, NOT estimated VRAM. An increase in an intentional cache needs review too.
const limits={frameMean:[.10,1],p50:[.12,1.5],p95:[.15,2],p99:[.25,4],submitP95:[.15,1],
  calls:[.10,20],triangles:[.10,5000],heapMiB:[.15,6],backingMiB:[.15,6],geometries:[.15,25],
  textures:[.15,8],programs:[.15,5],gpuP95:[.15,1],liveHeapMiB:[.15,8],liveBackingMiB:[.15,8]};

export function compare(before,after) {
  assertMatch(before,after);
  const delta={},regressions=[];
  assert.deepEqual(Object.keys(after.metrics).sort(),Object.keys(before.metrics).sort(),'Workload set changed');
  for (const [name,base] of Object.entries(before.metrics)) {
    delta[name]={};
    for(const [key,a] of Object.entries(base)) {
      const b=after.metrics[name][key];
      if(key==='gpuP95' && (a===null || b===null)) { delta[name][key]=null; continue; }
      assert.ok(Number.isFinite(a)&&Number.isFinite(b),`Missing ${name}.${key}`);
      const change=b-a;
      const percent=a?100*change/a:null;
      delta[name][key]={before:a,after:b,change,percent};
      const budget=limits[key];
      if(budget && change>Math.max(a*budget[0],budget[1])) regressions.push(`${name}.${key}: ${a.toFixed(2)} -> ${b.toFixed(2)}`);
    }
  }
  return {valid:!before.warnings.length&&!after.warnings.length,delta,regressions,limits};
}
