import assert from 'node:assert/strict';
import {existsSync,readFileSync} from 'node:fs';
import {join} from 'node:path';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {root,local,sha} from '../FleetPerf/site.mjs';
import {manifest,out,provenance,here} from './inputs.mjs';
const {PNG}=createRequire(import.meta.url)('../../Playtest/node_modules/playwright-core/lib/utilsBundle.js');
const read=(...p)=>readFileSync(join(...p));
const sum=a=>a.reduce((s,t)=>s+t,0);
const unique=a=>[...new Set(a)].sort();
const names=a=>a.map(t=>t.name).sort();
const isFinish=k=>!k.startsWith('near/')&&!k.startsWith('far/');
function checkRun(run,before){
 const {frames:f,storage:s,far}=run,first=f['tick-29'],second=f['tick-30'];
 assert.deepEqual(run.errors,[]);assert.match(run.browser.backend,/SwiftShader/i);assert(run.browser.hdr);
 assert.equal(first.tick,29);assert.equal(second.tick,30);
 assert.equal(first.ships.length,12);assert.equal(first.ships.filter(b=>b.distant).length,8);
 assert(first.ships.every(b=>b.visible&&b.sections===7&&b.plumes>0));
 assert(first.ships.every(b=>first.layers[(b.distant?'far':'near')+'-'+b.design+'-'+b.id].passed>0));
 const visible=unique(Object.values(first.layers).flatMap(x=>x.paintPassed));
 assert.equal(visible.length,22);assert.deepEqual(visible.filter(k=>k.startsWith('far/')),names(far));
 assert.equal(far.length,13);assert.equal(far.filter(m=>m.match==='unique trim atlas').length,4);
 assert.equal(far.filter(m=>m.match==='no equal-size hero mip').length,3);
 assert.equal(far.filter(m=>m.level===3&&m.changedChannels>0).length,6);
 assert.equal(sum(far.map(m=>m.mipBytes)),4894588);
 assert(!first.layers.drone);assert(second.scars.some(m=>m.id===117&&m.robot));
 assert.equal(second.layers.drone.calls,7);assert.equal(second.layers.drone.triangles,1352);
 assert.equal(second.layers.drone.passed,0,'the tape view is the hidden side');
 assert.equal(second.counts.geometries-first.counts.geometries,7);
 assert.equal(second.counts.textures-first.counts.textures,before?9:0);
 for(const k of ['tick-30-starboard','working','inside','deck','returned']){
  const m=f[k].layers.drone;assert.equal(m.calls,7,k);assert.equal(m.triangles,1352,k);assert.equal(m.passed,7,k);
  assert.deepEqual(m.finish,second.layers.drone.finish,k);
 }
 assert.equal(f.cabin.layers.cabin.calls,12);assert.equal(f.deck.layers.deck.calls,7);
 assert.equal(f.cabin.layers.cabin.passed,12);assert.equal(f.deck.layers.deck.passed,7);
 assert.equal(f.cabin.layers.cabin.finish.length,15);assert.equal(f.deck.layers.deck.finish.length,15);
 assert(f.chart.tabOpen&&f.chart.heading==='Chart'&&f.chart.rows>0&&!f.closed.tabOpen);
 assert(f.working.tabOpen&&f.working.heading==='Repairs'&&f.working.rows>0&&f.working.scars[0].inside);
 assert(f.deck.deck&&!f.deck.cabin&&!f.deck.scars[0].inside&&f.returned.cabin&&f.returned.scars[0].inside);
 assert(!f.sealed.scars.length&&f['outer-skin'].scars.some(m=>m.burn&&!m.robot&&!m.inside));
 assert(f.flare.field>0&&f.flare.shield>0&&f.flare.layers.field.passed>0);
 assert(!f.intact.ships[0].cuts.length&&f.cutout.ships[0].cuts.length===1&&f.cutout.layers['near-10-1'].cut>0);
 for(const k of ['02','05','10','24']){
  const frame=f['skin-'+k];assert.equal(frame.ships[0].design,+k);assert.equal(frame.ships[0].sections,7);
  assert(frame.layers['near-'+Number(k)+'-1'].passed>0);
 }
 const finishes=s.entries.filter(v=>isFinish(v.name)),views=s.views.filter(v=>isFinish(v.name));
 assert.equal(views.length,30);assert.equal(finishes.length,before?30:15);
 assert.equal(unique(names(finishes)).length,15);
 assert.deepEqual(names(s.entries.filter(t=>!isFinish(t.name))),visible);
 for(const t of s.entries){
  assert.deepEqual(t.uploads,[t.first]);assert.equal(t.mips,1);
  assert.equal(t.levels,1+Math.floor(Math.log2(Math.max(t.width,t.height))));
  assert.equal(t.format,(!isFinish(t.name)||t.name.endsWith('/base'))?0x8c43:0x8058); // sRGB8_ALPHA8 / RGBA8
  if(isFinish(t.name))assert.deepEqual([t.width,t.height],[1024,1024]);
  else assert.equal(t.first,'tick-29');
 }
 for(const name of unique(names(views))){
  const pair=views.filter(t=>t.name===name);assert.equal(pair.length,2);
  assert.equal(pair[0].id===pair[1].id,!before,name);
  assert.equal(pair.filter(t=>t.flip).length,before?1:0);
  assert.equal(pair.filter(t=>t.auto).length,before?2:0);
  assert.deepEqual(pair.map(t=>t.matrix[4]).sort(),before?[1,1]:[-1,1]);
 }
 const firstRepair=finishes.filter(t=>t.first==='tick-30'),cabin=finishes.filter(t=>t.first==='cabin');
 assert.deepEqual(names(firstRepair),before?second.layers.drone.finish:[]);
 assert.deepEqual(names(cabin),before?f.cabin.layers.cabin.finish.filter(k=>!second.layers.drone.finish.includes(k)):[]);
 assert.equal(finishes.filter(t=>t.first==='tick-29').length,15);
 const payload=rows=>({uploads:rows.length,base:sum(rows.map(t=>4*t.width*t.height)),mipped:sum(rows.map(t=>t.bytes))});
 return {firstRepair:payload(firstRepair),cabin:payload(cabin),allFinishes:payload(finishes),farDepthWitnesses:visible.filter(k=>k.startsWith('far/')).length};
}
function pixels(a,b){
 const p=PNG.sync.read(a),q=PNG.sync.read(b);
 assert.equal(p.width,960);assert.equal(p.height,540);assert.equal(q.width,p.width);assert.equal(q.height,p.height);
 let n=0,rgb=0,peak=0,above=0,dark=0,bright=0;
 const hist=new Uint32Array(256);
 for(let i=0;i<p.data.length;i+=4){
  let d=0;
  for(let j=0;j<3;j++){
   const x=Math.abs(p.data[i+j]-q.data[i+j]);d=Math.max(d,x);rgb+=x;
  }
  assert.equal(p.data[i+3],q.data[i+3]);if(d)n++;if(d>10)above++;peak=Math.max(d,peak);hist[d]++;
  if(p.data[i]<50)dark++;if(p.data[i]>150)bright++;
 }
 assert(dark>2000&&bright>200,'empty or uniform frame');
 const count=p.width*p.height;let subtotal=0;
 const p99=hist.findIndex(x=>(subtotal+=x)>=count*.99);
 return {differentPixels:n,above10:above,peak,p99,meanRGB:rgb/(3*count)};
}
export function verify(dir,filename='result.json'){
 const report=JSON.parse(read(dir,filename)),{before,after}=report.cases;
 for(const [k,v] of Object.entries(provenance))assert.equal(report.provenance[k],v,k);
 assert.equal(report.provenance.probe,sha(read(here,'probe.mjs')));
 assert.equal(report.provenance.runner,sha(read(here,'run.mjs')));
 assert.equal(before.loader,sha(read(root,'Playtest/QA-LOD-Fleet/assets.js')));
 assert.equal(after.loader,sha(read(root,'Playtest/src/assets.js')));
 assert.notEqual(before.loader,after.loader);assert.notEqual(before.sourceBundle,after.sourceBundle);
 assert.deepEqual(before.browser,after.browser);assert.deepEqual(before.hashes,after.hashes);
 for(const [k,v] of Object.entries(before.hashes))assert.equal(manifest[k],v,k);
 assert.deepEqual(before.far,after.far);assert.deepEqual(before.orders,after.orders);
 assert.equal(new Set(before.decodes).size,22);assert.deepEqual(before.decodes,after.decodes);
 assert.deepEqual(before.orders,['cabin','tab:1','tab:1','tab:4','repair','tab:4','deck','cabin','helm','look','flare','helm']);
 const budget={before:checkRun(before,true),after:checkRun(after,false)};
 const frames={},images={};
 assert.deepEqual(Object.keys(before.frames),report.plan);assert.deepEqual(Object.keys(after.frames),report.plan);
 for(const k of report.plan){
  const a=before.frames[k],b=after.frames[k],level=+!k.startsWith('tick-');
  assert.equal(a.level,level);assert.equal(a.post,level);assert.equal(a.shadow,!!level);
  assert.equal(a.tabOpen,!!a.tab);
  const comparable=({counts:{textures,...counts},finishMatrixCalls,png,hud,...rest})=>({counts,...rest});
  assert.deepEqual(comparable(a),comparable(b),'non-finish render state changed at '+k);
  assert.equal(b.finishMatrixCalls,0,k);assert(a.finishMatrixCalls>0,k);
  const saved=a.counts.textures-b.counts.textures;
  assert.equal(saved,k==='tick-29'?0:['tick-30','tick-30-starboard','helm'].includes(k)?9:15,k);
  frames[k]={textures:[a.counts.textures,b.counts.textures],finishUpdates:[a.finishMatrixCalls,b.finishMatrixCalls],calls:a.counts.calls,triangles:a.counts.triangles};
  for(const ext of a.hud?['png','hud']:['png']){
   const name=k+(ext==='hud'?'-hud':'')+'.png';const old=read(dir,'before',name),now=read(dir,'after',name);
   assert.equal(sha(old),a[ext],name);assert.equal(sha(now),b[ext],name);
   const delta=images[name]=pixels(old,now);
   // Static skins are unaffected; flipped procedural views can differ by filter rounding.
   if(!a.layers.cabin&&!a.layers.deck&&!a.layers.drone)assert.equal(delta.differentPixels,0,name);
   assert(delta.peak<=1&&delta.differentPixels<=100,name+': '+JSON.stringify(delta));
  }
 }
 const all=Object.values(images),a=budget.before.allFinishes,b=budget.after.allFinishes;
 return {summary:{frames:report.plan.length,images:all.length,identical:all.filter(x=>!x.differentPixels).length,
  worstMeanRGB:Math.max(...all.map(d=>d.meanRGB)),worstP99:Math.max(...all.map(d=>d.p99)),avoidedMipBytes:a.mipped-b.mipped,
  firstRepairSaved:budget.before.firstRepair.mipped,farMipBytes:sum(before.far.map(m=>m.mipBytes))},budget,frames,images};
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
 const dir=local(out,process.argv[2]),result=verify(dir);
 assert.deepEqual(result,JSON.parse(read(dir,'comparison.json')));
 if(existsSync(join(dir,'first-result.json'))){
  assert.deepEqual(verify(dir,'first-result.json'),result);
  console.log('Repeat verified against both raw observations and the same capture hashes.');
 }
 console.log(result.summary);
}
