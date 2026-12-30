import assert from 'node:assert/strict';
import {readFileSync as read,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {out,sha,test} from './lab.mjs';
import {views as catalog} from './views.mjs';
import {summarize} from './perf.mjs';
const [name='Live',control='AA',haze='Haze',cost='Cost',archive='Sweep']=process.argv.slice(2);
for(const arg of [name,control,haze,cost,archive])assert(/^[\w-]+$/.test(arg));
const load=(dir,id)=>JSON.parse(read(join(out,dir,id+'.json'))),image=(dir,id,hash)=>assert.equal(sha(read(join(out,dir,id))),hash,id);
const receipt=load(name,'receipt'),views=load(name,'views');
const keyset=[...Object.keys(catalog),'PacificLean','BajaLean','CitiesLean'].sort();
const all=Object.keys(views).sort();assert.deepEqual(all,keyset);
const high=all.filter(k=>!k.endsWith('Lean'));
function proof(meta){
  assert.equal(meta.fulfilled,39);assert.equal(meta.fulfilled,Object.keys(meta.art).length);assert.deepEqual(meta.warnings??[],[]);
  assert.deepEqual(meta.art,receipt.art);assert.deepEqual(meta.gpu,receipt.gpu);assert.equal(meta.tape,receipt.tape);
  assert.equal(meta.original,receipt.original);assert.equal(meta.gpu.exposure,1.02);
  assert.equal(meta.gpu.w,1280);assert.equal(meta.gpu.h,720);
}
function isControl(aa){
  assert.deepEqual(Object.keys(aa).sort(),keyset);
  for(const k of high){assert(Object.values(aa[k].mismatch).every(x=>x===0),`control mismatch: ${k}`);assert.equal(aa[k].hashes.A,aa[k].hashes.B);}
  for(const k of all.filter(k=>!high.includes(k)))assert(aa[k].mismatch.raw<1500,`Lean repeatability: ${k}`);
}
function improves(w){
  const p=w.Pacific.regions,s=w.Desert.regions,b=w.Baja.regions,c=w.Overcast.regions.cloudCore;
  assert(p.core.n>800&&p.core.rise>22&&p.core.B<215,'clear sea lacks a localized reflected sun');
  assert(p.outer.n>10000&&p.outer.rise< -2&&p.outer.rise> -22,'broad ocean wash or excessive darkening');
  assert(s.landCore.n>800&&s.landCore.rise< -4&&s.landCore.rough>.73,'dry glint');
  assert(b.core.n>300&&b.landCore.n>150&&b.core.rise>22&&b.landCore.rise< -4,'coast inversion');
  assert(b.core.B-b.landCore.B>2*Math.abs(b.core.A-b.landCore.A),'weak coastal separation');
  const retention=(c.sceneB-c.sceneA)/(c.surfaceB-c.surfaceA);
  assert(c.n>250&&c.cloud>.7&&c.rise<p.core.rise*.22&&Math.abs(retention-(1-.79*c.cloud))<.04,'cloud gate');
  for(const name of ['Atlantic','DateLine','Coast','Grazing'])assert(w[name].regions.core.rise>22,name);
  assert(w.Greenland.regions.landCore.rise<0&&w.Greenland.regions.landCore.rough>.73,'ice treated as ocean');
  assert(w.Terminator.counts.glint===0&&Math.abs(w.Terminator.regions.dusk.rise)<1,'dusk regression');
  assert(w.Cities.counts.cityCount>20000&&Object.values(w.Cities.mismatch).every(x=>x===0),'night response changed');
  assert(w.CitiesLean.mismatch.raw<300&&w.CitiesLean.max<24,'direct night change above repeat noise');
  assert(w.Launch.near>50000&&w.Launch.nearChange===0,'foreground light drift');
  return {retention,veilShare:p.outer.veil/p.outer.surfaceA,coreSpecular:p.core.spec/p.core.surfaceA,
    coastContrast:['A','B'].map(k=>Math.abs(b.core[k]-b.landCore[k]))};
}
proof(receipt);
if(receipt.control){isControl(views);improves(views);assert.fail('A/A cannot qualify');}
const result={patch:receipt.patch,base:receipt.base,views:all.length,high:high.length};
const aa=load(control,'views'),old=load(archive,'views'),history=load(archive,'receipt');
const cr=load(control,'receipt');proof(cr);assert(cr.control&&cr.trial===cr.original);isControl(aa);
assert.throws(()=>improves(aa),/clear sea lacks a localized reflected sun/);
assert.equal(cr.rebuiltJS,receipt.rebuiltJS);assert.deepEqual(cr.modules,receipt.modules);
proof(history);assert.equal(history.retailJS,history.rebuiltJS);assert.equal(history.trial,receipt.trial);
assert.equal(receipt.patch,sha(read(join(test,'OceanGlass.diff'))));
const totals={};
for(const k of all){
  const f=views[k];assert.equal(f.z,0);assert.equal(f.mismatch.flow??0,0);assert.equal(f.skyChange,0);
  assert.equal(f.meta.scale,965);assert.equal(f.meta.cloudRadius,973);assert.deepEqual(f.meta,aa[k].meta);
  assert.equal(f.calls,aa[k].calls);assert.equal(f.triangles,aa[k].triangles);
  for(const [id,hash] of Object.entries(f.hashes))image(name,`${k}-${id}.png`,hash);
  if(!high.includes(k))continue;
  assert.deepEqual(f.hashes,old[k].hashes,`04.4 visual drift: ${k}`);assert.equal(f.hashes.A,aa[k].hashes.A);
  if(!f.counts)continue;
  const c=f.counts;assert.equal(c.glint,c.waterGlint,k);assert.equal(c.landLeak,0,k);assert.equal(c.nightLeaks,0,k);
  assert.equal(f.regions.globe.clipA,0);assert.equal(f.regions.globe.clipB,0);
  for(const key of Object.keys(c))if(key!=='coreDelta')totals[key]=(totals[key]||0)+c[key];
}
assert(totals.glint>75000&&totals.landCount>1000000&&totals.nightCount>500000);
result.totals=totals;result.contrast=improves(views);
const maps=load(name,'maps');assert.equal(maps.maps.Earth,receipt.art['surface/Earth.png']);assert.equal(maps.maps.Night,receipt.art['surface/Night.png']);
assert(maps.strongFractionOfWet>.98&&maps.pixels===4096*2048&&!maps.falseOnReferenceDry&&!maps.brightCityFalse);
assert(maps.original.dryInterior>1900000&&!maps.original.strongOnDryInterior&&maps.stockSmoothness.at(-1)<.39);
const unity=load(name,'unity');assert.equal(unity.patch,receipt.patch);assert.equal(unity.trial,receipt.trial);
assert.equal(unity.shader,sha(read(join(test,'OceanGlass.shader'))));assert.equal(unity.unityZip,receipt.Unity);
assert.equal(unity.programs['GBuffer '].Frag.samples,unity.baseline.samples);assert(unity.programs['GBuffer '].Frag.slots<unity.baseline.slots+80);
assert.equal(Object.keys(unity.programs).length,7);
for(const key of ['ShadowCaster','MotionVectors','DepthOnly']){
  assert(unity.programs[key].Vert.bytes&&unity.programs[key].Frag.bytes);
  assert.deepEqual(unity.litByteIdentical[key],['Frag','Vert']);
}
for(const targets of [unity.targets,unity.liveTargets])assert(targets.length===2&&targets.every(t=>t.files>=64));
const probes=load(name,'probes');assert.deepEqual(unity.probes.map(({dx,...row})=>row),probes);
assert(probes.length>=27&&unity.maxError<3e-5);
for(const sample of probes){const {normal,key}=sample.input,mu=normal.reduce((s,n,i)=>s+n*key[i],0);
  const v=Math.max(0,Math.min(1,(mu+.26)/.48));assert(Math.abs(1-v*v*(3-2*v)-sample.gl[1])<1e-5);
  if(['wet-mirror','flight-center','fallback-center'].includes(sample.name))assert(Math.abs(sample.gl[0]-.41)<1e-5);
  if(['ice','dry-mirror','city-mirror'].includes(sample.name))assert(Math.abs(sample.gl[0]-.77)<1e-5);
}
result.unity={managed:unity.targets.length+unity.liveTargets.length,passPairs:Object.keys(unity.programs).length,probes:probes.length,maxError:unity.maxError};
const motion=load(name,'motion');result.motion={};
assert.deepEqual(Object.keys(motion).sort(),['coast','held','inland','orbit','pan','spin']);
const dist=([a,b],[c,d])=>Math.hypot(c-a,d-b);
for(const [id,{roll:r,hashes,reel}] of Object.entries(motion)){
  for(const [no,hash] of Object.entries(hashes))image(name,`${id}-${no}.png`,hash);
  if(['pan','inland','coast'].includes(id))image(name,id+'.webp',reel);
  assert.equal(r.length,48);assert(r.every((p,i)=>p.step===i&&p.frame===r[0].frame+(id==='held'?0:Math.floor(i/2))));
  const max=k=>Math.max(...r.map(a=>a[k]??0));
  const row=result.motion[id]={frames:r.length,goal:dist(r[0].goal,r.at(-1).goal),maxDelta:max('peak'),maxMeanSecond:max('unstable'),worstP99:max('p99')};
  assert(row.maxMeanSecond<2.5&&row.worstP99<(id==='coast'?27:10));
  if(id==='inland'){assert(r.every(p=>p.mass===0&&p.core<0&&p.peak<5));continue;}
  row.travel=dist(r[0].center,r.at(-1).center);row.maxStep=Math.max(...r.slice(1).map((p,i)=>dist(p.center,r[i].center)));
  row.maxOffset=max('error');assert(row.maxStep<2&&row.maxOffset<12&&r.every(p=>p.mass>10000));
  if(id==='held')assert(row.maxStep<1&&row.travel<1);
  if(id==='pan')assert(row.goal>25&&Math.abs(row.travel-row.goal)<2);
}
const restore=result.recovery=load(name,'recovery');assert(restore.lost&&restore.recovered&&!restore.changed&&restore.pre>0&&restore.pre===restore.post);
for(const label of [cost,haze]){const m=load(label,'receipt');proof(m);assert.equal(m.patch,receipt.patch);assert.equal(m.rebuiltJS,receipt.rebuiltJS);}
const bands=load(haze,'ablation');result.lean={};
for(const key of ['Pacific','Baja','Cities']){
  const full=bands[key+'-Lean-Full'].regions,no=bands[key+'-Lean-NoHaze'].regions;
  const {clipA,clipB}=full.globe;assert(clipB<=clipA+.0001&&no.globe.clipB===0);
  result.lean[key]={clipA,clipB,withoutHaze:no.globe.clipB,coreClip:full.core?.clipB};
}
for(const [id,q] of Object.entries(bands))for(const [arm,digest] of Object.entries(q.hashes))image(haze,`${id}-${arm}.png`,digest);
const timings=[];
for(const [label,prefix] of [[name,''],[cost,'Baja1-'],[cost,'Atlantic-'],[cost,'Baja2-']]){
  const rows=load(label,prefix+'timing');assert.equal(rows.length,7);assert.deepEqual(rows.map(summarize),load(label,prefix+'cost'));
  for(const q of rows){assert.equal(q.samples.length,48);assert(q.samples.every(({A,B,order},i)=>order===(i%2?'BA':'AB')&&A.calls===B.calls&&A.triangles===B.triangles&&A.ns>0&&B.ns>0));
    timings.push(q);}
}
result.gpu={};
for(const mode of ['surface','high','lean'])for(const control of [true,false]){
  const group=timings.filter(q=>q.mode===mode&&q.control===control),samples=group.flatMap(q=>q.samples);
  const summary=summarize({...group[0],samples});result.gpu[mode+(control?'AA':'AB')]={...summary,pairs:samples.length,pairedMedians:group.map(q=>summarize(q).pair.p50)};
  if(!control)assert(summary.pair.p50<.03,'material cost above investigation threshold');
}
writeFileSync(join(out,name,'verified.json'),JSON.stringify(result,null,2)+'\n');
console.log('PASS',name,'matched',result.views,'release High hashes',result.high,'control rejected; all captures, motion, maps, GPU windows and compiles verified.');
console.log(result);
