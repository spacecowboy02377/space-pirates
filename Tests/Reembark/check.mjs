// Offline evidence gates. --clean-menu is intentionally stricter than no cumulative leak.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {gunzipSync} from 'node:zlib';
const label=process.argv[2];assert(/^[a-zA-Z0-9_-]+$/.test(label??''));
const out=fileURLToPath(new URL('../../Evidence/Reembark/'+label+'/',import.meta.url));
const read=name=>readFileSync(join(out,name));
const sha=x=>createHash('sha256').update(x).digest('hex');
const report=JSON.parse(read('result.json'));
const {runs,rounds,warmup,idle}=report;
// One captured release added #joinId.oninput before the selector census covered
// that field. Its same-bundle cold replay measures the missing field directly.
const legacyTicket=report.inputHash==='db15cdc71d002f44926f2423adf93035809ebfb1a5c6974534962a9e3d70569b'&&!runs[0]?.entry.listeners['#joinId'];
const listenerCount=c=>Object.values(c.listeners).flatMap(Object.values).reduce((n,k)=>n+k,Number(legacyTicket));
const routes=['free','host','join','resume','mine','raid'];
const fx=!!report.attributeProbe;if(fx)routes.splice(-1,0,'board');
const count=(rows,f)=>rows.reduce((n,x)=>n+Number(f(x)),0);
const values=(rows,f)=>rows.map(f);
const range=a=>[Math.min(...a),Math.max(...a)];
const diff=a=>a.at(-1)-a[0];
const numeric=(rows,f)=>{const a=values(rows,f);assert(a.every(Number.isFinite));return {range:range(a),delta:diff(a)};};
const output={};
assert(report.complete&&report.closed&&report.pages===1);assert.equal(report.errors.length,0);
assert.equal(warmup,2);assert(rounds>=5);assert.equal(runs.length,rounds*routes.length);
assert.equal(new Set(runs.map(x=>x.id)).size,rounds*(routes.length-1));
const tape=read('views.tsv.gz');assert.equal(sha(tape),report.tapeHash);
const packets=gunzipSync(tape).toString().trimEnd().split('\n');
assert.equal(packets.length,count(runs,r=>r.steps.length+Number(r.exit.auto)));
for(const file of report.screens){const raw=read(file);assert.equal(raw.readUInt32BE(16),800);assert.equal(raw.readUInt32BE(20),450);assert(raw.length>20000);}
assert.equal(report.screens.length,fx?8:7);
const sample=runs.filter(x=>x.round>warmup);
const submitted=new Set();
const cleared=['packet','fleet','people','lodes','bodies','poseBank','scars','particles','sparks','salvos','wreckage','field','breach','grapnels','cutter','flowPanels'];
const menuState=[...cleared,'home','hand','ship','market','cabin','weather'];
let packet=0;
for(const [i,r] of runs.entries()){
  assert.equal(r.route,routes[i%routes.length]);assert.equal(r.round,Math.floor(i/routes.length)+1);
  assert.equal(r.entry.generation,i+1);assert.equal(r.menu.generation,i+1);assert(r.watched>10);
  assert.equal(r.exit.auto,r.route==='resume');assert.equal(r.exit.sent.filter(m=>m.op==='stop').length,1);
  if(r.exit.auto)assert.match(r.exit.notice,/Disconnected from captain/);
  for(const [key,num] of Object.entries(r.exit.submits))if(num>0)submitted.add(key);
  for(const s of r.steps){
    const [round,id,route,step,json]=packets[packet++].split('\t');const p=JSON.parse(json);
    const h=p.world.people.find(h=>h.id===p.id);
    assert.deepEqual([r.round,r.id,r.route,s.step,s.frame,s.room,s.ship,s.name,s.rank,s.links],[+round,+id,route,step,p.world.frame,h.room,h.ship,h.name,h.rank,p.channels]);
    assert(s.draws>0&&s.triangles>0&&s.calls>0);
    assert.equal(s.intervals,step==='forward'?1:0);
    if(step==='market')assert(s.world.market&&s.tab===6&&s.docked);
    if(step==='cabin')assert(s.world.cabin);
    if(step==='launch'){
      for(const k of cleared)assert(!s.reset.post[k],`reset.${k} still live`);
      assert.equal(s.sent.filter(x=>x.op==='start').length,1);
    }
  }
  if(r.exit.auto)assert.equal(packets[packet++].split('\t')[3],'hostEnded');
  if(r.route==='host')assert.deepEqual(r.steps.filter(x=>['launch','drop','restored'].includes(x.step)).map(x=>x.links),[1,0,1]);
  if(r.route==='board'){
    assert(r.exit.submits['Boarding / grapnels']>0&&r.active.world.grapnels);
    assert(r.steps.every(t=>t.host&&t.online&&t.links===1));
  }
  if(r.route==='resume'){
    const prev=runs[i-1];assert.equal(prev.id,r.id);assert.equal(prev.steps[0].player,r.steps[0].player);
    assert(r.steps[0].frame>prev.steps.at(-1).frame&&r.steps[0].online&&!r.steps[0].host);
  }
  if(r.route==='raid'){
    assert(r.steps.some(x=>x.shots>0)&&r.steps.some(x=>x.holes>0));
    assert(r.steps.some(x=>x.step==='split'&&x.mode===3));assert.notEqual(r.steps[0].ship,r.steps.at(-1).ship);
  }
  for(const c of [r.entry,r.active,r.menu]){
    assert(c.muted&&!c.level&&!c.media&&!c.error&&!c.lost&&c.canvases===1&&c.sockets===1);
    assert.deepEqual(c.size,[800,450]);assert.equal(c.frames.length,1);assert.equal(c.domCounters.documents,runs[0].entry.domCounters.documents);
    assert.deepEqual(c.listeners,runs[0].entry.listeners);
    // CDP also counts AudioBufferSourceNode.onended between stop and audio-thread completion.
    const base=listenerCount(c);
    // In Q, both Three and the restored light probe listen for context restore.
    const current=['stage-q','source'].includes(report.variant);
    assert.equal(c.listeners['#sky'].webglcontextrestored,current?2:1);
    const numbered=legacyTicket||!!c.listeners['#joinId']?.input;
    if(c.listeners['#joinId'])assert.deepEqual(c.listeners['#joinId'],numbered?{input:1}:{});
    if(numbered)assert.equal(report.variant,'source');
    assert.equal(base,(current?24:23)+Number(numbered));assert.equal(c.domCounters.jsEventListeners,base+c.audio.ended);
    assert(c.audio.ended<=8);assert.equal(c.timers.length,c.callbacks.watchdogs);
    assert.equal(c.callbacks.started-c.callbacks.fired-c.callbacks.cancelled,c.callbacks.watchdogs);
    assert.equal(c.gl.Program.active,c.three.programs);
    assert.equal(c.gl.Texture.active,c.three.textures+4);
    for(const k of ['Program','Texture','Buffer','VertexArray'])assert.equal(c.gl[k].tracked,c.gl[k].active);
    assert(c.timers.every(t=>t.watch&&t.kind==='Timeout'&&t.delay===18000));
    for(const v of Object.values(c.gl))assert.equal(v.alloc-v.freed-v.expired,v.tracked);
    assert(c.alive.every(x=>x.generation===c.generation),'Previous launch retained');
    if(fx)assert(c.attributeRefs.every(x=>x.generation===c.generation),'Previous FX buffer retained');
  }
  assert.equal(r.menu.oneShots+r.menu.bus,0);assert.equal(r.active.bus,2);
}
for(const key of ['Cabin','Moonside / trade seals','Heraldry','Livery','PoseRig','Curtain','Ion wake','Trim pulse','Berth','Cutter','Solar wind / metallic dust','Sparks','Breach / pressure and weave','Salvos / live ordnance','Watch / interception','Wreckage / frame joints'])assert(submitted.has(key),key+' was not exercised');
for(const route of routes){
  const rows=sample.filter(x=>x.route===route),menu=rows.map(x=>x.menu);
  for(const phase of ['entry','active']){
    const fingerprint=rows.map(r=>[...Object.values(r[phase].three),...Object.values(r[phase].gl).map(g=>g.active)].join(','));
    assert.equal(new Set(fingerprint).size,1,`${route} / ${phase}: ${fingerprint}`);
  }
  const flat={};
  for(const [k,f] of Object.entries({geometry:m=>m.three.geometries,texture:m=>m.three.textures,program:m=>m.three.programs,
    references:m=>m.three.usedTimes,glTextures:m=>m.gl.Texture.active,glPrograms:m=>m.gl.Program.active,glBuffers:m=>m.gl.Buffer.active,vaos:m=>m.gl.VertexArray.active,
    domElements:m=>m.dom,listeners:listenerCount,raf:m=>m.frames.length})){
    const readings=values(menu,f);assert.equal(new Set(readings).size,1,`${route} / ${k}: ${readings}`);flat[k]=readings[0];
  }
  const js=numeric(menu,x=>x.heap.usedSize),backing=numeric(menu,x=>x.heap.backingStorageSize),nodes=numeric(menu,x=>x.domCounters.nodes);
  assert(js.delta<4*1024*1024&&backing.delta<2*1024*1024&&nodes.delta<=12,route+' post-GC review');
  output[route]={...flat,menuNodes:nodes,heapBytes:js,backingBytes:backing,
    launchTimers:numeric(menu,x=>x.callbacks.watchdogs),watchedAlive:numeric(menu,x=>count(x.alive,g=>g.alive))};
}
assert.equal(idle.domCounters.jsEventListeners,output.free.listeners);
assert.equal(idle.callbacks.draws,report.beforeIdle.callbacks.draws);
assert.equal(idle.frames.length,1);assert.equal(idle.timers.length,0);
assert.equal(idle.callbacks.watchdogs,0);assert.equal(idle.callbacks.started,runs.length);
assert.equal(idle.callbacks.fired+idle.callbacks.cancelled,runs.length);
assert(report.firstTimeOrigin!==report.reloadMenu.origin&&report.reloadMenu.lean==='0'&&report.reloadMenu.mute==='1');
assert.equal(report.reloaded.entry.generation,1);assert.equal(report.reloaded.menu.frames.length,1);
assert.equal(report.reloaded.menu.domCounters.jsEventListeners,runs[0].menu.domCounters.jsEventListeners);
assert.equal(report.expectedTimeouts,1);
assert(report.deadline.elapsed>17000&&report.deadline.elapsed<26000);
assert.equal(report.deadline.post,0);assert.equal(report.deadline.callbacks.started,3);
assert.equal(report.deadline.callbacks.fired+report.deadline.callbacks.cancelled,3);
assert.equal(report.deadline.armed,report.reloaded.menu.callbacks.watchdogs+1);
assert.equal(report.deadline.next,report.deadline.afterCancel+1);
const summary={launches:runs.length,worlds:new Set(runs.map(x=>x.id)).size,warmup,measured:sample.length,packets:packet,
  priorAlive:count(runs,r=>r.entry.alive.length),menuRetained:count(runs,r=>r.menu.world.packet),
  timerPeak:idle.callbacks.peak,timerFired:idle.callbacks.fired,timerCleared:idle.callbacks.cancelled,
  pendingAtExit:count(runs,r=>r.menu.callbacks.watchdogs>0),idleWorld:idle.world,submitted:[...submitted],routes:output};
console.log(JSON.stringify(summary,null,2));
if(process.argv.includes('--clean-menu')){
  const retained=runs.filter(r=>r.menu.alive.length||menuState.some(k=>r.menu.world[k]));
  const armed=runs.filter(r=>r.menu.callbacks.watchdogs||r.entry.callbacks.watchdogs);
  assert(!retained.length&&!armed.length,`${retained.length} retained scenes, ${armed.length} launches with stale deadline`);
  assert.equal(idle.alive.length,0);assert.deepEqual(idle.inventory.renderList,[0,0,0]);
  assert.equal(idle.callbacks.cancelled,runs.length);assert.equal(idle.callbacks.peak,1);
  assert.equal(report.reloaded.menu.alive.length,0);
  if(fx){
    const bound=runs.filter(r=>r.menu.attributeRefs.length>0);
    assert(!bound.length,`${bound.length} departures kept an FX buffer`);
    assert.equal(idle.attributeRefs.length,0);
  }
  const {armed:started,afterCancel,next,callbacks}=report.deadline;
  assert.deepEqual([started,afterCancel,next,callbacks.fired,callbacks.cancelled],[1,0,1,1,2]);
}
