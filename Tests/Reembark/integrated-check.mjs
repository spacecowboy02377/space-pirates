// Offline extension of the existing evidence gates. Use --current to detect source drift.
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {readFileSync,existsSync,writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {gunzipSync} from 'node:zlib';
import {inputs,sha,pinned} from './snapshot.mjs';
import {install} from './probe.mjs';
import {inspectAttributes} from './attributes.mjs';
import {clean} from './edges.mjs';
import {verify as checkCold} from './cold.mjs';
const here=fileURLToPath(new URL('.',import.meta.url)),root=resolve(here,'../..');
const area=join(root,'Evidence/Reembark'),q=join(root,'Evidence/Builds/Stage-Q');
const manifest=readFileSync(join(q,'flight-build.json'));
assert.equal(sha(manifest),pinned.manifest);assert.equal(sha(readFileSync(join(q,'SolarCutthroats.dll'))),pinned.dll);
const files=JSON.parse(manifest);
for(const [k,v] of Object.entries(files))assert.equal(sha(readFileSync(join(q,'Flight',k))),v,k);
// The static payload is copied from Q. Reject a source build whose current
// packaging inputs have since diverged; never invoke the live staging script.
function asset(k){
  const [dir,name]=k.split('/'),res='Unity/Assets/Resources/',dep='Playtest/node_modules/';
  if(k==='mark.svg')return 'Art/Insignia/framed.svg';
  if(['cards','fx','surface'].includes(dir))return res+({cards:'Cards',fx:'Foley',surface:'Surface'}[dir])+'/'+name;
  if(dir==='hull'){
    if(name==='lod')return 'Art/ShipLOD/Web/'+k.split('/')[2];
    if(name.endsWith('.json'))return 'Art/Fitout/'+name;
    return (/^\d+/.test(name)?'Art/Shipyard/Web/':'Art/Harbor/Web/')+name;
  }
  if(k==='licenses/three.txt')return dep+'three/LICENSE';
  const font=name.split('.')[0],base=dep+'@fontsource/'+font+'/';
  if(dir==='licenses')return base+'LICENSE';
  assert.equal(dir,'fonts');return base+`files/${font}-latin-${font==='ibm-plex-mono'?400:600}-normal.woff2`;
}
const assets=Object.keys(files).filter(k=>!['index.html','style.css','flight.js','pcm.js'].includes(k));
const refresh=process.argv.find(s=>s.startsWith('--refresh='))?.slice(10);
if(refresh)assert(/^[a-zA-Z0-9_-]+$/.test(refresh));
const gate=label=>spawnSync(process.execPath,[join(here,'check.mjs'),label,'--clean-menu'],{encoding:'utf8'});
const controls={};
for(const [label,re] of [['stock',/\d+ retained scenes, \d+ launches with stale deadline/],['fx-lists-only',/\d+ departures kept an FX buffer/]]){
  const r=gate(label);assert.equal(r.status,1);assert.match(r.stderr,re);controls[label]=r.stderr.match(re)[0];
}
const active=c=>Object.fromEntries(Object.entries(c.gl).map(([k,v])=>[k,v.active]));
function bank(run,out){
  const raw=readFileSync(join(out,'solo.json')),s=JSON.parse(raw);assert.equal(sha(raw),run.solo.sha256);
  assert(s.initiallyEmpty&&s.closed&&s.complete&&s.free&&s.released);assert.deepEqual(s.errors,[]);
  assert.equal(s.saves,join(out,'tmp','saves'));assert.equal(s.port,39513);assert.equal(s.children.length,2);
  for(const p of s.children){
    assert.deepEqual(p.args,[join(out,'tmp/private/SolarCutthroats.dll'),'--site',join(out,'tmp/private/Flight'),'--no-browser','--port','39513','--saves',s.saves]);
    assert(p.pid>0&&p.ready<=p.stopped&&p.stopped<=p.exit&&p.signal==='SIGKILL');
    assert(p.output.includes('SOLAR CUTTHROATS   /   http://127.0.0.1:39513'));
  }
  assert(s.children[0].exit<s.children[1].ready&&s.children[1].ready+1000<=s.reload);
  assert.deepEqual(s.served,[run.inputHash,run.inputHash]);assert.equal(s.links.length,2);
  if(run.refresh)assert.deepEqual(s.scriptStatuses,[200,200]);
  assert.match(s.card.info,/choose hull 02 after reloading/i);assert.match(s.card.note,/disconnected/i);
  assert.deepEqual(s.files,['Captain-02.json','Captain-02.json.bak','Captain-24.json','Captain-24.json.bak']);
  const [a,b]=s.links;assert(a.close>=s.children[0].stopped&&b.at>=s.reload);
  assert(a.sent.at(-1).z===1&&a.worlds.some(w=>w.design===2&&w.throttle>0));
  assert.deepEqual(a.sent.filter(m=>m.key?.startsWith('buy:')).map(m=>m.key),['buy:4','buy:5']);
  assert.deepEqual(s.links.map(l=>l.sent.filter(m=>m.op==='stop').length),[1,2]);
  assert.equal(s.departures.length,3);assert.deepEqual(s.departures.map(d=>d.design),[24,24,2]);
  const gaps=b.idle.filter(t=>t<s.starts[2].action);assert(gaps.length>=2&&gaps.at(-1)-gaps[0]>=900);
  for(const l of s.links){
    assert.equal(l.url,'ws://127.0.0.1:39513/flight');
    assert.deepEqual(l.sent.filter(m=>m.op==='start').map(m=>[m.mode,m.design]),[['solo',24],['solo',2]]);
  }
  assert.deepEqual(s.starts.map(x=>[x.design,x.raid,x.state.credits,x.state.kit,x.state.blade]),
    [[24,false,250,0,0],[2,false,250,0,0],[24,true,165,1,0],[2,true,150,0,1]]);
  assert.deepEqual([s.ghost.design,s.ghost.credits,s.ghost.kit,s.ghost.blade],[24,165,1,0]);
  assert.deepEqual([s.keel.design,s.keel.credits,s.keel.kit,s.keel.blade],[2,150,0,1]);
  const neutral=[];
  for(const [i,launch] of s.starts.entries()){
    const l=i<2?a:b,seq=l.sent.filter(m=>m.op==='start'),start=seq[i%2],move=l.sent[l.sent.indexOf(start)+1];
    assert(start.at>=launch.action);assert.deepEqual([move.op,move.x,move.y,move.z],['move',0,0,0]);
    assert.deepEqual(launch.state,l.worlds[launch.first]);assert.equal(launch.state.design,launch.design);
    if(i<2)continue;
    const check=l.worlds.slice(launch.first,i===2?s.starts[3].first:undefined);
    const ticks=check.at(-1).frame-check[0].frame;assert(ticks>=30);neutral.push(ticks);
    for(const w of check)assert.deepEqual([w.throttle,w.yaw,w.pitch,w.design,w.credits,w.kit,w.blade],[0,0,0,launch.design,launch.state.credits,launch.state.kit,launch.state.blade]);
  }
  return {starts:s.starts.map(x=>x.design),neutralTicks:neutral,banks:[s.ghost,s.keel],normal:s.departures.length,forced:1,served:s.served,portFree:s.free};
}
function audit(label){
  assert(/^[a-zA-Z0-9_-]+$/.test(label));const out=join(area,label);
  const bytes=readFileSync(join(out,'result.json')),r=JSON.parse(bytes),t=r.target;
  assert(!existsSync(join(out,'tmp')));assert(['stage-q','source'].includes(r.variant));
  const g=gate(label);assert.equal(g.status,0,g.stderr);const v=JSON.parse(g.stdout);
  assert.equal(t.bundleHash,r.inputHash);assert.equal(r.stockHash,r.inputHash);assert.equal(t.dllHash,r.dllHash);
  assert.equal(r.probeHash,sha(install.toString()));assert.equal(r.attributeProbe,sha(inspectAttributes.toString()));
  assert.equal(t.tapeSource,sha(readFileSync(join(here,'Tape.cs'))));assert.equal(t.manifest['flight.js'],r.inputHash);
  for(const [name,hash] of Object.entries(r.files))assert.equal(hash,t.manifest[name]);
  assert.equal(r.files['flight.js'],r.inputHash);assert.match(r.idle.renderer,/SwiftShader/);
  for(const w of r.warnings)assert.match(w,/KHR_parallel_shader_compile extension not supported|GPU stall due to ReadPixels/);
  if(r.variant==='stage-q'){
    assert.equal(r.inputHash,pinned.bundle);assert.equal(r.dllHash,pinned.dll);assert.deepEqual(t.manifest,files);
  }else{
    const packed=readFileSync(join(out,'source.json.gz'));assert.equal(t.archive,sha(packed));
    const archive=JSON.parse(gunzipSync(packed));
    assert.deepEqual(t.inputs,Object.fromEntries(Object.entries(archive).map(([k,v])=>[k,sha(Buffer.from(v,'base64'))])));
    if(process.argv.includes('--current')){
      for(const k of assets)assert.equal(sha(readFileSync(join(root,asset(k)))),t.manifest[k],k);
      const captured=refresh?JSON.parse(readFileSync(join(area,refresh,'result.json'))).target.inputs:t.inputs;
      const now=inputs(),delta=[...new Set([...Object.keys(captured),...Object.keys(now)])].filter(k=>now[k]!==captured[k]);
      assert.deepEqual(delta,[],'Source drift after capture');
    }
    for(const k of assets)assert.equal(t.manifest[k],files[k]);
    for(const k of ['flight.js','stage.js'])assert(t.inputs['Playtest/src/'+k]);
    if(t.inputs['Playtest/build.mjs'])for(const id of ['02','05','10','24'])assert(t.inputs[`Unity/Assets/Resources/HullPortraits/${id}.png`]);
  }
  const full=r.runs.filter(x=>x.menu.inventory);
  for(const {menu} of full){
    clean(menu);
    for(const k of ['market','cabin','salvos','wreckage','slipstream','berth','deck','cutter','sparks'])assert.equal(menu.inventory.items[k].root,r.idle.inventory.items[k].root);
  }
  for(const row of r.runs){
    assert.equal(row.entry.alive.length,0);assert.equal(row.menu.world.sceneChildren,r.idle.world.sceneChildren);
    if(row.round>r.warmup){assert.deepEqual(row.menu.three,r.idle.three);assert.deepEqual(active(row.menu),active(r.idle));}
  }
  clean(r.idle);clean(r.reloaded.menu);const e=r.edges;
  for(const k of ['timeoutMenu','missingMenu','retryMenu','cutMenu','differentMenu','pendingMenu'])clean(e[k]);
  assert.match(e.missing.note,/Connection ended/);assert(!e.missing.disabled&&!e.missing.reload);
  assert.deepEqual(e.missingOps.slice(-2),[{op:'move',x:0,y:0,z:0},{op:'stop'}]);
  assert.equal(e.join.player,e.retry.player);assert(e.retry.frame>e.join.frame);
  assert.deepEqual([e.join.design,e.retry.design,e.host.design,e.different.design],[24,24,5,10]);
  assert(e.cut.disabled&&e.cut.codeCleared&&e.cut.reload===1&&e.cut.audio==='closed');
  assert(e.reload.origin!==e.cut.origin&&e.reload.navigation==='reload'&&!e.reload.reload&&!e.reload.disabled);
  assert(e.pending.loading&&!e.pending.game&&e.pendingCut.disabled&&e.pendingCut.reload===1);
  assert.equal(e.pendingMenu.callbacks.cancelled,2);
  const extra=[e.missingWatched,e.retryWatched,e.cutWatched,e.lastWatched];assert(extra.every(n=>n>10));
  const solo=bank(r,out);
  return {variant:r.variant,started:r.started,finished:r.finished,input:r.inputHash,dll:r.dllHash,archive:t.archive,
    staticAssets:assets.length,sourceInputs:t.inputs&&Object.keys(t.inputs).length,
    flight:t.inputs?.['Playtest/src/flight.js'],stage:t.inputs?.['Playtest/src/stage.js'],result:sha(bytes),tape:r.tapeHash,
    launches:v.launches,normal:r.runs.filter(x=>!x.exit.auto).length,forced:r.runs.filter(x=>x.exit.auto).length,
    designs:[...new Set(r.runs.map(x=>x.steps[0].design))].sort((a,b)=>a-b),packets:v.packets,worlds:v.worlds,
    witnesses:r.runs.reduce((s,x)=>s+x.watched,0),menuRetained:v.menuRetained,priorAlive:v.priorAlive,
    staleTimers:v.pendingAtExit,fxMenusRetained:r.runs.filter(x=>x.menu.attributeRefs.length).length,
    peak:v.timerPeak,cleared:v.timerCleared,timeoutMs:r.deadline.elapsed,afterCancel:r.deadline.afterCancel,
    lateTimeouts:r.deadline.callbacks.fired,extraWitnesses:extra.reduce((a,b)=>a+b),fullInventoryChecks:full.length,
    idle:{three:r.idle.three,gl:active(r.idle),roots:r.idle.world.sceneChildren,listeners:r.idle.domCounters.jsEventListeners},
    missingWorld:e.missing.note,rejoined:{id:e.retry.player,frames:[e.join.frame,e.retry.frame]},solo};
}
const labels=process.argv.slice(2).filter(a=>!a.startsWith('--'));assert(labels.length);
const rows=labels.map(audit),result={controls,rows};
if(refresh){
  const dir=join(area,refresh),raw=readFileSync(join(dir,'result.json')),r=JSON.parse(raw);
  assert(labels.includes(r.refresh)&&r.variant==='source'&&r.complete&&r.closed&&!existsSync(join(dir,'tmp')));
  assert.deepEqual(r.errors,[]);assert.deepEqual(r.runs,[]);
  const base=JSON.parse(readFileSync(join(area,r.refresh,'result.json')));assert.equal(base.variant,'source');
  for(const k of ['inputHash','stockHash','servedHash','tapeHash','probeHash','attributeProbe','rounds'])assert.equal(r[k],base[k]);
  assert.deepEqual(r.target.manifest,base.target.manifest);assert.equal(r.target.dllHash,r.dllHash);
  assert.equal(r.tapeHash,sha(readFileSync(join(dir,'views.tsv.gz'))));
  const packed=readFileSync(join(dir,'source.json.gz'));assert.equal(sha(packed),r.target.archive);
  assert.deepEqual(r.target.inputs,Object.fromEntries(Object.entries(JSON.parse(gunzipSync(packed))).map(([k,v])=>[k,sha(Buffer.from(v,'base64'))])));
  const changed=[...new Set([...Object.keys(base.target.inputs),...Object.keys(r.target.inputs)])].filter(k=>r.target.inputs[k]!==base.target.inputs[k]);
  result.refresh={label:refresh,matched:r.refresh,changed,input:r.inputHash,tape:r.tapeHash,dll:r.dllHash,archive:r.target.archive,result:sha(raw),solo:bank(r,dir)};
}
// A reproduced production failure stays red in the digest; a private comparison
// must be built from exactly the same archived baseline and packet tape.
function coldCase(label,variant,candidate=false){
  assert(/^[a-zA-Z0-9_-]+$/.test(label));const out=join(area,label);
  const raw=readFileSync(join(out,'result.json')),r=JSON.parse(raw),base=rows.find(v=>v.variant===variant);
  assert(r.closed&&r.pages===1&&!existsSync(join(out,'tmp')));assert.equal(r.variant,variant);
  assert.equal(r.tapeHash,sha(readFileSync(join(out,'views.tsv.gz'))));
  assert.equal(r.target.candidate?.base??r.inputHash,base.input);assert.equal(!!r.target.candidate,candidate);
  if(variant==='source'){
    assert.equal(sha(readFileSync(join(out,'source.json.gz'))),base.archive);
    assert.equal(r.target.tapeDllHash,base.dll);assert.equal(r.tapeHash,base.tape);
  }else assert.equal(r.dllHash,base.dll);
  const {control:c,immediate:x}=r.cold;
  assert.equal(c.final.log.loads,1);assert(c.settled.packet&&x.before.packet&&x.settled.game&&!c.final.oldVisible);
  for(const k of ['menu','nextMenu']){
    assert.equal(c[k].world.sceneChildren,base.idle.roots);clean(c[k]);clean(x[k]);
    if(variant==='source'&&base.idle.listeners===25){
      // Playwright's click installs utility-world handlers. Compare after the
      // same interaction, not against the pre-click retention measurement.
      const reference=JSON.parse(readFileSync(join(area,labels[rows.indexOf(base)],'result.json'))).edges.differentMenu;
      for(const m of [c[k],x[k]]){
        assert.deepEqual(m.listeners['#joinId'],{input:1});
        assert.equal(m.listeners.window.__playwright_global_listeners_check__,1);
        assert.equal(m.domCounters.jsEventListeners-m.audio.ended,reference.domCounters.jsEventListeners-reference.audio.ended);
      }
    }
  }
  if(candidate){
    assert.equal(sha(readFileSync(join(here,'single-preparation.diff'))),r.target.candidate.diff);
    assert(r.complete);assert.deepEqual(r.errors,[]);checkCold(r.cold);
  }else{
    assert(!r.complete);assert.equal(r.errors.length,1);assert.match(r.errors[0],/duplicate scene roots/);
    assert(!x.settled.packet&&x.final.oldMarket&&x.final.oldVisible);assert.notEqual(x.before.market,x.settled.market);
    assert.equal(x.final.log.loads,2);assert.deepEqual(x.final.log.finished.map(s=>s.call),[2,1,3]);
    for(const k of ['menu','nextMenu'])assert(x[k].world.sceneChildren>c[k].world.sceneChildren);
  }
  return {label,status:candidate?'PASS (private only)':'FAIL (reproduced)',result:sha(raw),input:r.inputHash,patch:r.target.candidate,
    requests:x.requests,loads:x.final.log.loads,packetAfter:x.settled.packet,visibleOldMarket:x.final.oldVisible,
    control:c.nextMenu.world.sceneChildren,after02:x.menu.world.sceneChildren,after05:x.nextMenu.world.sceneChildren,rejection:r.cold.rejection};
}
const cold=process.argv.find(a=>a.startsWith('--cold='));
if(cold){
  const names=cold.slice(7).split(',');assert.equal(names.length,3);
  result.cold=[coldCase(names[0],'stage-q'),coldCase(names[1],'source'),coldCase(names[2],'source',true)];
}
if(process.argv.includes('--save')){
  const path=join(area,[...labels,...(refresh?[refresh]:[])].join('_')+'.json');writeFileSync(path,JSON.stringify(result,null,2)+'\n',{flag:'wx'});
}
console.log(JSON.stringify(result,null,2));
