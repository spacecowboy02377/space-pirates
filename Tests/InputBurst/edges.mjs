// Recharge and dispatch without any intervening view; actual flight.js key handlers and local Bridge.
import {webFlight} from '../KeyParity/web.mjs';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {createInterface} from 'node:readline';
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
const read=p=>readFileSync(p,'utf8');
const client=await webFlight(read,false);
const proc=spawn('dotnet',[process.argv[2]],{stdio:['pipe','pipe','inherit']});
const done=once(proc,'exit'),inbox=createInterface({input:proc.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
const down=(k,repeat=false)=>client.key('keydown',k,repeat),up=k=>client.key('keyup',k),tap=k=>{down(k);up(k);};
const start={op:'start',mode:'solo',name:'Burst',design:2,crew:4,raid:false};
const dispatch=async(label,packets,ticks)=>{
  proc.stdin.write(JSON.stringify({packets,ticks})+'\n');
  const line=await inbox.next();assert(!line.done,'Bridge exited during '+label);
  return JSON.parse(line.value);
};
const send=async(label,expected,packets=client.clear(),ticks=0)=>{
  const {axes,view}=await dispatch(label,packets,ticks);
  const hand=view.world?.people.find(p=>p.id===view.id),ship=view.world?.ships.find(s=>s.id===hand.ship);
  const actual={...axes,room:hand?.room,kind:view.ui?.kind,nav:ship?.nav,focus:ship?.focus,kit:hand?.kit,credits:hand?.credits,
    docked:ship?.docked,paused:view.paused,tab:view.ui?.tab,world:!!view.world};
  const values=Object.fromEntries(Object.keys(expected).map(k=>[k,actual[k]]));
  console.log(label,JSON.stringify(values));assert.deepEqual(values,expected,label);
  return view;
};
try{
  client.feed(await send('start',{room:1},[start]));client.clear();
  tap('Digit2');down('KeyE');down('KeyE',true);client.advance(1000);
  await send('2 + E uses once through OS repeat and 1s without views',{room:2,y:0});
  tap('Digit1');client.advance(160);
  await send('held use cannot become helm lift',{room:1,y:0});up('KeyE');
  tap('Digit2');client.feed(await send('establish foot view',{room:0}));
  tap('Digit1');down('KeyW');down('KeyE');client.advance(500);
  client.feed(await send('1 + W + E before helm view',{room:1,y:1,z:1}));
  down('KeyQ');await send('opposing keys cancel',{y:0,z:1});up('KeyQ');await send('Q release restores E',{y:1,z:1});
  tap('Digit4');tap('Digit1');client.advance(800);
  await send('helm round trip invalidates old E but not W',{room:1,y:0,z:1});
  up('KeyE');up('KeyW');down('KeyQ');client.advance(160);await send('fresh Q',{y:-1,z:0});
  tap('Digit2');down('KeyE');client.advance(160);await send('E through stale Q still uses grating',{room:2,y:0});
  tap('Digit1');up('KeyQ');client.advance(160);await send('lifting Q does not arm on-foot E',{room:1,y:0});up('KeyE');
  tap('Digit2');const late=await send('delay old foot view',{room:0});
  tap('Digit1');down('KeyE');client.feed(late);client.advance(160);
  await send('late foot view cannot release fresh helm lift',{room:1,y:1});up('KeyE');
  tap('Digit5');tap('KeyF');await send('free sail lookout opens chart',{room:4,tab:1,focus:0});
  tap('Digit2');tap('KeyF');await send('cabin refill instead of course',{room:0,nav:0});
  tap('Digit4');client.click('secondary');await send('strip click at new post',{room:3,kind:1,focus:0});
  down('KeyE');client.advance(320);await send('held E dismounts once',{room:0,y:0});up('KeyE');
  tap('KeyE');await send('second E remounts',{room:3,y:0});
  tap('Digit1');tap('KeyN');tap('KeyF');const course=await send('course on new lock',{room:1,focus:0});
  assert(course.ui.locked>0);assert.equal(course.world.ships[0].nav,course.ui.locked);
  tap('KeyF');await send('second F cancels course',{nav:0});
  down('KeyE');tap('Escape');client.advance(500);await send('Options neutral',{y:0,paused:true});
  down('KeyE',true);tap('KeyF');up('KeyE');assert.deepEqual(client.clear(),[]);
  tap('Escape');await send('no held lift on resume',{y:0,paused:false});
  tap('KeyO');tap('KeyG');down('KeyW');const market=await send('reach armourer',{room:5,docked:true,kit:0},client.clear(),12);
  up('KeyW');client.feed(market);tap('KeyE');client.advance(90);client.feed(await send('use vendor',{tab:6}));
  client.click('buy:4');const paid=await send('purchase at dock',{kit:1,docked:true});
  const credits=paid.world.people.find(h=>h.id===paid.id).credits;assert(credits<market.world.people.find(h=>h.id===market.id).credits);
  tap('KeyF');await send('F casts off',{docked:false,room:1});
  await send('end voyage',{world:false},[{op:'stop'}]);
  await send('same hull reopens lease and restores purchase',{credits,kit:1,room:1},[start]);
  tap('KeyO');tap('KeyF');await send('O + F docks and casts off',{room:1,docked:false,nav:0});
  tap('KeyO');tap('Digit4');tap('KeyF');const cast=await send('O + 4 + F: dock action takes priority over ammunition',{room:1,docked:false,kind:0});
  tap('KeyG');down('KeyE');await send('market refused at sea: E still lifts',{room:1,y:1,docked:false});
  up('KeyE');await send('lift release after refused station',{y:0});
  down('KeyE');client.advance(6000);const lifts=client.clear();
  assert.equal(lifts.length,76);assert.equal(lifts[0].n,1);
  assert(lifts.slice(1).every(p=>p.op==='lift'&&p.y===1&&p.n===0));
  // Apply the real 80 ms stream between 30 Hz ticks, with all views withheld from the browser.
  let elapsed=0;
  for(const [i,lift] of lifts.entries()){
    const target=Math.floor(Math.min((i+1)*80,6000)*30/1000);
    const {axes,remaining,view}=await dispatch('hold',[lift],target-elapsed);
    assert.equal(axes.y,1);assert(remaining>0);assert.equal(view.world.frame,cast.world.frame+target);
    elapsed=target;
  }
  const risen=await send('6s held E: lease active every tick without a draw',{y:1});
  assert.equal(elapsed,180);assert(risen.ui.altitude>cast.ui.altitude);
  console.log('ticks, packets, altitude gain',elapsed,lifts.length,risen.ui.altitude-cast.ui.altitude);
  up('KeyE');await send('instant release',{y:0});
  client.advance(500);assert.deepEqual(client.clear(),[]);
  down('ArrowRight');client.advance(98);up('ArrowRight');
  down('ArrowDown');client.advance(510);tap('Space');client.advance(490);up('ArrowDown');tap('Space');
  tap('Backspace');tap('Space');const shots=client.clear();
  assert.deepEqual(shots.map(p=>p.key),['primary','primary','primary']);
  assert(Math.abs(shots[0].x-.098)<1e-6&&Math.abs(shots[0].y+.510)<1e-6);
  assert(Math.abs(Math.hypot(shots[1].x,shots[1].y)-1)<1e-6&&Math.abs(shots[1].x/shots[1].y+.098)<1e-6);
  assert.equal(shots[2].x,0);assert.equal(shots[2].y,0);
  console.log('short hold, asymmetric radial limit and reset',JSON.stringify(shots));
} finally {
  proc.stdin.end();assert.equal((await done)[0],0);
}
