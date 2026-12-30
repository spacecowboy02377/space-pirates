// Reconcile independent browser, server and screenshot evidence offline. No game or saves required.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync,readdirSync} from 'node:fs';
import {dirname,isAbsolute,join} from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {blows,crew,story} from './story.mjs';

export {crew};
export const root=fileURLToPath(new URL('../../Evidence/Insurrection/',import.meta.url));
export function humanId(health,name) {
  const match=/^\d+\s*HP\s*P([1-9]\d*)\s+(\w+)$/i.exec(health);
  assert(match && match[2].toLowerCase()===name.toLowerCase(),`Expected ${name}'s own human placard, got ${health}`);
  return Number(match[1]);
}
export const duel=(id,name,health)=>new RegExp(`^P${id}\\s+${name}\\s*/\\s*${health} HP\\s*/\\s*\\d+(?:\\.\\d+)? m\\s*·\\s*Ready$`,'i');
export const hp=view=>Number(view.health?.match(/\b(\d+)\s*HP/i)?.[1]);
const speed=view=>Number(view.speeds.match(/([\d.]+) m\/s$/i)?.[1]);
const rankName=['Deckhand','Officer','Captain'], roomName={Cabin:'Lower deck',Helm:'Helm',Deck:'Top deck'};
const berth=(rank,room)=>`${rankName[rank]} / ${roomName[room]}`.toUpperCase();
const endpoint='127.0.0.1:39520';
const sha=/^[a-f0-9]{64}$/;

function checkSession(r,folder) {
  assert.equal(r.format,2,'Use verify-stage-j.mjs for archived Stage-J evidence');
  assert.deepEqual(r.errors,[]);
  assert.equal(r.origin,'http://127.0.0.1:39519');assert.equal(r.matchPort,39520);
  assert.equal(r.banner,`SOLAR CUTTHROATS   /   ${r.origin}`);
  assert.equal(r.initial.endpoint,endpoint);assert.equal(r.initial.connections,0);
  assert.equal(r.initial.guests.length,0);
  assert.equal(r.children.length,2);assert.equal(r.children[0].status,0);
  assert.equal(r.children[1].file,r.exe);
  assert(isAbsolute(r.exe) && isAbsolute(r.saves));
  assert.deepEqual(r.children[1].args,['--no-browser','--port','39519','--saves',r.saves]);
  for (const f of ['SolarCutthroats.exe','SolarCutthroats.dll','SolarCutthroats.runtimeconfig.json','SolarCutthroats.deps.json',
    'Flight/index.html','Flight/flight.js','Flight/style.css']) assert.match(r.build[f],sha);
  assert.equal(r.authorityHash,r.build['SolarCutthroats.dll']);
  assert.equal(r.contexts,crew.length);assert.match(r.browser,/^\d+\./);
  assert.deepEqual([...r.returnedToMenu].sort(),[...crew].sort());
  assert.equal(r.final.connections,0);assert.equal(r.final.drops,crew.length);
  assert.equal(r.closed,true);assert.equal(r.browserClosed,true);
  assert.deepEqual(r.released,[39519,39520]);assert.deepEqual(r.saveFiles,[]);
  assert.deepEqual(readdirSync(dirname(folder)),['proof']);
}
function checkSeats(r) {
  const ids=crew.map(who=>r.players[who].id);
  assert(Number.isInteger(r.ship) && r.ship>0);
  assert.equal(new Set(ids).size,crew.length,'Duplicate player IDs');
  const admissions=r.frames['01-crew'].server.admissions;
  assert.equal(admissions.length,crew.length);
  assert.equal(new Set(admissions.map(a=>a.peer)).size,crew.length,'Distinct authenticated connections required');
  const peerIds=new Map(admissions.map(({peer,hand})=>[peer,hand.id]));
  let tick=0;
  for (const order of r.orders) {
    assert.equal(peerIds.get(order.peer),order.id,'Order must come from the assigned TCP peer');
    assert(order.frame>=tick && order.frame<=r.final.frame,'Orders out of sequence');
    tick=order.frame;
  }
  for (const [i,name] of crew.entries()) {
    const p=r.players[name], {id,allocation:a}=p;
    assert(Number.isInteger(id) && id>0);
    assert.deepEqual(p.sockets,['ws://127.0.0.1:39519/flight']);
    assert.match(p.sound,/sound off/i);assert.match(p.quality,/graphics · lean/i);
    for (const f of ['Flight/index.html','Flight/flight.js','Flight/style.css']) assert.equal(p.served[f],r.build[f]);
    assert.deepEqual(p.start,{mode:'join',name,address:'127.0.0.1',port:39520,join:i===0?0:r.ship,
      design:2,crew:crew.length,raid:false,matchingCode:true});
    assert.deepEqual(p.admitted,{id,name,online:true,host:false,bot:false,relief:false,ship:r.ship,
      rank:[2,1,1,0][i],room:i===0?1:0,hp:story['01-crew'].health[i]});
    assert.equal(a.connections,i+1);assert.equal(a.drops,0);assert.equal(a.endpoint,endpoint);
    assert.deepEqual(a.admissions,admissions.slice(0,i+1));
    assert.equal(a.guests.length,crew.length);
    assert.deepEqual(a.guests.filter(h=>!h.bot && !h.relief).map(h=>h.id).sort(),ids.slice(0,i+1).sort());
    for (const {hand} of a.admissions) {
      assert.equal(hand.ship,r.ship);
      assert.deepEqual(hand,a.guests.find(h=>h.id===hand.id),'A previously assigned seat changed before play');
    }
    const admitted=a.admissions[i].hand;
    assert.equal(admitted.name,name);assert.equal(admitted.rank,p.admitted.rank);
    assert(p.idle && p.stop>=r.frames['11-watch'].ms,'Must leave after combat via the menu');
  }
}
function checkRows(r,stage,observer,v,spec) {
  const context=`${stage} / ${observer}`;
  const heading=v.rows.findIndex(row=>row.text==='YOUR CREW');
  const hostile=v.rows.findIndex(row=>row.text.startsWith('HOSTILES'));
  assert(heading>=0 && (spec.mutineers.length ? hostile>=0 && hostile<heading : hostile===-1),context);
  assert.equal(v.rows.filter(row=>row.key.startsWith('pick:')).length,crew.length,context);
  for (const who of crew) {
    const id=r.players[who].id;
    const idx=v.rows.findIndex(row=>row.key===`pick:${id}`);
    const row=v.rows[idx];
    assert(row,`${context} missing P${id} ${who}`);
    const fellow=r.frames[stage].hud[who];
    const enemy=spec.mutineers.includes(observer)!==spec.mutineers.includes(who);
    assert(enemy ? hostile<idx && idx<heading : idx>heading,`${context}: wrong team for ${who}`);
    assert.equal(row.text.split(' • ')[0],`P${id} ${who}`);
    assert.equal(row.text.includes(' • '),enemy,`${context}: unexpected bot/relief or missing range`);
    assert.equal(row.sub.toUpperCase().replace(/\s+/g,' '),`${fellow.berth.split(' / ')[0]} ${hp(fellow)}`,`${context}: ${who}`);
    if (spec.selections[observer]) {
      assert.equal(row.selected,spec.selections[observer]===who,`${context} pick ${who}`);
      if (row.selected) {
        const range=row.text.split(' • ')[1];
        assert(range && v.readiness.toUpperCase().includes(`/ ${range.toUpperCase()} ·`),`${context}: range disagrees with target strip`);
      }
    }
  }
}
function checkFrame(r,stage,spec) {
  const {server:s,hud}=r.frames[stage];
  const before=spec.rooms[0]==='Helm', ranks=before?[2,1,1,0]:[0,2,1,0];
  assert.equal(s.endpoint,endpoint);assert.equal(s.connections,crew.length);assert.equal(s.drops,0);
  assert.equal(s.vessels.length,1);assert.equal(s.vessels[0].id,r.ship);assert.equal(s.vessels[0].design,2);
  assert.equal(s.vessels[0].captain,r.players[before?'Gale':'Rook'].id,stage);
  assert.equal(s.guests.length,crew.length);assert.deepEqual(s.admissions,r.frames['01-crew'].server.admissions);
  for (const [i,who] of crew.entries()) {
    const v=hud[who],id=r.players[who].id,hand=s.guests.find(h=>h.id===id);
    const context=`${stage} / ${who}`;
    assert(hand && v,context);
    assert.equal(hand.name,who);assert.equal(hand.bot,false);assert.equal(hand.relief,false);
    assert.equal(hand.ship,r.ship);assert.equal(hand.aboard,0);
    assert.equal(hand.rebel,spec.mutineers.includes(who),context);
    assert.equal(hand.rank,ranks[i],context);assert.equal(hand.room,spec.rooms[i],context);
    assert.equal(v.ownCode,`HULL 02 / #${r.ship}`);assert.equal(v.ownName,'Keelwing');
    assert.equal(humanId(v.health,who),id,context);
    assert.equal(v.berth,berth(hand.rank,hand.room),context);
    assert.equal(hp(v),spec.health[i],context);assert.equal(Math.ceil(hand.hp),hp(v),context);
    assert.match(v.radio,/^V\s/i);assert.doesNotMatch(v.radio,/solo/i);
    assert.equal(hand.respawn>0,hp(v)===0,context);
    if (hp(v)===0) {
      assert.match(v.alarm,/medbay/i);assert.match(v.guide,/recovering.*automatic return/i);
      for (const k of ['primary','secondary','pilot','readiness','sheet','rows','choices']) assert(!(k in v),`${context}: ${k} during recovery`);
      continue;
    }
    assert.equal(/hostile aboard/i.test(v.alarm),!!spec.mutineers.length,context);
    assert.doesNotMatch(v.alarm,/medbay/i);
    if (spec.selections[who]) {
      const foe=spec.selections[who],tag=`P${r.players[foe].id} ${foe} / ${hp(hud[foe])} HP / `;
      assert(v.readiness.toUpperCase().startsWith(tag.toUpperCase()),`${context}: expected ${tag}, got ${v.readiness}`);
    }
    if (stage==='04-sight' && ['Gale','Rook'].includes(who)) assert(!v.sheet && !v.rows,context);
    else {assert.equal(v.sheet,'CREW',context);checkRows(r,stage,who,v,spec);}
  }
}
function checkPhotos(r,folder) {
  let count=0;
  for (const [stage,{photos}] of Object.entries(story)) {
    const recorded=r.frames[stage].photos;
    assert.deepEqual(Object.keys(recorded).sort(),[...photos].sort(),`Pictures at ${stage}`);
    for (const who of photos) {
      const png=readFileSync(join(folder,`${stage}-${who}.png`));
      assert.equal(png.toString('ascii',1,4),'PNG');assert.equal(png.subarray(-8,-4).toString('ascii'),'IEND');
      assert.equal(png.readUInt32BE(16),r.viewport.width);assert.equal(png.readUInt32BE(20),r.viewport.height);
      assert.equal(createHash('sha256').update(png).digest('hex'),recorded[who],`${stage} / ${who}`);
      count++;
    }
  }
  return count;
}
function checkInputs(r) {
  const id=who=>r.players[who].id, pick=who=>`pick:${id(who)}`;
  const presses={
    Gale:['tab:5',pick('Rook'),'sidearm','tab:5','tab:5','tab:5','helm','ore','course',pick('Vale'),'primary','primary'],
    Rook:['tab:5','helm','mutiny',pick('Gale'),'secondary','deck',pick('Gale'),'secondary','tab:5','tab:5',
      ...Array(7).fill('secondary'),'ore','course',pick('Vale')],
    Vale:['tab:5','mutiny',pick('Pip'),'ore','mutiny','deck',pick('Rook'),'secondary','cabin',pick('Gale'),'secondary','tab:5','helm'],
    Pip:['tab:5',pick('Vale'),'primary','ore',pick('Vale'),'primary']
  };
  for (const who of crew) assert.deepEqual(r.players[who].presses.map(e=>e.key),presses[who],`${who} UI commands`);
  const between=(from,to,who,action,count=1)=>{
    const a=r.frames[from]?.ms??0,b=r.frames[to]?.ms??Infinity;
    assert.equal(r.inputs.filter(e=>e.ms>=a && e.ms<=b && e.who===who && e.input===action).length,count,`${from} → ${to}: ${who} ${action}`);
  };
  for (const who of crew) {
    between(null,'01-crew',who,who==='Gale'?'click Captain a rival ship':'click Join by ship number');
    between(null,'01-crew',who,'j');between('06-recovered','06-refused',who,'n');
    between('11-watch',null,who,'click leave voyage');
  }
  between(null,'01-crew','Rook','1');between('01-crew','02-declared','Pip','d');
  between('01-crew','02-declared','Rook','click mutiny');between('02-declared','02-hatch','Rook','f');
  between('02-hatch','03-duel','Vale','click mutiny');between('02-hatch','03-duel','Rook','3');
  between('05-takeover','05-medbay','Gale','j');between('05-takeover','05-medbay','Gale','Space');
  between('05-medbay','06-recovered','Gale','1');between('06-recovered','06-refused','Gale','Enter');
  between('06-refused','07-underway','Rook','Enter');between('07-underway','08-challenge','Vale','click mutiny');
  between('08-wounded','08-intercept','Gale','a');between('10-suppressed','11-watch','Vale','1');
  const orders=r.orders;
  assert.deepEqual(orders.filter(o=>o.op==='mutiny').map(o=>o.id),[id('Rook'),id('Vale'),id('Vale')]);
  assert.deepEqual(orders.filter(o=>o.op==='room').map(o=>[o.id,o.n]),[
    [id('Rook'),1],[id('Rook'),2],[id('Gale'),1],[id('Vale'),2],[id('Vale'),0],[id('Vale'),1]]);
  for (const [who,x] of [['Pip',1],['Gale',-1]]) assert(orders.some(o=>o.id===id(who) && o.op==='move' && o.room==='Cabin' && o.x===x));
  assert(orders.every(o=>['mutiny','room','move','strike','course'].includes(o.op)));
  assert.equal(r.frames['02-hatch'].server.orderCount,r.frames['02-declared'].server.orderCount,'Wrong-deck strike escaped');
  assert.equal(r.frames['05-takeover'].server.orderCount,r.frames['05-medbay'].server.orderCount,'Dead player sent orders');
  assert(!r.players.Gale.presses.some(p=>p.ms>r.frames['05-takeover'].ms && p.ms<r.frames['05-medbay'].ms));
}
// Bind each packet to the checkpoint at which the result first became observable.
// Browser time and match ticks have independent origins; only compare within one clock.
function checkTimeline(r) {
  const counts={'04-return-fire':3,'05-takeover':7,'08-wounded':1,'09-defence':2,'10-suppressed':2};
  const picks=new Set(['02-declared','03-duel','08-challenge','08-intercept']);
  let cut=0,ms=-1,tick=0;
  for (const [stage,{server:s,ms:end}] of Object.entries(r.frames)) {
    assert(Number.isInteger(s.orderCount) && s.orderCount>=cut && s.orderCount<=r.orders.length,stage);
    const orders=r.orders.slice(cut,s.orderCount);
    assert(orders.every(o=>o.frame>=tick && o.frame<=s.frame),`${stage}: order outside its checkpoint`);
    const during=e=>e.ms>ms && e.ms<=end;
    assert.equal(orders.filter(o=>o.op==='strike').length,counts[stage]||0,`${stage}: wire hits`);
    assert.equal(r.hits.filter(during).length,counts[stage]||0,`${stage}: HUD hits`);
    const clicks=r.inputs.filter(e=>during(e) && e.input.startsWith('click pick ')).map(e=>e.who+':'+e.input.slice(11));
    const expected=picks.has(stage)?Object.entries(story[stage].selections).map(pair=>pair.join(':')):[];
    assert.deepEqual(clicks.sort(),expected.sort(),`${stage}: explicit target clicks`);
    cut=s.orderCount;tick=s.frame;ms=end;
  }
  assert.equal(cut,r.orders.length,'Gameplay after the final watch');
}
function checkHits(r) {
  const strikes=r.orders.filter(o=>o.op==='strike');
  assert.equal(r.hits.length,blows.length);assert.equal(strikes.length,blows.length);
  const controls=r.inputs.filter(e=>e.ms>r.frames['03-duel'].ms && ['f','Space','click sidearm'].includes(e.input)
    && !(e.ms>r.frames['05-takeover'].ms && e.ms<=r.frames['05-medbay'].ms));
  assert.equal(controls.length,blows.length);
  for (const [i,[who,target,action,before,after,room]] of blows.entries()) {
    const h=r.hits[i],o=strikes[i],id=r.players[target].id;
    assert.deepEqual([h.who,h.target,h.action,h.before,h.after],[who,target,action,before,after]);
    assert.equal(controls[i].who,who);assert.equal(controls[i].input,action==='sidearm'?'click sidearm':action);
    assert(controls[i].ms<=h.ms && (i===0 || controls[i].ms>=r.hits[i-1].ms));
    assert.equal(h.selected,`pick:${id}`);assert.match(h.ready,duel(id,target,before));
    assert.equal(humanId(h.victim,target),id);assert.equal(hp({health:h.victim}),after);
    assert.equal(o.id,r.players[who].id);assert.equal(o.n,id);assert.equal(o.opposed,true);
    assert.equal(o.k,action==='Space'?0:1);assert.equal(o.room,room);
    assert.equal(h.berth,berth(o.rank,o.room));
    assert.equal(Math.ceil(o.before),before);assert.equal(Math.ceil(o.after),after);
    assert(Number(h.ready.match(/\/ ([\d.]+) M/i)?.[1])<=(o.k?35:4.8),'Out-of-range attack');
  }
  const hand=who=>r.frames['08-intercept'].server.guests.find(h=>h.id===r.players[who].id);
  const pip=hand('Pip'),gale=hand('Gale'),vale=hand('Vale');
  const distance=h=>Math.hypot(h.x-vale.x,h.z-vale.z);
  assert(pip.x>0 && gale.x<0 && distance(gale)>distance(pip),'The two defenders must move apart, then target the farther one');
  assert(Math.abs(distance(gale)-Number(r.hits[11].ready.match(/\/ ([\d.]+) M/i)?.[1]))<.06);
  const kills=stage=>r.frames[stage].server.guests.filter(h=>h.kills).map(h=>[h.name,h.kills]).sort();
  assert.deepEqual(kills('05-takeover'),[['Rook',1]]);assert.deepEqual(kills('11-watch'),[['Gale',1],['Rook',1]]);
}
function checkCourse(r) {
  const before=r.frames['06-refused'],underway=r.frames['07-underway'],arrived=r.frames['08-challenge'];
  const ore=before.hud.Gale.target;
  assert.match(ore,/^(Iron|Gold) · \d+$/i);
  const deposit=Number(ore.split(' · ')[1]);
  assert.deepEqual(r.orders.filter(o=>o.op==='course').map(o=>[o.id,o.rank,o.room,o.n,o.navBefore,o.navAfter]),[
    [r.players.Gale.id,0,'Cabin',deposit,0,0],[r.players.Rook.id,2,'Helm',deposit,0,deposit]]);
  for (const who of crew) {
    const b=before.hud[who],u=underway.hud[who],a=arrived.hud[who];
    for (const v of [b,u,a]) {assert.equal(v.target,ore);assert.equal(v.pilotEnabled,who==='Rook');}
    assert.match(b.pilot,who==='Rook'?/set course/i:/helm only/i);
    assert.match(u.pilot,who==='Rook'?/cancel/i:/helm only/i);
    assert.equal(speed(b),0);assert.doesNotMatch(b.radarcap,/pilot engaged/i);
    assert.match(u.radarcap,/pilot engaged/i);assert(speed(u)>0 && parseFloat(b.dist)-parseFloat(u.dist)>=25);
    assert.equal(speed(a),0);assert(parseFloat(a.dist)<=54);assert.doesNotMatch(a.radarcap,/pilot engaged/i);
  }
  const idle=before.server.vessels[0],moving=underway.server.vessels[0],stopped=arrived.server.vessels[0];
  assert(idle.nav===0 && idle.throttle===0 && idle.speed===0);
  assert(moving.nav===deposit && moving.speed>0);assert(stopped.nav===0 && stopped.throttle===0 && stopped.speed<.05);
  return {ore,metres:[before,underway,arrived].map(f=>parseFloat(f.hud.Rook.dist))};
}
export function verify(r,folder) {
  checkSession(r,folder);checkSeats(r);
  assert.deepEqual(Object.keys(r.frames),Object.keys(story));
  let previous=-1, tick=-1;
  for (const [stage,spec] of Object.entries(story)) {
    const f=r.frames[stage];assert(f.ms>previous && f.server.frame>=tick,stage);
    previous=f.ms;tick=f.server.frame;checkFrame(r,stage,spec);
  }
  const at=(stage,who)=>r.frames[stage].hud[who];
  assert.match(at('01-crew','Rook').toast,/only the captain steers/i);
  assert.match(at('01-crew','Rook').choices,/raise mutiny/i);assert.doesNotMatch(at('01-crew','Gale').choices,/raise mutiny/i);
  assert.match(at('02-hatch','Rook').toast,/target on another deck/i);assert.match(at('02-hatch','Rook').readiness,/Helm.*Ready/i);
  assert.match(at('03-duel','Rook').secondary,/sidearm/i);assert.match(at('03-duel','Pip').primary,/cutlass/i);
  assert.match(at('06-recovered','Gale').toast,/only the captain steers/i);
  assert.match(at('06-refused','Gale').toast,/only the captain can set a course or brake/i);
  assert.doesNotMatch(at('09-defence','Gale').choices,/sidearm/i);assert.match(at('09-defence','Gale').primary,/cutlass/i);
  assert.match(at('11-watch','Vale').toast,/only the captain steers/i);
  for (const who of crew) {
    assert.match(at('02-declared',who).log,/Rook has raised the red flag.*mutiny/i);
    assert.match(at('03-duel',who).log,/Vale has raised the red flag.*mutiny/i);
    assert.match(at('04-return-fire',who).log,/Rook hit Gale.*Gale hit Rook.*Pip hit Vale/i);
    assert.match(at('05-takeover',who).log,/Gale down.*Rook seized the helm/i);
    assert.match(at('08-challenge',who).log,/Vale.*mutiny/i);
    assert.match(at('08-wounded',who).log,/Vale hit Rook/i);
    assert.match(at('10-suppressed',who).log,/Vale down.*Gale hit Vale.*Pip hit Vale/i);
  }
  checkInputs(r);checkTimeline(r);checkHits(r);
  return {ship:at('11-watch','Rook').ownCode,players:r.contexts,captain:'Rook',former:'Gale',suppressed:'Vale',
    hits:r.hits.length,...checkCourse(r),screenshots:checkPhotos(r,folder),
    staleDeckWarning:/another deck/i.test(at('04-return-fire','Rook').toast)};
}

if (process.argv[1] && pathToFileURL(process.argv[1]).href===import.meta.url) {
  const id=process.argv[2]||readdirSync(root).filter(n=>n.startsWith('run-')).sort().at(-1);
  assert.match(id,/^run-[\w-]+$/,'Provide an Insurrection run ID');
  const {archives,archived}=await import('./verify-stage-j.mjs');
  if (process.argv[2] && archives.includes(id)) archived(id);
  else {
    const folder=join(root,id,'proof'), r=JSON.parse(readFileSync(join(folder,'match.json'),'utf8'));
    assert.equal(r.result,'PASS',r.failure);assert(!r.failure);
    const receipt=verify(r,folder);assert.deepEqual(receipt,r.receipt);
    console.log('PASS',id,receipt);
  }
}
