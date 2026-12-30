// Compare actual runtime geometry, not typography strings or camera mocks.
import {readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';import {createRequire} from 'node:module';
import {resolve,join} from 'node:path';import assert from 'node:assert/strict';
const root=fileURLToPath(new URL('../../',import.meta.url)),ev=join(root,'Evidence/Nameboard'),base=join(root,'Evidence/Release045/Source/Build 04.5');
const get=createRequire(join(root,'Playtest/package.json')),T=get('three');
const load=f=>JSON.parse(readFileSync(f,'utf8'));
function bundle(path){
 const code=get('esbuild').buildSync({entryPoints:[path],external:['three'],write:false,bundle:true,format:'cjs',platform:'node'});
 const m={exports:{}};new Function('module','require',code.outputFiles[0].text)(m,get);return m.exports;
}
const {Nameboard}=bundle(join(ev,'Applied/Playtest/src/nameboard.js')),{Stations}=bundle(join(base,'Playtest/src/stations.js'));
const tape=load(join(ev,'tape.json')),crowd=load(join(root,'Evidence/Binnacle/DayB.json'));
const cabin=new T.Group(),yard={surface:(...k)=>Object.freeze({code:k})},sign=new Nameboard(cabin,yard);
const stations=new Stations(cabin,new T.Group());
const layout=load(join(base,'Builds/Playtest/Flight/hull/cabin.json'));
function put(packet){
 const w=packet.world,h=w.people.find(p=>p.id===packet.id),s=w.ships.find(a=>a.id===(h.aboard||h.ship));
 sign.draw(w,s,h);sign.root.updateMatrixWorld(true);return {w,h,s};
}
const report={visits:{},sweep:{},layout:layout.length},tri=new T.Triangle(),normal=new T.Vector3();
function measure(){
 const box=new T.Box3().setFromObject(sign.root,true),meshes=[];let triangles=0,bytes=0;
 assert.deepEqual(sign.root.scale.toArray(),[-1,1,1]);assert.ok(sign.root.visible);
 assert.equal(sign.root.children.length,4);
 for(const m of sign.root.children){
  const g=m.geometry;assert.ok(m.receiveShadow&&!m.castShadow);
  const pos=Array.from(g.attributes.position.array),uv=Array.from(g.attributes.uv.array),ids=Array.from(g.index.array);
  assert.ok(pos.every(Number.isFinite)&&uv.every(Number.isFinite));
  for(let i=0;i<ids.length;i+=3){
   tri.setFromAttributeAndIndices(g.attributes.position,...ids.slice(i,i+3));
   assert.ok(tri.getArea()>1e-9,'degenerate face');assert.ok(tri.getNormal(normal).y>.5,'reversed face');
  }
  triangles+=ids.length/3;bytes+=g.index.array.byteLength+Object.values(g.attributes).reduce((s,a)=>s+a.array.byteLength,0);
  meshes.push({pos,uv,ids,finish:m.material.code});
 }
 return {meshes,triangles,bytes,box};
}
function close(a,b,tol=0.000002){assert.equal(a.length,b.length);for(let i=0;i<a.length;i++)assert.ok(Math.abs(a[i]-b[i])<tol,`${i}: ${a[i]} vs ${b[i]}`);}
function compare(a,b){
 assert.equal(a.length,b.length);
 a.forEach(({pos,uv,ids,finish},i)=>{close(pos,b[i].pos);close(uv,b[i].uv);assert.deepEqual(ids,b[i].ids);assert.deepEqual(finish,b[i].finish);});
}
const native=process.argv.includes('--managed')?load(join(ev,'managed.json')):null;
for(const name of ['02-hatch','05-hatch','10-hatch','24-hatch','24-hatch-long']){
 const {s,w,h}=put(tape[name]),{meshes,triangles,box,bytes}=measure();
 if(native)compare(meshes,native[name]);
 report.visits[name]={triangles,bytes};report.bounds=box;
 const refs=sign.root.children.map(m=>m.geometry);put(tape[name]);assert.ok(refs.every((g,i)=>g===sign.root.children[i].geometry));
 assert.ok(box.min.z>1.7&&box.max.z<3.51&&box.min.x>-1.4245&&box.max.x<1.4245&&box.min.y===0&&box.max.y<.03);
 // The flush lip touches planks only. A rotated box conservatively encloses every fitting, cylinders included.
 for(const f of layout){
  const angles=new T.Euler(0,-f.yaw*Math.PI/180,-f.bank*Math.PI/180,'YXZ');
  const transform=new T.Matrix4().makeRotationFromEuler(angles).setPosition(-f.x,f.y,f.z);
  const half=new T.Vector3(f.w,f.h,f.d).multiplyScalar(.5).addScalar(-.00001);
  const body=new T.Box3(half.clone().negate(),half).applyMatrix4(transform);
  assert.ok(!box.intersectsBox(body),'collision: '+f.tag);
 }
 for(const useLabel of ['Climb to deck','Man Starboard 2','Man Port 2']){
  stations.draw(w,s,h,{useLabel});const m=stations.lower.mesh,g=m.geometry;m.updateWorldMatrix(true,false);
  for(let i=0;i<g.drawRange.count;i+=3){
   tri.setFromAttributeAndIndices(g.attributes.position,...g.index.array.slice(i,i+3));
   for(const p of [tri.a,tri.b,tri.c]){p.applyMatrix4(m.matrixWorld);p.y=0;}
   assert.ok(!box.intersectsTriangle(tri),'station overlap '+useLabel);
  }
 }
}
const copy=structuredClone(tape['02-hatch']),{w,s,h}=put(copy);const cap=w.people.find(p=>p.rank===2),alt=w.people.find(p=>p.rank===1);
const shapes=new Set();
for(const ch of 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_'){
 cap.name=ch;put(copy);const data=measure();shapes.add(JSON.stringify(data.meshes[2].pos));
}
assert.equal(shapes.size,38);report.sweep.distinct=shapes.size;
for(const text of ['WWWWWWWWWWWWWWWWWW','888888888888888888','abcdefghijklmnopqrstuvwxyz','港','Åse','___','']){
 cap.name=text;put(copy);const {meshes,triangles,bytes}=measure();report.sweep[text]={triangles,bytes};
 if(native)compare(meshes,native['case:'+text]);
}
cap.name='Rook';put(copy);const old=measure();cap.rank=0;alt.rank=2;put(copy);assert.notDeepEqual(measure().meshes[2],old.meshes[2]);
alt.rank=0;put(copy);if(native)compare(measure().meshes,native.vacant);
for(const info of ['24-deck','24-helm','24-gun']){put(tape[info]);assert.ok(!sign.root.visible);}
put(crowd['24-below']);assert.equal(sign.name,'Cinder');assert.equal(sign.design,24);assert.equal(sign.id,1);
const bad=structuredClone(crowd['24-below']);bad.world.ships[0].mode=3;put(bad);assert.ok(!sign.root.visible);
const labels=load(join(root,'Art/Locked/approved.json'));for(const key of Object.keys(labels))assert.equal(tape[key+'-hatch'].world.ships[0].name,labels[key].name);
report.native=!!native;writeFileSync(join(ev,'fit.json'),JSON.stringify(report,null,2));console.log('PASS',report.visits,report.bounds,report.sweep.distinct,'glyphs, oriented fittings:',layout.length,'; managed parity:',!!native);
