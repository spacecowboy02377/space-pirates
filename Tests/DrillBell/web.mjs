// Real flight.js and hud.js over in-process KeyParity events and a .NET stdin/stdout bridge.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import {once} from 'node:events';
import {webFlight} from './lab.mjs';
const read=p=>readFileSync(p,'utf8');
const flight=await webFlight(read,false,{mode:'drill',hull:24,fixture:'raid'});
const {launch}=flight;
assert.equal(launch.mode,'drill');assert.equal(launch.design,24);
assert(!('code' in launch||'address' in launch||'port' in launch),'network fields in local drill');
assert(!launch.raid && !launch.fresh && flight.menuState.noNetwork && flight.menuState.noWaters);
assert.match(flight.menuState.note,/no saves?/i);
const worker=spawn('dotnet',['Clients.dll','pipe'],{stdio:['pipe','pipe','inherit']});
const lines=createInterface({input:worker.stdout})[Symbol.asyncIterator]();
const done=once(worker,'exit');
const trace=[];
async function step(ticks=0,key=null){
  if(key){flight.key('keydown',key);flight.key('keyup',key);}
  const inputs=trace.length?flight.clear():[launch];
  worker.stdin.write(JSON.stringify({inputs,ticks})+'\n');
  const {value}=await lines.next();assert(value,'no C# frame');
  const p=JSON.parse(value);assert(p.world&&p.ui&&!p.online&&p.host&&p.channels===0);
  const h=p.world.people.find(x=>x.id===p.id),s=p.world.ships.find(x=>x.id===h.ship);
  flight.advance(125);flight.feed(p);
  const seen=flight.local();assert.equal(seen.advice,p.ui.advice,'wrong HUD advice');
  trace.push({inputs,ticks,key,frame:p.world.frame,advice:seen.advice,room:h.room,hp:h.hp,tank:h.tank,hull:s.hull,air:s.air,pressure:s.pressure,activity:p.ui.activity});
  return {p,h,s,b:p.world.holes[0],r:p.ui};
}
try{
  const start=await step();assert.equal(start.s.design,24);assert.equal(start.r.leaks,1);assert.equal(start.s.hold,true);
  assert.equal((await step(0,'Digit2')).h.room,0);
  assert.equal((await step(0,'KeyH')).r.tab,4);
  const row=(await step()).r.items.find(i=>i.key.startsWith('repair:'));assert.ok(row);
  flight.click(row.key);const approach=await step();assert.equal(approach.h.walk,start.b.id);
  const seal=await step(120,'KeyH');assert(seal.b.open&&seal.b.inside&&seal.b.done>0);
  const sealed=await step(seal.b.done-seal.p.world.frame,'Digit1');assert(!sealed.b.open&&sealed.b.skin&&sealed.s.hull===82);
  await step(0,'Digit3');const weld=await step(120,'KeyR');assert(!weld.b.inside&&weld.b.done>0&&weld.h.tank<30);
  const below=await step(30,'Digit2');assert(below.h.tank===30&&below.s.hull===82&&below.h.room===0);
  const final=await step(weld.b.done-below.p.world.frame,'Digit1');
  assert.equal(final.p.world.holes.length,0);assert.equal(final.s.hull,100);assert.equal(final.s.air,sealed.s.air);assert.match(final.r.advice,/Drill complete/);
  writeFileSync('web.json',JSON.stringify({menu:flight.menuState,steps:trace},null,2));
  console.log(`PASS Flight JS mode, 2 H row 1 3 R 2 1 through actual .NET Bridge and HUD: ${final.p.world.frame} ticks, ${trace.length} observed frames`);
}finally{
  worker.stdin.end();const [code]=await done;assert.equal(code,0);
}
