import assert from 'node:assert/strict';
import test from 'node:test';
import {readFileSync} from 'node:fs';
import {join} from 'node:path';
import {gunzipSync} from 'node:zlib';
import {Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
import {root,sha} from '../FleetPerf/site.mjs';
import {current,dir,tape as compressed,drift,fileFor,source} from './input.mjs';

const file=name=>readFileSync(join(dir,name));
const {managed,client,samples,images,assets,driver,errors}=JSON.parse(file('samples.json'));
const group=(name,view='home')=>samples.filter(s=>s.name===name&&s.view===view);
const row=(name,tag,view)=>{const s=group(name,view).find(t=>t.tag===tag);assert.ok(s,`${name}:${view}:${tag}`);return s;};
const body=(name,tag)=>row(name,tag).sections[1];
const subtract=(a,b)=>a.map((x,i)=>x-b[i]);
const length=a=>Math.hypot(...a),dist=(a,b)=>length(subtract(a,b));
const dot=(a,b)=>a.reduce((d,x,i)=>d+x*b[i],0);
const angle=(a,b)=>180/Math.PI*Math.acos(Math.max(-1,Math.min(1,dot(a,b)/length(a)/length(b))));
const branch=['hit','air'];
const tape=gunzipSync(compressed).toString().trim().split('\n').map(JSON.parse);
const get=(name,tag)=>tape.find(r=>r.name===name&&r.tag===tag).home.world;
const strict=process.env.BREAKUP_STRICT==='1';

test('verified client bytes, complete deterministic trace and captures',async()=>{
 assert.deepEqual(errors,[]);assert.match(driver,/SwiftShader/);assert.equal(managed.rows,tape.length);
 assert.equal(sha(compressed),managed.gzip);assert.equal(sha(readFileSync(join(root,'Tests/Breakup/Trace.cs'))),managed.fixture);
 if(current)assert.equal(sha((await source()).original),client);
 assert.equal(sha(readFileSync(join(root,managed.stage,'SolarCutthroats.dll'))),managed.dll);
 assert.equal(sha(readFileSync(join(root,managed.stage,'Flight/flight.js'))),managed.js);
 for(const [name,digest] of Object.entries(assets))assert.equal(sha(readFileSync(fileFor(name))),digest,name);
 for(const [name,digest] of Object.entries(images))assert.equal(sha(file('frames/'+name)),digest,name);
 for(const [name,view] of [['coast','home'],['coast','eye'],['late','home'],...branch.flatMap(n=>['home','eye','away','tracked'].map(v=>[n,v]))]){
  const run=group(name,view);assert.ok(run.length>10);assert.equal(new Set(run.map(s=>s.tag)).size,run.length);
  for(const s of run)assert.equal(s.frame,get(name,s.tag).frame);
 }
 console.log(`${samples.length} rendered samples; ${Object.keys(images).length} framebuffers/controls`);
});

test('distinct real loss edges: same missile holes and rig, cannon disables, then lance versus reserve',()=>{
 assert.deepEqual(get('hit','disabled').holes,get('air','disabled').holes);
 for(const name of branch){
  const before=get(name,'boarded'),lost=get(name,'lost'),ship=lost.ships[0],after=lost.events.filter(e=>e.frame===lost.frame);
  assert.equal(before.ships[0].mode,1);assert.equal(before.ships[0].hull,14);
  assert.ok(before.holes.some(b=>b.zone===5&&b.worker===5));assert.equal(before.holes.filter(b=>b.open).length,3);
  assert.equal(lost.holes.length,0);assert.ok(lost.people.every(h=>!h.aboard&&!h.job&&!h.walk));
  if(name==='hit'){
   assert.ok(get(name,'approach21').shots.some(b=>b.kind===4&&b.target===ship.id));
   assert.ok(after.some(e=>e.kind==='impact'&&e.who===2));assert.equal(ship.mode,3);assert.equal(ship.hull,0);
   assert.ok(row(name,'lost').platePixels.count>0);assert.ok(row(name,'age30').platePixels.count>0);
  }else{
   assert.equal(ship.hull,14);assert.equal(ship.air,0);assert.equal(ship.mode,4);assert.ok(after.every(e=>e.kind!=='impact'&&e.kind!=='explosion'));
   assert.equal(row(name,'lost').sparkCount,0);assert.equal(row(name,'age30').fragmentIndices,0);
   for(const [idx,p] of row(name,'age30').sections.entries())assert.ok(dist(p.pivot,row(name,'age30').subject)<.01,idx);
  }
 }
});

test('damage, drive and crew are present before loss; no detached survivors or stale effects',()=>{
 assert.ok(row('hit','drive').jets.length>2);assert.equal(row('hit','disabled').jets.length,0);
 assert.ok(group('coast','eye').some(s=>s.far&&s.jets.length));assert.ok(group('coast','eye').some(s=>!s.far&&s.jets.length));
 for(const name of branch){
  const live=row(name,'boarded');assert.ok(live.grapple>0&&live.weather>0&&live.scarDraws>0);
  for(const who of [1,3,5])assert.ok(live.crew.some(c=>c.who===who&&c.submitted&&c.error<.01));
  const returned=row(name,'lost','away');assert.equal(returned.aboard,0);assert.equal(returned.room,1);
  assert.ok(returned.crew.some(c=>c.who===3&&c.owner!==returned.id&&c.submitted&&c.attached));
 }
 for(const s of samples){
  assert.equal(s.looseJets,0);assert.equal(s.oldModelVisible,false);
  assert.deepEqual(s.stray,{scars:0,people:0,jets:0});assert.ok(s.crew.every(c=>c.attached&&c.point.every(Number.isFinite)));
  if(s.mode!==0)assert.equal(s.jets.length,0);
  if(s.mode<3)continue;
  assert.equal(s.scarMap+s.scarDraws+s.breach+s.grapple+s.weather,0);
  assert.ok(s.crew.every(c=>c.owner!==s.id));assert.equal(s.panels,0);
  if(s.mode===4)assert.equal(s.fragmentIndices,0);
 }
});

// The moving bow leaves the close-up first. Do not call a culled vertex a
// submission. Use the wider observer and a trajectory from the managed tape.
function coastPivots(){
 const impact=get('coast','lost'),ship=impact.ships[0];
 const vector=({x,y,z})=>new Vector3(-x,y,z);
 const pos=vector(ship.p),v=vector(ship.v),up=pos.clone().normalize(),f=vector(ship.f).normalize();
 const side=new Vector3().crossVectors(up,f).normalize();
 let count=0,worst=0;
 for(const view of ['home','eye'])for(const s of group('coast',view).filter(r=>r.mode===3)){
  const centre=pos.clone().addScaledVector(v,(s.frame-impact.frame)/30),spread=30-get('coast',s.tag).ships[0].wreck;
  if(view==='eye'||s.frame-impact.frame<30)assert.equal(s.sections.filter(Boolean).length,7);
  for(const [k,part] of s.sections.entries())if(part){
   const expected=centre.clone().addScaledVector(side,1.7*Math.sin(7*k)*spread)
    .addScaledVector(up,(k>4?2.3:-1)*spread).addScaledVector(f,[3,0,-2,0,-3,3,-2][k]*spread);
   const error=dist(part.pivot,expected.toArray());
   assert.ok(error<.001,`${view} ${s.tag} ${part.mesh} ${error} m`);count++;worst=Math.max(worst,error);
  }
 }
 console.log(count,'submitted moving pivots; maximum world-space error',worst,'m');
}
test('far ⇄ full swaps never reunite the seven sections, replay fragments, or duplicate a hull',()=>{
 if(current)coastPivots();
 for(const n of [...branch,'coast']){
  const swaps=group(n,'eye').filter(s=>s.tag.startsWith('age')&&s.changed);
  assert.ok(swaps.some(s=>s.far)&&swaps.some(s=>!s.far));
  for(const s of swaps){
   assert.deepEqual(s.hulls,[s.id]);assert.equal(s.sections.filter(Boolean).length,7);
   const local=row(n,s.tag);for(let k=0;k<7;k++){
    if(current&&n==='coast'&&!local.sections[k])continue; // checked independently above
    const a=subtract(s.sections[k].pivot,s.subject),b=subtract(local.sections[k].pivot,local.subject);
    assert.ok(dist(a,b)<.02,`${n} ${s.tag} ${k} divergent section`);
   }
   assert.deepEqual(s.fragmentIds,local.fragmentIds);
  }
 }
});

test('five-second gate, real relaunch press, clean replacement, second explosion and timeout',()=>{
 for(const name of branch){
  assert.equal(row(name,'age149').canReturn,false);assert.equal(row(name,'age150').canReturn,true);
  assert.ok(row(name,'age150').subjectDraws>0);assert.equal(row(name,'age150').fragmentIndices+row(name,'age150').sparkCount,0);
  const after=row(name,'returned');assert.equal(after.returnPress,1);assert.equal(after.rescue,false);assert.equal(after.focus,'sky');
  assert.notEqual(after.id,row(name,'lost').id);assert.equal(after.oldAttached,false);assert.equal(after.oldDraws,0);
  assert.deepEqual(after.hulls,[after.id]);assert.equal(after.scarMap+after.fragmentIndices+after.sparkCount+after.cut[3],0);
  assert.ok(after.crew.some(c=>c.who===1&&c.owner===after.id&&c.submitted));
  const fresh=row(name,'again');assert.equal(fresh.id,after.id);assert.deepEqual(fresh.fragmentIds,[after.id]);assert.ok(fresh.fragmentIndices>0);
  assert.deepEqual(row(name,'again3').fragmentIds,[after.id]);
 }
 const expired=row('late','expired');assert.equal(expired.subjectDraws+expired.scarDraws+expired.fragmentIndices+expired.sparkCount,0);
 assert.equal(row('late','returned').oldAttached,false);
});

// Baseline audit reports measurements; BREAKUP_STRICT=1 additionally enforces the proposed presentation invariants.
test('same-frame cut control is reversible and the render witness sees the pre-loss wound',()=>{
 for(const n of [...branch,'coast']){
  const prior=row(n,n==='coast'?'sail42':n==='air'?'drain':'disabled'),lost=row(n,'lost');
  assert.ok(prior.cut[3]>1&&prior.cutControl.count>100);assert.equal(prior.restored.count+lost.restored.count,0);
  assert.ok(lost.cutPixel[2]);assert.ok(lost.sections[5].screen[2]);
  console.log(`${n}: cut radius ${prior.cut[3]} -> ${lost.cut[3]} m; prior-aperture control ${lost.cutControl.count} px at ${lost.cutPixel.slice(0,2)}; LOD control ${row(n,'age9','eye').cutControl.count} px`);
 }
});

test('newly lost rig should retain witnessed punctures as cosmetic damage',{skip:!strict&&!current},()=>{
 for(const n of [...branch,'coast']){
  const loss=row(n,'lost');assert.ok(loss.cut[3]>0,`${n}: a real fore-curtain wound vanished on loss`);
  if(!current)continue;
  assert.ok(loss.cutControl.count>100&&row(n,'age9','eye').cutControl.count>0);
  for(const view of ['home','eye'])for(const s of group(n,view))if(s.id===loss.id&&s.mode>=3&&s.tag!=='expired'){
   assert.equal(s.cut[3],loss.cut[3]);assert.equal(s.scarMap,0);
   if(s.restored)assert.equal(s.restored.count,0);
  }
 }
});

function continuity(n){
 const a=row(n,'lost'),b=row(n,'age30'),v=[-a.velocity.x,a.velocity.y,a.velocity.z];
 const forward=v.map(x=>x/length(v)),along=(p,q)=>dot(subtract(q,p),forward);
 return {speed:length(v),plates:along(a.plateCenter,b.plateCenter),hull:along(body(n,'lost').pivot,body(n,'age30').pivot),
   vertex:along(body(n,'lost').vertex,body(n,'age30').vertex),gap:dist(b.plateCenter,body(n,'age30').pivot)};
}
test('motion witness: submitted painted plates and main Hull_iron vertex at 1 s',()=>{
 const c=continuity('coast');assert.ok(c.speed>30);assert.ok(Math.abs(c.plates-c.speed)<.5);
 assert.ok(row('coast','age30').platePixels.count>100);assert.ok(body('coast','age30').screen[2]);
 assert.ok(dist(row('hit','age30').plateCenter,body('hit','age30').pivot)<3);
 console.log('1s moving split, m along incoming velocity:',c);
});
test('large broken sections should inherit velocity alongside plates',{skip:!strict&&!current},()=>{
 const c=continuity('coast');assert.ok(Math.abs(c.plates-c.hull)<5,`hull ${c.hull} vs plates ${c.plates} m`);
});

function pan(n,v){return angle(row(n,'approach18',v).look,row(n,'age9',v).look);}
test('track and free view: camera movement vs combat focus across both losses',()=>{
 for(const n of branch){
  const before=row(n,'approach18','tracked'),after=row(n,'age9','tracked');
  assert.ok(before.tracking&&before.screen[2]);assert.equal(before.lock,before.id);assert.equal(after.gunFocus,0);
  assert.ok(pan(n,'eye')<1);console.log(n,`lock ${before.lock}->${after.lock}, Y ${pan(n,'tracked').toFixed(2)}°, free ${pan(n,'eye').toFixed(2)}°; wreck still in frame ${after.screen[2]}`);
 }
});
test('Y should not turn to a different ship without a new target command',{skip:!strict},()=>{
 for(const n of branch)assert.ok(pan(n,'tracked')<30,`${n}: ${pan(n,'tracked')}° turn`);
});

test('active tool registration on the two live rig changes',()=>{
 for(const n of branch){
  const run=group(n,'eye'),swaps=run.filter(s=>s.changed&&s.mode===1);assert.equal(swaps.length,2);
  for(const s of swaps){
   const tool=t=>t.scars.find(b=>b.zone===5&&b.worker===5&&b.submitted);
   const a=tool(s),b=tool(run[run.indexOf(s)+1]);assert.ok(a&&b&&b.anchorError<.001);
   console.log(`${n} ${s.tag} ${s.model}: submitted repair offset ${a.anchorError.toFixed(3)} m → ${b.anchorError.toFixed(3)} m`);
  }
 }
});
test('working marker should align to the new rig on its first submitted frame',{skip:!strict&&!current},()=>{
 for(const s of samples.filter(s=>s.view==='eye'&&s.changed&&s.mode===1))assert.ok(s.scars.find(b=>b.zone===5).anchorError<.01,`${s.name} ${s.tag}: stale rig anchor`);
});

test('real shell marks sit within the scorch half-depth of staged full and LOD surfaces',()=>{
 const contacts=JSON.parse(file('contacts.json'));
 for(const model of ['full','lod']){
  const batch=contacts.filter(q=>q.model===model&&q.zone===1);assert.ok(batch.length>0);
  for(const b of batch){
   const s=row(b.name,b.tag,'eye'),mark=s.scars.find(m=>m.hole===b.hole);
   assert.deepEqual(mark.point,b.position);assert.ok(mark.submitted&&b.poseError<.0002);
   assert.ok(dist(b.position,b.surface)<.14,`${b.name}/${b.tag} mark ${b.hole}`);
  }
  console.log(model, batch.length, 'shell markers, max centre-to-mesh (m)',Math.max(...batch.map(b=>b.gap)));
 }
});

test('viewer first seeing the hull at +5.1 s sees the continuous pose without a repeated blast',()=>{
 const replay=JSON.parse(file('reentry.json'));assert.deepEqual(replay.managed,managed);assert.deepEqual(replay.errors,[]);
 for(const n of branch){
  const seen=replay.records.filter(s=>s.name===n);assert.equal(seen.length,6);
  const [initial,fresh,,,next]=seen,prior=row(n,'age153','eye');
  assert.equal(initial.frame,prior.frame);assert.equal(initial.fragmentIndices+initial.sparkCount+initial.scarDraws+initial.jets.length,0);
  const delta=drift(group(n,'eye'));
  initial.sections.forEach((p,k)=>assert.ok(dist(p.vertex,subtract(prior.sections[k].vertex,delta))<.01));
  if(current){assert.equal(replay.client,client);assert.equal(initial.cut[3],0);assert.ok(prior.cut[3]>0);}
  assert.equal(fresh.oldAttached,false);assert.deepEqual(next.fragmentIds,[fresh.id]);
 }
 console.log(`${replay.records.length} cold-view frames; ${replay.records.length+samples.length} total draws`);
});
