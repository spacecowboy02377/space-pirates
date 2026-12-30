import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import {Scene,Vector3} from 'three';
import {BreachFX as Stock} from './.work/stock/Playtest/src/breach-fx.js';
import {BreachFX as Trial} from './.work/trial/Playtest/src/breach-fx.js';
const tape=fs.readFileSync('.work/stock/tape.jsonl','utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
for(const {name,packet:{world:w,id}} of tape.filter(r=>r.active)){
 const h=w.people.find(p=>p.id===id),s=w.ships.find(v=>v.id===h.ship);
 const baseline=new Stock(new Scene()),trial=new Trial(new Scene());
 baseline.draw(w,s,h,1/60);trial.draw(w,s,h,1/60);
 assert.equal(baseline.count,0,'stock remote threshold');
 assert.ok(trial.count>=12&&trial.count<=64,`${name}: expected a compact pressure vent; got ${trial.count} vertices`);
}
// Repeated damage near the old cliff: do not drop a second, still full-sized jet.
const w=structuredClone(tape[0].packet.world),[s,target]=w.ships,h=w.people[0],b=w.holes[0];
const meter=x=>{target.p={...s.p,x:s.p.x+x};target.f={...s.f};};
const v=new Trial(new Scene());
const sample=()=>{v.draw(w,s,h,0);return v.count;};
meter(219.9);const one=sample();w.holes.push({...b,id:b.id+100});const two=sample();
const p=v.pos.array;
const extent=(a,z)=>{let total=0;for(let i=a;i<z;i+=4){
 const vert=n=>new Vector3().fromArray(p,3*(i+n)),u=vert(0),d=vert(2).sub(u);
 total+=.5*(vert(1).sub(u).cross(d).length()+vert(3).sub(u).cross(d).length());
}return total;};
assert.ok(extent(one,two)<.01*extent(0,one),'secondary leak must taper before 220m');
const results={secondaryAreaRatio:extent(one,two)/extent(0,one),nearComparisons:0,guardCases:0,poses:0,streamVertices:0,xyzError:0,uvError:0};
const candidate=fs.readFileSync('.work/trial/tape.jsonl','utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
assert.equal(candidate.length,tape.length);
const stream=new Trial(new Scene());
for(const [i,{name,packet:{world:w,id},vertices,active}] of candidate.entries()){
 assert.deepEqual(candidate[i].packet,tape[i].packet,'world, camera and hand diverged');
 const h=w.people.find(p=>p.id===id),s=w.ships.find(t=>t.id===h.ship);
 stream.time=.37;stream.draw(w,s,h,0);
 const bytes=Buffer.from(vertices,'base64');assert.equal(bytes.length,stream.count*20,name);
 assert.equal(stream.count,active?48:0,name);
 for(let i=0;i<stream.count;i++){
  for(let j=0;j<3;j++)results.xyzError=Math.max(results.xyzError,Math.abs((j===0?-1:1)*bytes.readFloatLE(i*20+j*4)-stream.pos.getComponent(i,j)));
  for(let j=0;j<2;j++)results.uvError=Math.max(results.uvError,Math.abs(bytes.readFloatLE(i*20+12+j*4)-stream.uv.getComponent(i,j)));
  results.streamVertices++;
 }
 results.poses++;
}
assert.ok(results.xyzError<.001&&results.uvError<.000001,JSON.stringify(results));
const same=(a,z)=>{assert.equal(a.count,z.count);if(a.count){
 for(const t of ['pos','uv'])assert.deepEqual(a[t].array.subarray(0,a[t].itemSize*a.count),z[t].array.subarray(0,z[t].itemSize*z.count));
}};
const baseline=new Stock(new Scene());
w.holes=[b];
for(const range of [42,160])for(const room of [0,1,2,3,4,5,6,7])for(const pressure of [0,12,100])for(const own of [false,true]){
 h.room=room;b.ship=own?s.id:target.id;meter(range);s.pressure=target.pressure=pressure;
 for(const state of [{open:true,skin:true,worker:0,done:0},{open:true,skin:true,worker:2,done:0},{open:true,skin:true,worker:0,done:w.frame+2},{open:false,skin:true,worker:0,done:0,inside:true},{open:false,skin:false,worker:0,done:w.frame+25}]){
   Object.assign(b,state);baseline.draw(w,s,h,.016);v.draw(w,s,h,.016);same(baseline,v);results.nearComparisons++;
 }
}
meter(335);h.room=1;b.ship=target.id;Object.assign(b,{inside:false,worker:0,done:0,open:true,skin:true});
for(const [obj,k,val] of [[b,'skin',false],[b,'open',false],[b,'zone',-1],[b,'zone',4],[b,'zone',5],[b,'zone',6],[s,'mode',3],[s,'mode',4],[target,'mode',3],[target,'mode',4],[target,'docked',true],[s,'docked',true],[target,'pressure',0],[target,'pressure',-5],[h,'room',0],[h,'room',5]]){
 const save=obj[k];obj[k]=val;assert.equal(sample(),0,`${k}=${val}`);obj[k]=save;assert.equal(sample(),48);results.guardCases++;
}
for(const state of [0,1,2,5]){target.mode=state;assert.equal(sample(),48);results.guardCases++;}
target.mode=0;
// The first valid contact owns this vessel's slot, including after a seal.
const replacement={...b,id:995,zone:3,at:{x:1,y:-3,z:8}};
const poseAt=()=>{assert.equal(sample(),48);return p.slice(0,48*3);};
const originalPose=poseAt();w.holes=[replacement];const nextPose=poseAt();assert.notDeepEqual(nextPose,originalPose);
w.holes=[b,replacement];assert.deepEqual(poseAt(),originalPose);b.open=false;
assert.deepEqual(poseAt(),nextPose);b.open=true;meter(220);assert.equal(sample(),48,'zero-size duplicate at handoff');
w.holes=[b];results.transferred=true;
const record=(pressure,metres)=>{target.pressure=pressure;meter(metres);const count=sample();return {pressure,metres,count,area:extent(0,count)};};
results.range=[220,220.001,275,320,370,385,405,420,430,438,439.99,440,441,900].map(m=>record(100,m));
results.pressure=[110,100,72,44,25,15,5,1,.01,.00001,0].map(k=>record(k,350));
for(const series of [results.range,results.pressure]){
 for(let i=1;i<series.length;i++)assert.ok(series[i].area<=series[i-1].area+.01,'vent grew while fading');
 assert.equal(series.at(-1).count,0);
}
meter(185);target.pressure=12;
const many=Array.from({length:12},(_,i)=>({...b,id:2100+i,done:w.frame+1,install:w.frame-449}));
w.holes=many;
const near=sample(),geom=v.mesh.geometry,uv=v.uv.array;
const before=v.pos.array.slice(0,near*3);
const distant={...target,id:911,p:{...s.p,x:s.p.x+355}};w.ships.push(distant);
w.holes.unshift({...b,id:519,ship:distant.id});assert.equal(sample(),near);assert.deepEqual(v.pos.array.slice(0,near*3),before,'far site displaced near tools');
assert.ok(near<=96*12*4);results.busyVertices=near;
w.holes=[b];target.pressure=100;meter(330);
const hold=sample(),pose=v.pos.array.slice(0,hold*3);
for(let i=0;i<1200;i++){v.draw(w,s,h,1/60);assert.equal(v.count,48);assert.equal(v.mesh.geometry,geom);assert.equal(v.uv.array,uv);assert.equal(v.pos.array,p);}
assert.notDeepEqual(v.pos.array.slice(0,hold*3),pose,'frozen gas');
const dt=()=>v.time=0;dt();for(let i=0;i<60;i++)v.draw(w,s,h,1/60);const smooth=p.slice(0,v.count*3);
dt();for(let i=0;i<10;i++)v.draw(w,s,h,.1);assert.deepEqual(p.slice(0,v.count*3),smooth,'phase depends on presentation rate at equal elapsed time');
results.heldFrames=1200;
const flags={geometry:0,material:0,atlas:0};
for(const [k,res] of Object.entries({geometry:geom,material:v.mesh.material,atlas:v.mesh.material.map}))res.addEventListener('dispose',()=>flags[k]++);
v.reset();v.reset();assert.deepEqual(flags,{geometry:1,material:1,atlas:1});assert.equal(v.scene.children.length,0);assert.equal(sample(),48);
assert.notEqual(v.mesh.geometry,geom);results.disposed=flags;
console.log('PASS',JSON.stringify(results));
fs.writeFileSync('.work/geometry.json',JSON.stringify(results,null,2));
