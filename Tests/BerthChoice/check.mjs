// Evidence replay: node Tests/BerthChoice/check.mjs run-XXXXXX [--expect-open]
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { hash, origin, pin } from './fixture.mjs';

export function evaluate(run,dir) {
  const {states,shots,players} = run;
  const {flagship,busy,dead,prize,captain,surrendered,ash} = states.ready;
  const {replacement}=states.rescue;
  const view=key=>shots[key].view;
  const hand=(key,id)=>states[key].hands.find(h=>h.id===id);
  const ship=(key,id)=>states[key].ships.find(s=>s.id===id);
  const attempts=players.flatMap(p=>p.attempts);
  const attempt=label=>attempts.find(a=>a.label===label);
  const open=[];
  const gate=(test,issue)=>{if (!test) open.push(issue);};
  assert(run.complete && run.browserClosed && run.frozenAfter && !run.failure);
  assert.deepEqual(run.hashes,pin); assert.equal(run.dll,pin['SolarCutthroats.dll']);
  assert.equal(run.origin,origin); assert.equal(run.banner,'SOLAR CUTTHROATS   /   '+origin);
  assert.deepEqual(run.closed,[39479,run.tcp]); assert.deepEqual(run.saveFiles,[]);
  assert.equal(run.children.length,2); assert.equal(run.children[0].exit,0);
  assert(run.children.every(c=>!c.errors));
  assert.deepEqual(run.blocked,[]);
  const expected = ["Join the host's crew",'Captain a rival ship','Join by ship number'];
  for (const p of players) {
    assert.deepEqual(p.navigations,[origin+'/']); assert.deepEqual(p.sockets,[origin.replace('http:','ws:')+'/flight']);
    assert.equal(p.bundle,pin['Flight/flight.js']); assert.deepEqual(p.exceptions,[]); assert.equal(p.binary,0);
    assert.deepEqual(p.initial.labels,expected); assert.equal(p.initial.selected,'-1');
    assert(!p.initial.numberShown && p.defaultNumber==='1');
    for (const a of p.attempts) {
      assert.equal(a.mode,'join'); assert.equal(a.port,run.tcp); assert.equal(a.address,'127.0.0.1');
      assert.equal(a.name,p.name); assert(a.matchingCode);
      assert.equal(!!a.admission,!a.refusal,'Each submit has exactly one outcome: '+a.label);
    }
  }
  for (const [label,shot] of Object.entries(shots)) {
    const bytes=readFileSync(join(dir,shot.file));
    assert.equal(hash(bytes),shot.sha256,label); assert.equal(bytes.readUInt16BE(0),0xffd8);
    assert.equal(shot.view.callsign,players[shot.player].name);
    assert.equal(shot.view.port,run.tcp); assert(shot.matchingCode);
    assert(!shot.view.loading && shot.view.pause===(label==='options') && shot.view.game!==shot.view.menu,label);
    assert.equal(shot.view.address,'127.0.0.1');
  }
  function denied(key,id) {
    const a=attempt(key), v=view(key), w=shots[key].wire;
    assert.equal(a.join,id); assert(a.refusal && !a.admission && a.idle,key);
    assert.equal(a.refusal.id,0); assert(!a.refusal.ui && !a.refusal.world);
    assert(!w.online && !w.world && !w.ui && !w.id && states[key].remote===0,key+' left a ghost guest');
    assert(v.menu && v.bad && v.note && v.launch && v.select && v.edit,key+' menu must remain usable');
    assert.equal(v.number,String(id)); assert.equal(v.berth,expected[2]);
    assert.equal(v.note,a.refusal.notice || a.refusal.status);
    const baseline={'wrong-number':'ready','full-rival':'captured','unassigned-prize':'captured',
      'held-berth':'held-before','retired-number':'rescue','overflow':'fraction'}[key];
    if (baseline) assert.deepEqual(states[key].hands,states[baseline].hands,key+' changed the roster');
    else assert(!states[key].hands.some(h=>h.name===a.name),key+' allocated a hand');
  }
  function aboard(key,target,rank) {
    const {wire:w,view:v}=shots[key], s=ship(key,target), h=hand(key,w.id);
    assert(w.online && !w.host && w.ui && w.world && states[key].remote===1,key);
    assert(s && h && !h.bot && !h.aboard && h.hp>0 && h.name===v.callsign,key);
    assert.equal(w.ship,target); assert.equal(w.hand.ship,target); assert.equal(h.ship,target);
    assert.equal(h.rank,rank); assert.equal(w.rank,rank); assert.equal(w.hand.id,h.id);
    assert.equal(w.hand.room,h.room); assert.equal(w.hand.slot,h.slot); assert.equal(w.hand.hp,h.hp);
    assert.equal(v.shipName,s.name); assert(v.game && !v.toast,key+' stale error in game');
    assert.equal(v.ownCode,`Hull ${String(s.design).padStart(2,'0')} / #${target}`);
    assert(v.rankRoom.startsWith(['Deckhand','Officer','Captain'][rank]+' / '));
    if (attempt(key)) {
      const a=attempt(key);
      assert.equal(a.admission.id,h.id); assert.equal(a.admission.ship,target);
      assert.equal(a.admission.hand.ship,target); assert.equal(a.admission.rank,h.rank);
      assert.equal(a.admission.hand.room,rank===2?1:0); assert(!a.admission.status && !a.admission.notice);
    }
    return h;
  }
  function requested(key,id,rank) {
    assert.equal(attempt(key).join,id); assert.equal(states[key].choices.at(-1).join,id);
    return aboard(key,id,rank);
  }
  // A contested non-host ship with a real vacancy before and after capture, not global saturation.
  assert(busy!==flagship && dead!==busy && prize!==busy && prize!==flagship);
  assert.equal(view('design-card').design,'24'); assert(!ship('wrong-number',24));
  assert.equal(ship('last-opening',busy).humans,11); assert.equal(view('last-opening').number,String(busy));
  assert.equal(ship('captured',busy).humans,12); assert.equal(ship('captured',busy).captain,captain);
  assert.equal(hand('captured',surrendered).ship,busy); assert.equal(ship('captured',prize).mode,'Prize');
  assert.equal(ship('full-rival',busy).humans,12); assert(ship('full-rival',flagship).humans<12);
  assert.equal(ship('unassigned-prize',prize).captain,null); assert.equal(ship('unassigned-prize',prize).mode,'Prize');
  assert.equal(ship('reopened',busy).humans,11); assert.equal(ship('reopened',prize).captain,surrendered);
  assert.equal(ship('reopened',prize).leader,busy);
  const failures=[['wrong-number',24],['full-rival',busy],['unassigned-prize',prize],['split-hull',dead],['retired-number',dead],['held-berth',busy]];
  for (const [label,id] of failures) {
    denied(label,id); assert.equal(states[label].choices.at(-1).join,id);
    assert.equal(states[label].choices.at(-1).name,view(label).callsign);
  }
  assert.equal(ship('last-seat',busy).humans,12);
  const arrival=requested('last-seat',busy,0);
  const colocated=states['last-seat'].hands.filter(h=>!h.bot && h.ship===busy && h.room===arrival.room &&
    h.aboard===arrival.aboard && h.x===arrival.x && h.z===arrival.z);
  const walked=aboard('step-clear',busy,0);
  assert.equal(arrival.id,walked.id); assert(walked.x>arrival.x+1);
  assert.equal(shots['step-clear'].wire.hand.x,walked.x);
  for (const h of colocated) if (h.id!==arrival.id) assert.deepEqual(hand('step-clear',h.id),h);
  gate(colocated.length===1,'overlapping-arrivals');
  assert.equal(ship('held-berth',busy).humans,11);
  assert.equal(states['held-berth'].hands.filter(h=>h.ship===busy && h.bot && h.relief).length,1);
  assert.equal(shots['held-berth'].player,shots['drop-in'].player);
  for (const [key,id] of [['last-seat',busy],['drop-in',prize]]) {
    assert(ship(key,id).speed>0 && shots[key].wire.speed>0 && Number(view(key).speed.match(/([\d.]+) m\/s$/)?.[1])>1,key+' must be under way');
  }
  assert.equal(new Set(['wrong-number','full-rival','unassigned-prize','last-seat'].map(k=>shots[k].player)).size,1);
  const clues=[/unknown|not found|no such|no (?:live )?ship|number/i,/full|12\/12|at capacity/i,
    /prize|appoint|captain needed/i,/split|lost|wreck|relaunch/i,/old|retired|no such|not found|no (?:live )?ship|unknown/i,/held|reserved|relief/i];
  gate(failures.every(([k,id],i)=>view(k).note.includes('#'+id) && clues[i].test(view(k).note)), 'indistinguishable-refusals');
  // The same hull is now commanded. Verify physical identity twice, not merely HUD text.
  const twin=requested('drop-in',prize,1), other=states.reopened.otherWren;
  assert.notEqual(twin.id,other); assert.equal(twin.name,'Wren');
  assert.equal(ship('drop-in',prize).captain,surrendered);
  assert.equal(shots['drop-in'].wire.namesakes.length,2);
  assert.equal(aboard('twins',prize,1).id,twin.id);
  const rows=[other,twin.id].map(id=>view('twins').rows.find(r=>r.key==='pick:'+id));
  assert(rows.every(r=>r && /Wren/i.test(r.label)));
  gate(rows[0].label!==rows[1].label && /you|\(me\)/i.test(rows[1].label),'indistinguishable-crewmates');
  const moved=aboard('my-station',prize,1);
  assert.equal(moved.id,twin.id); assert.deepEqual([moved.room,moved.slot],[3,1]);
  assert.deepEqual(hand('my-station',other),hand('drop-in',other));
  assert.deepEqual([hand('my-station',other).room,hand('my-station',other).slot],[3,0]);
  assert.match(view('my-station').rows.find(r=>r.key==='gun:1').label,/YOU/);
  assert.match(view('my-station').rows.find(r=>r.key==='gun:0').label,/Wren/i);
  assert(attempt('drop-in').press.includes('gun:1'));
  assert.equal(ship('split-hull',dead).mode,'Split'); assert.equal(ship('split-hull',dead).captain,ash);
  assert(!ship('retired-number',dead) && dead!==replacement);
  assert.equal(ship('replacement',replacement).captain,ash); requested('replacement',replacement,1);
  assert.equal(shots['split-hull'].player,shots['replacement'].player);
  // Accepted-but-wrong destinations must not silently override an explicit correction.
  const mistake=requested('valid-mistake',flagship,1), retry=attempt('correction-result');
  assert.equal(view('options').leave,'Leave voyage'); assert.equal(view('options').pauseTitle,'Ship still live');
  assert(attempt('valid-mistake').idle && view('correction').edit);
  assert.equal(view('correction').number,String(prize)); assert.equal(retry.join,prize);
  assert.equal(states['correction-result'].choices.at(-1).join,prize);
  assert.equal(shots['valid-mistake'].player,shots['correction-result'].player);
  gate(retry.admission?.ship===prize,'explicit-correction-overridden');
  if (retry.admission?.ship!==prize) {
    if (retry.admission) assert.equal(aboard('correction-result',flagship,1).id,mistake.id);
    assert(players[shots['new-tab'].player].sameProfile);
    const corrected=requested('new-tab',prize,0); assert.notEqual(corrected.id,mistake.id);
    assert(states['new-tab'].hands.some(h=>h.ship===flagship && h.relief && h.rank===mistake.rank));
    assert.equal(players[shots['new-tab'].player].initial.callsign,'Drift');
  }
  // No out-of-range number or empty choice should buy a rival helm.
  for (const key of ['zero','fraction']) assert(!view(key).valid && view(key).validation && view(key).focus==='joinId' && !attempt(key));
  assert(!view('hidden-invalid').numberVisible && view('hidden-invalid').berth===expected[0]);
  gate(attempt('hidden-invalid')?.admission?.ship===flagship,'hidden-number-blocks-alternate');
  if (!attempt('hidden-invalid')) {
    assert(view('hidden-invalid').launch && !view('hidden-invalid').bad && !shots['hidden-invalid'].starts);
    assert(players[shots['hidden-invalid'].player].console.some(s=>s.includes('not focusable')));
  }
  if (attempt('overflow')) denied('overflow',2147483648);
  assert.deepEqual(states.overflow.choices,states.fraction.choices);
  requested('number-fixed',replacement,1);
  assert.equal(shots.overflow.player,shots['number-fixed'].player);
  gate(!view('overflow').valid || /ship|number|range/i.test(view('overflow').note),'opaque-overflow');
  const blank=attempt('blank-result');
  assert.equal(view('cleared').berth,expected[2]);
  gate(!blank && !view('cleared').valid,'empty-number-is-rival');
  if (blank?.admission) {
    assert.equal(view('cleared').number,''); assert.equal(blank.join,0);
    assert.equal(blank.admission.rank,2); aboard('blank-result',blank.admission.ship,2);
    assert(!ship('cleared',blank.admission.ship));
  }
  return {open,refusals:Object.fromEntries(failures.map(([k])=>[k,view(k).note])),
    guestTabs:players.length,submissions:attempts.length,images:Object.keys(shots).length,
    busy,prize,dead,replacement,spawnOccupants:colocated.length,otherWren:other,guestWren:twin.id,
    requestedCorrection:prize,actualCorrection:retry.admission?.ship,workaround:attempt('new-tab')?.admission?.ship};
}

if (process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  const [name,opt]=process.argv.slice(2);
  assert(/^run-[a-zA-Z0-9_-]+$/.test(name) && (!opt || opt==='--expect-open'));
  const dir=fileURLToPath(new URL('../../Evidence/BerthChoice/'+name+'/',import.meta.url));
  const run=JSON.parse(readFileSync(join(dir,'report.json'),'utf8'));
  const result=evaluate(run,dir); console.log(JSON.stringify(result,null,2));
  if (opt) {
    // A different failure (e.g. a timeout) must never count as the archived symptom.
    const {states,shots,players}=run;
    const starts=players.flatMap(p=>p.attempts);
    assert.deepEqual(Object.values(result.refusals),Array(6).fill('No open berth • choose another ship or launch your own'));
    assert.equal(result.actualCorrection,states.ready.flagship);
    assert.equal(result.workaround,result.prize);
    assert.equal(shots.overflow.view.note,'Invalid control message');
    assert.equal(shots['blank-result'].wire.hand.rank,2);
    assert.equal(shots['blank-result'].wire.hand.room,1);
    assert.equal(shots['hidden-invalid'].starts,0);
    assert.equal(shots.twins.view.rows.filter(r=>r.label==='Wren OFFICER 160').length,2);
    assert.deepEqual(states['blank-result'].choices.map(({join,name})=>[join,name]),
      starts.filter(a=>a.label!=='overflow').map(a=>[a.join,a.name]));
    assert.deepEqual(run.result,result);
    assert.equal(result.spawnOccupants,11);
    assert.deepEqual(result.open,['overlapping-arrivals','indistinguishable-refusals','indistinguishable-crewmates',
      'explicit-correction-overridden','hidden-number-blocks-alternate','opaque-overflow','empty-number-is-rival']);
    console.log('Verified archived counterexamples, not a passing UX gate.');
  } else if (result.open.length) process.exitCode=2;
}
