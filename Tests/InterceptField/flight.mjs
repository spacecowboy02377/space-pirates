import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url));
const bundle=await build({absWorkingDir:root,write:false,bundle:true,format:'cjs',platform:'node',
  stdin:{contents:`export { Scene,Group } from 'three';export { InterceptField } from './src/intercept-field.js';`,resolveDir:root+'Playtest'}});
const mod={exports:{}};
new Function('module',bundle.outputFiles[0].text)(mod);
const {Scene,InterceptField}=mod.exports;
const s={id:1,p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1},mode:0,docked:false,shield:0,protection:0};
const h={room:1},w={ships:[s],frame:0,events:[]},scene=new Scene(),fx=new InterceptField(scene);
function draw(dt=0){
  fx.draw(w,s,h,dt);
  assert.ok(scene.children.length<=1,'one batch for all hulls');
  const mesh=scene.children[0];return mesh?.visible?mesh.geometry.drawRange.count:0;
}
assert.equal(draw(),0);
s.protection=6;const grace=draw();assert.ok(grace>0);s.protection=0;
w.events.push({id:2,frame:0,ship:1,kind:'flare',text:'Interception field • 3.6 s',at:s.p});
assert.equal(draw(),0,'stale deployment signal cannot activate an unshielded ship');
s.shield=3.6;const wave=draw();s.shield=2.6;w.frame=30;const armed=draw();
assert.ok(wave>armed&&armed>grace,'distinguish opening, armed and launch protection');
s.shield=0;s.rearm=2;assert.equal(draw(),0);
console.log(`Three.js indices: spawn ${grace}, opening ${wave}, armed ${armed}, cooldown 0`);
const mesh=scene.children[0],geometry=mesh.geometry,pos=geometry.attributes.position;
const event={id:3,frame:w.frame,ship:8,kind:'flare',text:'Shot deflected',at:{x:-28,y:1250,z:2}};
w.events.push(event);
const burst=draw();assert.ok(burst>0,'deflection survives shield expiry in transit');
assert.equal(draw(),burst,'once per unique signal');
const otherScene=new Scene(),other=new InterceptField(otherScene);other.draw(w,s,h,0);
assert.equal(otherScene.children[0].geometry.drawRange.count,burst,'one burst for each renderer');
for(let i=0;i<burst*2/3;i++)assert.ok(Math.hypot(pos.getX(i)-28,pos.getY(i)-1250,pos.getZ(i)-2)<12,'mirror true hit, not shooter');
assert.equal(draw(.6),0);assert.equal(draw(),0,'retained signal does not replay');
for(const room of [0,5]){
  h.room=room;w.events.push({...event,id:w.events.at(-1).id+1});assert.equal(draw(),0);
  h.room=1;assert.equal(draw(),0,'hidden event consumed');
}
w.events.push({...event,id:6,frame:1},{...event,id:7,kind:'impact'},{...event,id:8,at:{x:1000,y:1250,z:0}});
assert.equal(draw(),0,'ignore stale, unrelated or distant events');
w.events.push({...event,id:9},{...event,id:10});assert.equal(draw(),burst*2,'distinct same-tick deflections');
w.events.length=0;assert.ok(draw(.05)>0,'flecks survive ring eviction');w.frame+=20;assert.equal(draw(),0,'simulation leap expires them');
assert.equal(geometry,mesh.geometry);assert.equal(pos,mesh.geometry.attributes.position);
let releases=0;for(const x of [geometry,mesh.material,mesh.material.map])x.addEventListener('dispose',()=>releases++);
fx.reset();fx.reset();assert.equal(scene.children.length,0);assert.equal(releases,3);
w.frame=0;w.events=[{...event,id:1,frame:0}];assert.equal(draw(),burst,'new voyage, identifiers start over');
console.log(`Three.js: ${burst} indices per contact; independent clients, replay, expiry, hidden views, disposal and reset OK`);
fx.reset();w.events=[];
const remote={...s,id:2,shield:3,p:{x:60,y:1250,z:0}};
w.ships.push(remote);const near=draw();remote.p.x=300;const far=draw();assert.ok(far>0&&far<near);
remote.p.x=530;assert.equal(draw(),0);remote.p.x=60;
remote.mode=3;assert.equal(draw(),0);remote.mode=4;assert.equal(draw(),0);remote.mode=0;
remote.docked=true;assert.equal(draw(),0);remote.docked=false;
const pose=new mod.exports.Group();pose.position.set(-75,1250,0);fx.fleet=new Map([[remote.id,{root:pose}]]);
pose.visible=false;assert.equal(draw(),0);pose.visible=true;assert.equal(draw(),near);
const points=scene.children[0].geometry.attributes.position;
assert.ok(points.getX(0)<-95,'follow rendered craft, not network position');fx.fleet=null;
remote.shield=0;s.shield=2;
for(const room of [3,4]){
  h.room=room;assert.equal(draw(),0,'first-person hull hidden, no local lattice');
  remote.shield=1;assert.equal(draw(),near,'remote defence remains readable');remote.shield=0;
}
h.room=1;while(w.ships.length<12)w.ships.push({...remote,id:w.ships.length+1});
for(const a of w.ships){a.shield=3.6;a.protection=6;}
for(let k=0;k<24;k++)w.events.push({...event,id:30+k,frame:0});
const wire=JSON.stringify(w),maxIndices=draw();assert.ok(maxIndices>30000&&maxIndices<=points.count*1.5);
for(let i=0;i<500;i++){
  assert.equal(draw(),maxIndices);assert.equal(scene.children[0].geometry.attributes.position,points);
}
assert.equal(JSON.stringify(w),wire);assert.ok(points.data.array.every(Number.isFinite));
console.log(`Three.js: 12 hulls + 24 deflections, ${maxIndices} indices, one unchanged buffer over 500 draws; LOD/pose/aim OK`);
if(process.argv[2]){
  const rows=readFileSync(process.argv[2]+'.jsonl','utf8').trim().split(/\r?\n/).map(JSON.parse);
  const data=readFileSync(process.argv[2]+'.bin'),scene=new Scene(),field=new InterceptField(scene);
  let offset=512,maxError=0,maxUV=0,compared=0;
  for(const {phase,w,count} of rows){
    field.draw(w,w.ships[0],w.people[0],1/30);
    const mesh=scene.children[0],actual=mesh?.visible?mesh.geometry.drawRange.count/6*4:0;
    assert.equal(actual,count,`vertex count at ${phase}`);
    if(!count)continue;
    if(!compared)assert.deepEqual(Buffer.from(mesh.material.map.image.data),data.subarray(0,offset),'identical palette');
    const a=mesh.geometry.attributes.position.data.array;
    for(let i=0;i<count*5;i++,offset+=4){
      const delta=Math.abs((i%5===0?-1:1)*a[i]-data.readFloatLE(offset));
      if(i%5<3)maxError=Math.max(maxError,delta);else maxUV=Math.max(maxUV,delta);
      if(delta>.002)throw Error(`component ${i} phase ${phase}: ${delta} mismatch`);
    }
    compared+=count;
  }
  assert.equal(offset,data.length);assert.ok(maxUV<.0001&&maxError<.002);
  console.log(`Parity: ${rows.length} snapshots, ${compared} reflected vertices, max ${maxError} m / ${maxUV} UV, palette bytes identical`);
  // A remote client gets 10 Hz snapshots but can render the same packet six times.
  const peer=new InterceptField(new Scene()),blank=new InterceptField(new Scene());
  let starts=0,alive=false,ticks=0;
  for(const {w,phase} of rows){
    if(phase<0||phase%3!==0)continue;
    const noEvents={...w,events:[]};
    for(let sub=0;sub<6;sub++){
      peer.draw(w,w.ships[0],w.people[0],1/60);blank.draw(noEvents,w.ships[0],w.people[0],1/60);
      const now=peer.count>blank.count;
      if(now&&!alive)starts++;
      if(now)ticks++;
      alive=now;
    }
  }
  assert.equal(starts,1);assert.ok(ticks>=24&&ticks<=28);assert.equal(peer.count,0);
  console.log(`10 Hz snapshots / 60 Hz draw: ${starts} deflection, ${ticks} rendered frames after network lag; nothing left at expiry`);
}
