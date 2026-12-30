// Re-evaluate the saved runs and match their uninstrumented binaries. No browser,
// network or game process. Pass --save once to write the machine-readable digest.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync,existsSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {spawnSync} from 'node:child_process';
import {apply} from './proposal.mjs';
import {install} from './probe.mjs';
import {inspectAttributes} from './attributes.mjs';
const dir=fileURLToPath(new URL('.',import.meta.url)),root=resolve(dir,'../..');
const area=join(root,'Evidence/Reembark'),stage=join(root,'Evidence/Builds/Stage-L');
const sha=x=>createHash('sha256').update(x).digest('hex');
const read=(label,file='result.json')=>JSON.parse(readFileSync(join(area,label,file)));
const original=readFileSync(join(stage,'Flight/flight.js'),'utf8');
const hashes={stock:sha(original),proposal:sha(apply(original)),lists:sha(apply(original,false,true)),
  dll:sha(readFileSync(join(stage,'SolarCutthroats.dll'))),diff:sha(readFileSync(join(dir,'release-on-leave.diff'))),
  archive:sha(readFileSync(join(area,'stage-src.json.gz'))),probe:sha(install.toString()),fxProbe:sha(inspectAttributes.toString())};
assert.equal(new Set([hashes.stock,hashes.proposal,hashes.lists]).size,3);
const labels=['stock','sustained','lists-only','proposal','fx-stock','fx-lists-only','fx-proposal'];
const rows=Object.fromEntries(labels.map(k=>[k,read(k)]));
const data={hashes,browser:rows.stock.browser,renderer:rows.stock.idle.renderer,runs:{},pairs:[],controls:[]};
const manifest=JSON.parse(readFileSync(join(stage,'flight-build.json')));
for(const [name,hash] of Object.entries(rows.stock.files)){
  assert.equal(manifest[name],hash);assert.equal(sha(readFileSync(join(stage,'Flight',name))),hash);
}
const sum=a=>a.reduce((s,v)=>s+v,0),bounds=a=>[Math.min(...a),Math.max(...a)];
const active=c=>Object.fromEntries(Object.entries(c.gl).map(([k,v])=>[k,v.active]));
function gate(label,strict=false){return spawnSync(process.execPath,[join(dir,'check.mjs'),label,...(strict?['--clean-menu']:[])],{encoding:'utf8'});}
for(const [label,r] of Object.entries(rows)){
  const variant=label.includes('lists')?'lists':label.includes('proposal')?'proposal':'stock';
  const test=gate(label,variant==='proposal');assert.equal(test.status,0,label+': '+test.stderr);
  const q=JSON.parse(test.stdout),sample=r.runs.filter(v=>v.round>r.warmup);
  assert.equal(r.inputHash,hashes[variant]);assert.equal(r.stockHash,hashes.stock);assert.equal(r.dllHash,hashes.dll);
  assert.equal(r.probeHash,hashes.probe);assert.equal(r.attributeProbe,label.startsWith('fx-')?hashes.fxProbe:undefined);
  assert.equal(r.browser,data.browser);assert.equal(r.idle.renderer,data.renderer);assert.deepEqual(r.files,rows.stock.files);
  assert.deepEqual(r.warnings,[]);assert(!existsSync(join(area,label,'tmp')));
  const steps=r.runs.flatMap(m=>m.steps),countStep=key=>steps.filter(s=>s.step===key).length;
  for(const m of r.runs){
    assert.equal(m.entry.alive.length,0);assert.equal(m.menu.domCounters.jsEventListeners,23);
    if(variant==='stock'){
      assert(m.menu.world.packet);assert.equal(m.menu.alive.length,1);assert.equal(m.menu.alive[0].alive,m.watched);
      assert.deepEqual(m.active.three,m.menu.three);assert.deepEqual(active(m.active),active(m.menu));
    }
    if(m.route==='raid')assert(m.steps.find(s=>s.step==='split').world.wreckage>0);
    if(m.menu.inventory){
      const {models,lods,materials,foleyBuffers,items}=m.menu.inventory;
      assert.deepEqual([models,lods,materials,foleyBuffers],[9,4,19,20]);
      for(const k of ['market','cabin','salvos','wreckage','slipstream','berth','deck','cutter','sparks'])assert.equal(items[k].root,r.idle.inventory.items[k].root);
    }
  }
  if(variant==='proposal'){
    assert.equal(new Set(sample.map(m=>m.menu.heap.backingStorageSize)).size,1);
    for(const m of sample){assert.deepEqual(m.menu.three,r.idle.three);assert.deepEqual(active(m.menu),active(r.idle));}
  }
  data.runs[label]={input:variant,...q,renderedViews:steps.length,market:countStep('market'),cabin:countStep('cabin'),
    heldMove:countStep('forward'),witnesses:sum(r.runs.map(m=>m.watched)),menusWithAttributes:r.runs.filter(m=>m.menu.attributeRefs?.length).length,
    jsListeners:bounds(r.runs.flatMap(m=>[m.entry,m.active,m.menu].map(c=>c.domCounters.jsEventListeners))),
    idle:{three:r.idle.three,gl:active(r.idle),heap:r.idle.heap,renderList:r.idle.inventory.renderList,attributes:r.idle.attributeRefs},
    deadline:r.deadline,tape:r.tapeHash,result:sha(readFileSync(join(area,label,'result.json')))};
}
for(const prefix of ['','fx-']){
  const a=rows[prefix+'stock'],b=rows[prefix+'proposal'],mid=rows[prefix+'lists-only'];
  for(const x of [mid,b]){
    assert.equal(a.tapeHash,x.tapeHash);assert.equal(a.runs.length,x.runs.length);
    for(const [i,r] of a.runs.entries()){
      const s=x.runs[i];assert.deepEqual([r.id,r.route,r.watched],[s.id,s.route,s.watched]);
      assert.deepEqual(r.steps.map(t=>t.three),s.steps.map(t=>t.three));
      assert.deepEqual(Object.keys(r.exit.submits).sort(),Object.keys(s.exit.submits).sort());
      for(const k of ['entry','active'])assert.deepEqual(active(r[k]),active(s[k]));
      assert.equal(r.menu.dom,s.menu.dom);assert.deepEqual(r.menu.listeners,s.menu.listeners);
    }
  }
  data.pairs.push({stock:prefix+'stock',proposal:prefix+'proposal',matchedThreeViews:a.runs.flatMap(r=>r.steps).length,
    matchedGLChecks:a.runs.length*2,deltaIdleJS:b.idle.heap.usedSize-a.idle.heap.usedSize,
    deltaIdleBacking:b.idle.heap.backingStorageSize-a.idle.heap.backingStorageSize});
}
for(const [label,pattern] of [['stock',/\d+ retained scenes, \d+ launches with stale deadline/],['fx-lists-only',/\d+ departures kept an FX buffer/]]){
  const red=gate(label,true);assert.equal(red.status,1);assert.match(red.stderr,pattern);
  data.controls.push({label,expectedFailure:red.stderr.match(pattern)[0]});
}
const middle=rows['fx-lists-only'];
const bytes=sum(middle.idle.attributeRefs.map(x=>x.bytes));assert.equal(bytes,105984);
assert.equal(middle.idle.heap.backingStorageSize-middle.bindingControl.heap.backingStorageSize,bytes);
assert.equal(middle.bindingControl.attributeRefs.length,0);assert.equal(rows['fx-stock'].bindingControl.attributeRefs.length,11);
const driver=read('driver');assert(driver.closed&&driver.complete&&!driver.errors.length);assert.equal(driver.browser,data.browser);
assert.deepEqual(driver.runs.map(r=>r.parallel),[false,true]);
for(const run of driver.runs){
  assert.equal(run.driver,data.renderer);assert.equal(run.enabled,run.parallel);assert.equal(run.windows.at(-1).total,512);
  for(const w of run.windows){assert.equal(w.live,0);assert.equal(w.error,0);assert.equal(w.wrappers.n,run.enabled?Math.min(w.total,128):0);}
}
const profile=read('sustained','heap.json'),native=k=>profile.native.find(x=>x.key==='native:'+k).n;
for(const key of ['WebGLShader','WebGLUniformLocation','WebGLTexture','WebGLBuffer','WebGL2RenderingContext','HTMLDocument','XMLDocument'])assert.equal(new Set(native(key)).size,1);
data.programs=profile.labels.map((label,i)=>{
  const m=label==='idle'?rows.sustained.idle:rows.sustained.runs.find(q=>q.round===+label.slice(5)&&q.route==='raid').menu;
  const {alloc,active,freed}=m.gl.Program,cap=Math.min(alloc,128),last=Array.from({length:cap},(_,n)=>alloc-1-n);
  const predicted=new Set([...last,...m.inventory.programs.map(p=>p.id)]).size;
  const wrappers=native('WebGLProgram')[i];assert.equal(predicted,wrappers);assert.equal(alloc-freed,active);
  for(const type of ['HeapVectorBacking','HeapHashTableBacking']){
    const pairs=Object.entries(profile.programParents[i]).filter(([k])=>k.includes('blink::'+type+'<')&&k.includes('blink::WebGLProgram'));
    assert.equal(pairs.length,1);assert.equal(pairs[0][1],cap);
  }
  return {label,alloc,freed,active,cap,predicted,wrappers};
});
assert.equal(new Set(data.programs.slice(-4).map(x=>x.wrappers)).size,1);
const totals=labels=>Object.fromEntries(['launches','measured','worlds','packets','renderedViews','witnesses','priorAlive','menuRetained'].map(k=>[k,sum(labels.map(x=>data.runs[x][k]))]));
data.totals={stock:totals(['stock','sustained','fx-stock']),proposal:totals(['proposal','fx-proposal']),intermediate:totals(['lists-only','fx-lists-only'])};
if(process.argv.includes('--save'))writeFileSync(join(area,'verification.json'),JSON.stringify(data,null,2)+'\n',{flag:'wx'});
if(existsSync(join(area,'verification.json')))assert.deepEqual(JSON.parse(JSON.stringify(data)),JSON.parse(readFileSync(join(area,'verification.json'))));
console.log(JSON.stringify({pass:true,totals:data.totals,pairs:data.pairs,controls:data.controls,programs:data.programs,hashes},null,2));
