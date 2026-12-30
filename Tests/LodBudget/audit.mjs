// node --no-warnings Tests/LodBudget/audit.mjs (no WebGL, browser, app build or server)
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {WebGLRenderList} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLRenderLists.js';
import {WebGLMaterials} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLMaterials.js';
import {WebGLProperties} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLProperties.js';
import {stats} from '../FleetPerf/metrics.mjs';
import {T,Ocean,Debris,tape,load,keys,asset,model,meshes,sha,geometryDigest,allMaps,rgbaBytes,allocation,capture,reports,source,candidate,out} from './inputs.mjs';
const nsum=a=>a.reduce((s,x)=>s+x,0);
const unique=a=>[...new Set(a)];
const bytes=g=>g.index.array.byteLength+nsum(Object.values(g.attributes).map(a=>a.array.byteLength));
const textureBytes=a=>({count:a.length,base:nsum(a.map(t=>rgbaBytes(t).base)),mipped:nsum(a.map(t=>rgbaBytes(t).total))});
const small=n=>+n.toFixed(4);
function inventory(y){
 const assets={},dupes=[],seen=new Map(),images=new Map(),attributes=new Set();
 for(const key of keys){
  const glb=asset(`hull/${key}.glb`),doc=JSON.parse(glb.subarray(20,20+glb.readUInt32LE(12)));
  const objects=meshes(model(y,key)),geos=unique(objects.map(o=>o.geometry));
  const textures=unique(objects.flatMap(o=>allMaps(o.material)).filter(t=>doc.images.some(x=>x.name===t.name)));
  assert.equal(textures.length,doc.images.length);
  const stat=assets[key]={sha256:sha(glb),file:glb.length,geometry:nsum(geos.map(bytes)),meshes:geos.length,triangles:nsum(geos.map(g=>g.index.count/3)),
   png:nsum(doc.images.map(x=>doc.bufferViews[x.bufferView].byteLength)),...textureBytes(textures),curtains:objects.filter(o=>o.name.startsWith('Curtain_')).length,repeatAttributeBytes:0};
  for(const o of objects){
   const g=o.geometry,k=geometryDigest(g),id=key+'/'+o.name;
   if(seen.has(k))dupes.push({original:seen.get(k),copy:id,bytes:bytes(g)});else seen.set(k,id);
   for(const [slot,a] of Object.entries({...g.attributes,index:g.index})){
    const signature=slot+':'+a.array.constructor.name+':'+a.itemSize+':'+sha(a.array);
    if(attributes.has(signature))stat.repeatAttributeBytes+=a.array.byteLength;attributes.add(signature);
   }
  }
  for(const t of textures){const id=t.image.width+'x'+t.image.height+':'+sha(t.image.data);assert(!images.has(id),t.name+' duplicate of '+images.get(id));images.set(id,t.name);}
 }
 const sum=far=>Object.fromEntries(Object.keys(assets['02']).filter(k=>k!=='sha256').map(k=>[k,nsum(keys.filter(id=>id.startsWith('lod/')===far).map(id=>assets[id][k]))]));
 return {assets,hero:sum(false),far:sum(true),identicalGeometry:dupes,distinctRGBA:images.size};
}
const sample=(a,key)=>{const v=a.map(f=>f[key]).filter(Number.isFinite);const {n,p50,p95,max}=stats(v);return {n,p50:small(p50),p95:small(p95),max:small(max)};};
function window(a){
 const fresh=a.filter((_,i)=>!(i%2)),held=a.filter((_,i)=>i%2);
 return {submit:sample(a,'submitMs'),draw:sample(a,'drawMs'),snapOnPacket:sample(fresh,'snapshotMs'),drawOnPacket:sample(fresh,'drawMs'),drawHeld:sample(held,'drawMs'),gpu:sample(a,'gpuMs'),
  frozenGeometry:unique(a.map(x=>x.geometries)),frozenTextures:unique(a.map(x=>x.textures)),programs:unique(a.map(x=>x.programs)),
  calls:sample(a,'calls'),triangles:sample(a,'triangles'),slowest:a.slice().sort((x,y)=>y.submitMs-x.submitMs).slice(0,3).map(x=>[x.tick,small(x.submitMs),small(x.drawMs),x.geometries,x.textures])};
}
function trace(kind,row){
 const a=JSON.parse(capture(kind,row.key+'.json')).frames;
 assert.equal(a.length,reports[kind].plan.frames*reports[kind].plan.rounds);
 for(const [i,f] of a.entries()){
  const pkt=tape[row.name][(reports[kind].plan.warm+i%reports[kind].plan.frames)>>1];
  assert.equal(pkt.world.frame,f.tick);assert.equal(pkt.world.holes.length,f.holes);assert.equal(pkt.world.shots.length,f.shots);
  assert(Math.abs(f.drawMs+f.snapshotMs-f.submitMs)<1e-6);
 }
 const stable=a.filter((f,i)=>a[i-1]?.round===f.round&&a[i-1].geometries===f.geometries&&a[i-1].textures===f.textures);
 return {pooled:window(a),sameResourceCounts:{draw:sample(stable,'drawMs'),submit:sample(stable,'submitMs')},rounds:unique(a.map(x=>x.round)).map(i=>window(a.filter(x=>x.round===i))),
  jumps:a.flatMap((v,i)=>{const prev=a[i-1];if(!prev||prev.round!==v.round||prev.textures===v.textures&&prev.geometries===v.geometries)return [];
   return [{round:v.round,tick:v.tick,geometry:v.geometries-prev.geometries,textures:v.textures-prev.textures,submitMs:small(v.submitMs),drawMs:small(v.drawMs)}];})};
}
function robotCost(y){
 const bank=meshes(y.interior('robot')),drone=unique(bank.flatMap(o=>allMaps(o.material)));
 const hull=unique(keys.filter(k=>model(y,k)).flatMap(k=>meshes(model(y,k))).flatMap(o=>allMaps(o.material)));
 const extra=drone.filter(t=>!hull.some(a=>allocation(a)===allocation(t)));
 return {geometries:bank.length,geometryBytes:nsum(bank.map(o=>bytes(o.geometry))),views:drone.length,
  sameSource:drone.filter(t=>hull.some(x=>x.source===t.source)).length,extraKeys:textureBytes(extra)};
}
// Exercise the real frozen snapshot, LOD, damage, flutter, plumes, crest, camera and repair visibility paths.
// One deterministic CPU pass per field. Only saved Chromium windows supply timing. No simulated GPU times.
function createOcean(y,level){
 const o=Object.assign(Object.create(Ocean.prototype),{yard:y,level,scene:new T.Scene(),camera:new T.PerspectiveCamera(51,16/9,.14,12000),
  pose:new T.Quaternion(),look:new T.Matrix4(),fleet:new Map(),people:new Map(),cabin:new T.Group(),market:new T.Group(),post:{},az:90,el:10,zoom:102});
 o.fx=new Debris(o.scene,y.interior('robot'));
 return o;
}
function split(y){
 const o=createOcean(y,0),seen=new Set(),rows=[];
 const template=new Set(keys.filter(k=>model(y,k)).flatMap(k=>meshes(model(y,k))).map(m=>m.geometry));
 for(const pkt of tape.cycle0){
  const w=pkt.world,h=w.people.find(x=>x.id===pkt.id),home=w.ships.find(x=>x.id===h.ship);
  o.snapshot(pkt,home,h);const previous=seen.size;
  for(let frame=0;frame<3;frame++){
   const current=o.fleet.get(o.s.id),eye=o.lastVessel===o.s.id?o.camera.position:null;
   for(const b of o.fleet.values()){
    b.frame(w,1/120,false,false,b===current,b.next.distanceTo(current.next),eye);
    if(b.root.visible)b.model.traverseVisible(x=>{if(x.isMesh&&template.has(x.geometry))seen.add(x.geometry);});
   }
   o.observe(1/120,false);
  }
  rows.push({tick:w.frame,split:w.ships.filter(s=>s.mode===3).length,templatesSeen:seen.size,newTemplates:seen.size-previous});
 }
 for(const b of o.fleet.values())b.dispose();o.fx.reset();return rows;
}
const bench={};
// Time only r174's CPU material refresh in interleaved batches. Do not treat this as GL submission time.
function refreshCost(group){
 const refresh=WebGLMaterials(null,WebGLProperties()).refreshMaterialUniforms,order=Object.keys(group);
 const runs={},times={},batch=400;
 for(const kind of order){
  const mats=group[kind],uniforms=mats.map(()=>T.UniformsUtils.clone(T.ShaderLib.standard.uniforms));
  runs[kind]=()=>{for(let i=0;i<batch;i++)for(let j=0;j<mats.length;j++)refresh(uniforms[j],mats[j],1,720,null);};
  times[kind]=[];
 }
 for(let i=0;i<18;i++)for(let j=0;j<order.length;j++){
  const kind=order[(i+j)%order.length],t=process.hrtime.bigint();runs[kind]();
  if(i>=3)times[kind].push(small(Number(process.hrtime.bigint()-t)/(batch*1000)));
 }
 return {unit:'microseconds per opaque hull material list, CPU only',batch,warm:3,samples:times,
  medians:Object.fromEntries(order.map(k=>[k,stats(times[k]).p50]))};
}
function replay(y,row,kind){
 const o=createOcean(y,row.level);
 const list=WebGLRenderList(),refresh=WebGLMaterials(null,WebGLProperties()).refreshMaterialUniforms,uniforms=T.UniformsUtils.clone(T.ShaderLib.standard.uniforms);
 const template=new Set(keys.filter(k=>model(y,k)).flatMap(k=>meshes(model(y,k))).map(m=>m.geometry));
 const seen=new Set(),seenMat=new Set(),state=createHash('sha256'),dynamic=new Map(),stats=[],byMaterial={};
 const old=T.Texture.prototype.updateMatrix;let uvWork=0,firstRepair=null,swaps=0,newGeometry=0,newMaterial=0,clock=0;
 const fixed=Object.getOwnPropertyDescriptor(performance,'now');Object.defineProperty(performance,'now',{configurable:true,value:()=>clock});
 T.Texture.prototype.updateMatrix=function(){uvWork++;return old.call(this);};
 try{
  for(let i=0;i<tape[row.name].length*2;i++){
   const pkt=tape[row.name][i>>1],w=pkt.world,h=w.people.find(x=>x.id===pkt.id),home=w.ships.find(x=>x.id===h.ship);
   const dt=1/120;clock=i*dt*1000;
   if(!(i%2))o.snapshot(pkt,home,h);
   assert.equal(h.room,1);assert.equal(o.fleet.size,row.audits[0].count.loaded);
   const current=o.fleet.get(o.s.id),eye=o.lastVessel===o.s.id&&o.lastRoom===h.room?o.camera.position:null;
   for(const [id,b] of o.fleet){
    const local=id===o.s.id,prev=b.model;
    b.frame(w,dt,false,false,local,local?0:b.next.distanceTo(current.next),eye);
    if(i>=40&&b.model!==prev)swaps++;
    if(!b.root.visible||b.sections.some(x=>!x?.visible))throw Error('incomplete ship');
    state.update(JSON.stringify([id,b.distant,b.damage.rev,[...b.damage.anchor],b.damage.holes,b.damage.inverse.elements,b.wake.jets.map(x=>[x.mesh.visible,x.mesh.scale.z,x.mesh.material.opacity])]));
   }
   if(!firstRepair){for(const [id,obj] of o.fx.scars)if(obj.visible&&obj.userData.drone.visible){firstRepair={tick:w.frame,id};break;}}
   o.observe(dt,false);o.scene.updateMatrixWorld();list.init();
   let total=0,tris=0,mutableBytes=0,mutableUploads=0;const visible=new Set();
   for(const [id,b] of o.fleet){
    let calls=0,triangles=0;
    b.model.traverseVisible(x=>{
     if(!x.isMesh)return;const g=x.geometry;visible.add(g);
     if(!seen.has(g)&&i>=40)newGeometry++;seen.add(g);
     for(const a of Object.values(g.attributes))if(a.usage===T.DynamicDrawUsage&&dynamic.get(a)!==a.version){dynamic.set(a,a.version);mutableBytes+=a.array.byteLength;mutableUploads++;}
     const push=(m,group)=>{
      if(!seenMat.has(m)&&i>=40)newMaterial++;seenMat.add(m);
      calls++;triangles+=(group?group.count:g.index.count)/3;
      list.push(x,g,m,0,x.matrixWorld.elements[14],group);
     };
     if(Array.isArray(x.material))for(const group of g.groups)push(x.material[group.materialIndex],group);else push(x.material,null);
    });
    total+=calls;tris+=triangles;
    if((i%2)===1)for(const a of row.audits.filter(a=>a.tick===w.frame)){
     const saved=a.rows.find(x=>x.id===id);assert.equal(saved.calls,calls,row.key+' #'+id);assert.equal(saved.triangles,triangles,row.key+' #'+id);
    }
   }
   list.finish();list.sort();uvWork=0;let prev=null,refreshes=0,slots=0;
   if(i===40&&row.level===0)(bench[row.key]??={})[kind]=unique(list.opaque.map(x=>x.material));
   for(const {material:m} of list.opaque){
    if(m===prev)continue;prev=m;assert(m.isMeshStandardMaterial);refreshes++;slots+=allMaps(m).length;
    if(i===40){const name=m.name||'crest';const row=byMaterial[name]??={refreshes:0,slots:0};row.refreshes++;row.slots+=allMaps(m).length;}
    refresh(uniforms,m,1,720,null);
   }
   if(i>=40)stats.push({total,tris,unique:visible.size,staticCount:[...visible].filter(g=>template.has(g)).length,
    liveCurtains:dynamic.size/2,refreshes,slots,uvWork,mutableBytes,mutableUploads});
  }
 }finally{
  T.Texture.prototype.updateMatrix=old;if(fixed)Object.defineProperty(performance,'now',fixed);else delete performance.now;
  for(const b of o.fleet.values())b.dispose();o.fx.reset();
 }
 assert.equal(stats.length,120);assert.equal(swaps+newGeometry+newMaterial,0);
 return {frames:stats.length,swaps,newGeometry,newMaterial,firstRepair,byMaterial,stateSHA:state.digest('hex'),
  ...Object.fromEntries(Object.keys(stats[0]).map(k=>[k,unique(stats.map(x=>x[k]))])),
  changedBufferBytes:nsum(stats.map(x=>x.mutableBytes)),changedBufferEvents:nsum(stats.map(x=>x.mutableUploads))};
}
const result={scope:'CPU operation counts, staged GLBs and recorded Chromium windows. No live GPU/VRAM/timing claim.',
 tape:reports.fleet.tapeSHA,sourceSHA:sha(source('Fleet','assets.js')),privateSHA:sha(candidate()),timings:{},cpu:{},cache:{},repair:{},split:{}};
for(const kind of ['detail','fleet','private']){
 const y=await load(kind),r=reports[kind==='private'?'fleet':kind];result.cpu[kind]={};
 if(kind==='fleet')result.inventory=inventory(y);
 result.repair[kind]=robotCost(y);
 result.split[kind]=split(y);
 if(kind!=='private')result.timings[kind]={};
 for(const row of r.rows){
  if(kind!=='private')result.timings[kind][row.key]=trace(kind,row);
  const s=result.cpu[kind][row.key]=replay(y,row,kind);
  console.log(kind,row.key,'hull calls',s.total,'geo',s.unique,'static',s.staticCount,'live',s.liveCurtains,'refresh',s.refreshes,'slots',s.slots,'UV recomputes',s.uvWork,'dirty bytes',s.changedBufferBytes,s.firstRepair);
  if(kind==='private'){
   const {uvWork,...other}=s,{uvWork:before,...baseline}=result.cpu.fleet[row.key];assert.deepEqual(other,baseline);assert(uvWork[0]<before[0]);
  }
 }
}
const {detail:d,fleet:f}=reports;
assert.deepEqual(result.split.private,result.split.fleet);
assert.equal(result.split.fleet[1].newTemplates,result.inventory.hero.curtains);
assert.equal(result.split.detail[1].newTemplates,0);
const diff=(a,b)=>({backing:b.heap.backingStorageSize-a.heap.backingStorageSize,geometries:b.geometries-a.geometries,textures:b.textures-a.textures,programs:b.programs-a.programs});
result.cache.prepared=diff(d.prepared,f.prepared);
for(const [i,r] of f.rows.entries()){
 const k=r.key,c=result.cache[k]=diff(d.rows[i].live,r.live);
 const hero=result.cpu.detail[k],fleet=result.cpu.fleet[k];
 assert.equal(c.backing,result.inventory.far.geometry);assert.equal(c.textures,result.inventory.far.count);
 assert.equal(hero.changedBufferBytes,fleet.changedBufferBytes);assert.equal(hero.changedBufferEvents,fleet.changedBufferEvents);
 if(r.level===0)assert.equal(c.geometries,result.inventory.far.meshes-fleet.liveCurtains[0]);else assert.equal(c.geometries,result.inventory.far.meshes);
}
for(const [i,l] of f.lifecycle.entries()){
 const rows=l.cycles.map((c,j)=>diff(d.lifecycle[i].cycles[j].empty,c.empty));
 for(const r of rows){assert.equal(r.geometries,result.inventory.far.meshes);assert.equal(r.textures,result.inventory.far.count);assert.equal(r.programs,0);}
 result.cache[['Lean-empty','High-empty'][i]]=rows;
}
for(const kind of ['detail','fleet']){
 const jump=result.timings[kind]['Lean-packed'].jumps.find(x=>x.textures>0),cost=result.repair[kind];
 assert.equal(jump.tick,result.cpu[kind]['Lean-packed'].firstRepair.tick);assert.equal(jump.geometry,cost.geometries);assert.equal(jump.textures,cost.extraKeys.count);
}
assert.equal(result.repair.private.extraKeys.count,0);assert.equal(result.cache.prepared.backing,result.inventory.far.geometry);
result.refreshCost=Object.fromEntries(Object.entries(bench).map(([key,v])=>[key,refreshCost(v)]));
console.log('split',result.split,'CPU refresh us',Object.values(result.refreshCost).map(x=>x.medians));
console.log('hero',result.inventory.hero,'far',result.inventory.far,'dups',result.inventory.identicalGeometry,'repair',result.repair);
mkdirSync(out,{recursive:true});writeFileSync(join(out,'summary.json'),JSON.stringify(result,null,2)+'\n');
