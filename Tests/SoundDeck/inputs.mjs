// Read-only .NET recordings. Only the explicitly labelled counterfactuals edit a copy.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {gunzipSync} from 'node:zlib';
import {join} from 'node:path';

export const root=fileURLToPath(new URL('../../',import.meta.url));
export const hashes={};
export function input(file){
  const data=readFileSync(join(root,file));
  hashes[file]=createHash('sha256').update(data).digest('hex');
  return data;
}
const lines=file=>input(file).toString().trimEnd().split('\n').map(line=>JSON.parse(line));
const group=Object.create(null);
for(const row of gunzipSync(input('Evidence/FleetPerf/reference/replay.tsv.gz')).toString().trimEnd().split('\n')){
  const [name,text]=row.split('\t');
  (group[name]??=[]).push(text);
}
const packed=group.packed.map(v=>JSON.parse(v));
const first=packed[0];
assert.equal(first.world.ships.length,12);
assert(packed.every(({world:w},i)=>w.frame===i+1&&w.ships.every(s=>s.combat>0&&!s.docked&&s.mode===0)));
assert.equal(packed.length,80);
const events=new Map(packed.flatMap(x=>x.world.events.map(e=>[e.id,e.kind])));
const counts={};for(const kind of events.values())counts[kind]=(counts[kind]||0)+1;
assert(counts.impact&&counts.breach&&counts.cannon&&counts.missile&&counts.bullet&&counts.laser);

// BreachFX records World directly, without a host envelope. Only room, leaks and
// speed are consumed by the mixer; unused HUD fields come from the Flight packet.
function wrap({w,h}){
  const s=w.ships.find(s=>s.id===h.ship);
  const ui={...first.ui,room:h.room,roomName:['Cabin','Helm','Deck','Gun'][h.room],
    speed:Math.hypot(s.v.x,s.v.y,s.v.z),leaks:w.holes.filter(b=>b.ship===s.id&&b.open).length};
  return JSON.stringify({...first,ui,id:h.id,world:w});
}
const states=Object.fromEntries(lines('Tests/BreachFX/obj/study/states.jsonl').map(r=>[r.name,r]));
const repair=lines('Tests/BreachFX/obj/study/motion.jsonl').filter(x=>['weave','latch'].includes(x.name));
const low=states['low-pressure'],cabin=states.intake;
assert(low.w.frame===cabin.w.frame&&low.h.room===1&&cabin.h.room===0);
assert.deepEqual(low.w.ships,cabin.w.ships);
const shipOf=r=>r.w.ships.find(s=>s.id===r.h.ship);
const f=Math.fround,dt=f(1/30);
// Damage.cs LifeSupport, one open hole and no others. Check exact float32
// agreement over the real deployment AND recovery before modelling a late seal.
function step({air,pressure},open){
  air=Math.max(0,f(f(air)-(open?f(dt*f(.83)):0)));
  pressure=Math.max(0,Math.min(100,f(air*5),f(f(pressure)+f(dt*f(open?-1.55:5.6)))));
  return {air,pressure};
}
for(let i=1;i<repair.length;i++){
  const prev=repair[i-1],curr=repair[i],s=shipOf(curr);
  assert.equal(curr.w.frame,prev.w.frame+1);
  assert.equal(prev.w.holes.length,1);
  assert.deepEqual(step(shipOf(prev),prev.w.holes[0].open),{air:f(s.air),pressure:f(s.pressure)});
}
const latch=repair.find(r=>!r.w.holes[0].open);
assert(latch&&shipOf(latch).pressure<15&&latch.w.events.at(-1).kind==='seal');
let vacuum=shipOf(latch),ticks=0;
while(vacuum.pressure>3&&ticks<400){vacuum=step(vacuum,true);ticks++;}
assert(vacuum.pressure>2.9&&vacuum.pressure<=3&&vacuum.air>0);
// Compare same two recorded new events (tear + impact), from two real occupied
// stations. In vacuum only pressure/air change; coordinates and IDs never do.
function perspective(packet,id,air){
  const x=structuredClone(packet),p=x.world.people.find(p=>p.id===id);
  assert(p.ship===x.ui.ship&&[0,3].includes(p.room));
  x.id=p.id;x.ui.room=p.room;x.ui.roomName=p.room===0?'Cabin':'Gun';
  if(air)Object.assign(x.world.ships.find(s=>s.id===p.ship),air);
  return JSON.stringify(x);
}
const pair=packed.slice(62,64);
assert.deepEqual(pair[1].world.events.filter(e=>e.frame===64).map(e=>e.kind),['tear','impact']);
const critical=packed.map(x=>perspective(x,-7,vacuum));
// At the same occupied seat, danger() suppresses its periodic alarm for a
// fallen hand. Keep every event, position, level and room otherwise identical.
const noBell=critical.map(raw=>{
  const x=JSON.parse(raw);x.world.people.find(p=>p.id===x.id).hp=0;return JSON.stringify(x);
});
const loss=lines('Evidence/Wreckage/trace.jsonl');
const lossPacket=i=>{const {h,ships,frame,events,shots,holes,nodes}=loss[i];return wrap({h,w:{frame,ships,events,shots,holes,nodes,people:[h]}});};
assert(loss[159].ships[0].pressure===0&&loss[159].ships[0].mode===4);
// Incoming packets after Space are the recorded gunner's original swept shot.
// The priming view alone omits the shot event so it isn't arrival history.
const gunTrack=lines('Tests/Salvos/obj/moving.jsonl').find(x=>x.kind===0).snapshots;
const gunner=gunTrack[0].events.at(-1).who;
assert.equal(gunTrack[0].events.at(-1).kind,'cannon');
assert.equal(gunTrack.at(-1).events.at(-1).kind,'impact');
const gunShot=gunTrack.map(w=>{
  const h=w.people.find(h=>h.id===gunner);assert.equal(h.room,3);
  const p=JSON.parse(wrap({w,h}));p.ui.primary='Cannon';return JSON.stringify(p);
});
const priming=JSON.parse(gunShot[0]);priming.world.events.pop();gunShot.unshift(JSON.stringify(priming));
export const tapes={gunShot,noBell,packed:group.packed,range:group.range,rooms:[wrap(low),wrap(cabin)],repair:repair.map(wrap),
  cabin:pair.map(x=>perspective(x,-7)),gun:pair.map(x=>perspective(x,-3)),vacuum:critical.slice(62,64),critical,
  loss:[lossPacket(0),lossPacket(159)],rescue:group.cycle0};
export const provenance={ships:first.world.ships.length,crew:first.world.people.length,frames:packed.length,
  packedUniqueEvents:events.size,packedKinds:counts,openingHistory:first.world.events.length,
  roomChangeFrame:low.w.frame,roomChangeKPa:shipOf(low).pressure,recordedSealKPa:shipOf(latch).pressure,
  matchedLifeSupportSteps:repair.length-1,extraUnsealedTicks:ticks,controlledPressureKPa:vacuum.pressure,
  controlledReserve:vacuum.air,lossKPa:loss[159].ships[0].pressure};
