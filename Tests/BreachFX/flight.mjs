// Exercise the generated vertices of the real Three.js module without a DOM or GPU.
import assert from 'node:assert/strict';
import {Scene,Group} from '../../Playtest/node_modules/three/build/three.module.js';
import {BreachFX} from '../../Playtest/src/breach-fx.js';

const scene=new Scene(),fx=new BreachFX(scene);
const s={id:1,design:2,mode:0,docked:false,p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1},air:99,pressure:100};
const h={id:7,ship:s.id,room:1,x:0,z:0};
const b={id:91,ship:s.id,zone:1,open:true,skin:true,loss:12,at:{x:5,y:0,z:1},outlet:{x:3,y:2.12,z:1},worker:0,done:0,install:0};
const w={ships:[s],holes:[b],events:[],frame:1};
function draw(dt=0){
  fx.draw(w,s,h,dt);
  const mesh=scene.children.find(o=>o.visible&&o.isMesh);
  if(!mesh)return {count:0};
  const geo=mesh.geometry, count=geo.drawRange.count*2/3;
  const pos=geo.attributes.position;
  const lo=[Infinity,Infinity,Infinity],hi=[-Infinity,-Infinity,-Infinity];
  for(let i=0;i<count;i++)for(let j=0;j<3;j++){
    const n=pos.getComponent(i,j);assert.ok(Number.isFinite(n));lo[j]=Math.min(n,lo[j]);hi[j]=Math.max(n,hi[j]);
  }
  return {mesh,count,lo,hi};
}
const full=draw();assert.ok(full.count>40,'open hull must vent');
assert.ok(full.lo[0]<-10 && full.hi[0]<=-5,'starboard normal and position must both be mirrored');
// The turbulent frost halo should include fine, face-on splinters as well as
// long lateral streaks, so a gunner looking down the jet can read the flow.
function facets(result){
  const p=result.mesh.geometry.attributes.position;
  let visible=0;
  for(let i=0;i<result.count;i+=4){
    const span=Math.max(...[0,1,2,3].map(j=>p.getX(i+j)))-Math.min(...[0,1,2,3].map(j=>p.getX(i+j)));
    if(span<.01&&p.getX(i)<-6)visible++;
  }
  return visible;
}
for(let i=0;i<12;i++)assert.ok(facets(draw(.05))>4,'head-on frost splinters while tumbling');
s.pressure=9;const weak=draw();assert.ok(weak.lo[0]>full.lo[0]+2,'less pressure, shorter plume');
s.pressure=0;const flat=draw();assert.ok(!flat.count||flat.lo[0]>-5.5,'no outflow at zero pressure');
console.log('PASS reflected pressure jet and vacuum');
s.pressure=100;b.worker=-4;b.install=w.frame+45;
const fitting=draw();assert.ok(fitting.count>full.count,'deploying bot adds guide traces');
b.worker=0;b.done=w.frame+430;
const first=draw();w.frame+=380;
const last=draw();assert.ok(last.count>first.count&&last.count>fitting.count,'lattice grows as robot works');
assert.ok(last.lo[0]<-9,'must still vent until the simulation closes the hole');
b.open=false;b.done=0;b.inside=true;h.room=0;s.pressure=55;
const membrane=draw();assert.ok(membrane.count>0&&membrane.hi[0]<-2.5,'sealed cabin membrane, not jet');
// Looking down from the walking camera, a flat wall plate is almost edge-on.
const panel=membrane.mesh.geometry.attributes.position;
assert.ok(panel.getX(0)-panel.getX(2)>.75,'pressure gauge must face the overhead camera');
const lowUv=membrane.mesh.geometry.attributes.uv.array.slice(0,membrane.count*2);
s.pressure=100;const recovered=draw();
assert.notDeepEqual(recovered.mesh.geometry.attributes.uv.array.slice(0,recovered.count*2),lowUv,'pressure ribs refill');
h.room=1;const scar=draw();assert.ok(scar.count>0&&scar.count!==membrane.count&&scar.lo[0]>-5.6,'exposed skin remains, not cabin film');
b.skin=false;b.zone=6;b.inside=false;assert.equal(draw().count,0,'no duplicate sail tear');
b.zone=4;assert.equal(draw().count,0,'no duplicate drive scorch');
b.done=w.frame+90;assert.ok(draw().count>0,'engine repair should trace');
h.room=0;assert.equal(draw().count,0,'no machinery on cabin cutaway');
h.room=2;b.zone=5;const sail=draw();assert.ok(sail.count>0&&sail.hi[1]<1254,'cloth repair on socket, no vapor');
w.holes=[];assert.equal(draw().count,0,'restoration removes the effect');
console.log('PASS deployment, progressive lattice, pressurisation, scar and restoration');
const rival={...s,id:51,p:{x:-42,y:1250,z:0}};
w.ships.push(rival);h.room=1;b.zone=1;b.done=0;b.skin=b.open=true;
const enemy={...b,ship:rival.id,id:231};w.holes=[enemy];
assert.ok(draw().hi[0]>35,'nearby rival hull visible');
rival.p.x=-450;assert.equal(draw().count,0,'range culled');rival.p.x=-42;
h.room=0;assert.equal(draw().count,0,'rivals hidden below');
w.holes=[b];h.room=7;assert.equal(draw().count,0,'keel cutaway cannot expose topside sockets');
b.zone=3;b.at={x:0,y:-4,z:0};const keel=draw();assert.ok(keel.lo[1]<1240&&keel.hi[1]<1246,'keel vents down');
h.room=0;assert.ok(draw().lo[1]>1250,'inside keel grille faces into room');
for(const room of [2,6]){h.room=room;b.zone=1;b.at={x:5,y:0,z:1};const socket=draw();assert.ok(socket.lo[1]>1252&&socket.hi[1]>1255,'outlet on deck');}
h.room=5;assert.equal(draw().count,0,'ashore');
for(const room of [3,4]){
  h.room=room;assert.equal(draw().count,0,'local craft hidden in sight view');
  w.holes=[b,enemy];assert.ok(draw().lo[0]>20,'remote leaks still visible in sight view');w.holes=[b];
}
h.room=1;
for(const mode of [3,4]){s.mode=mode;assert.equal(draw().count,0,'lost ships');}s.mode=0;
w.holes=Array.from({length:65},(_,i)=>({...enemy,id:520+i,done:400}));w.holes.push(b);
const storm=draw();assert.ok(storm.count<=12*96*4&&storm.lo[0]<-9,'budget prioritises local leaks');
const pool=storm.mesh.geometry.attributes.position.array;
for(let i=0;i<240;i++)fx.draw(w,s,h,1/60);
assert.equal(draw().mesh.geometry.attributes.position.array,pool,'stable pool');assert.equal(scene.children.length,1);
w.holes=[b];b.inside=true;b.done=w.frame+2;h.room=0;draw();
w.frame+=2;b.open=false;b.done=0;w.events=[{kind:'seal',id:999,frame:w.frame,ship:s.id}];
const locked=draw();w.frame+=32;assert.ok(locked.count>draw().count,'single local closure sweep');
const root=new Group(),mark=new Group(),cabin=new Group();root.add(mark);root.position.set(100,1200,7);root.rotation.y=Math.PI/2;
mark.position.set(-5,0,1);cabin.position.set(123,1200,0);const scars=new Map([[b.id,mark]]);
fx.bind(scars,cabin);assert.ok(draw().lo[0]>118,'closed membrane stays attached to rendered cabin');
h.room=1;b.open=true;const moving=draw();assert.ok(moving.lo[2]>11&&moving.hi[2]>17,'pose follows interpolated mark, not stale packet');
scars.clear();assert.equal(draw().count,0,'stage-culled marks');
fx.reset();fx.reset();assert.equal(scene.children.length,0,'unload');scars.set(b.id,mark);assert.ok(draw().count>0,'restart');fx.reset();
console.log('PASS deck/boarding, keel, cutaways, remote visibility, priority cap, reuse, seal sweep, interpolated pose, reset');
