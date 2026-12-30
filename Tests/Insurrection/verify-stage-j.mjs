// Archived verifier for explicit Stage-J evidence only; no live runs.
// Check the live HUD record and its matching PNGs without starting the game or reading a save.
import assert from 'node:assert/strict';
import {readFileSync, readdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';

export const root = fileURLToPath(new URL('../../Evidence/Insurrection/', import.meta.url));
export const crew = ['Gale','Rook','Vale','Pip'];
export const hp = view => Number(view.health?.match(/\b(\d+)\s*HP/i)?.[1]);
const speed = view => Number(view.speeds.match(/([\d.]+) m\/s$/i)?.[1]);

// Require actual views from both sides, not just a report that calls itself a PASS.
const photos = {
  '01-crew':['Gale','Rook'], '02-declared':['Gale','Rook'], '02-hatch':['Rook'],
  '03-duel':['Pip','Rook','Vale'], '04-return-fire':['Gale','Rook','Vale'],
  '05-takeover':['Gale','Pip','Rook'], '05-medbay':['Gale'],
  '06-recovered':['Gale','Rook'], '06-refused':['Gale'], '07-underway':['Gale','Rook'],
  '08-challenge':['Gale','Vale'], '09-defence':['Gale','Rook'],
  '10-suppressed':['Rook','Vale'], '11-watch':['Rook','Vale']
};
function checkFrames(run,folder) {
  assert.equal(run.origin,'http://127.0.0.1:39449');
  assert(run.matchPort>=1024 && run.matchPort<=65535 && run.matchPort!==39449);
  assert.equal(run.contexts,crew.length,'Four independent players required');
  assert.deepEqual(run.errors,[]);
  for (const who of crew) {
    const player = run.players[who];
    assert.equal(player.mode,who==='Gale'?'host':'join host crew');
    assert.match(player.sound,/sound off/i);
    assert.match(player.quality,/graphics · lean/i);
  }
  const host = run.frames['01-crew'].hud.Gale;
  assert.match(host.ownCode,/^hull 02 \/ #\d+$/i);
  assert.match(host.ownName,/^Keelwing$/i);
  let screenshots = 0, previous = -1;
  for (const [stage,names] of Object.entries(photos)) {
    const f = run.frames[stage];
    assert(f && f.ms>previous,`Missing or out of order: ${stage}`);
    previous = f.ms;
    assert.match(f.hud.Gale.radio,/\b3 LINK\b/i,'Host lost a peer');
    for (const who of crew) {
      const v = f.hud[who];
      assert.equal(v.ownCode,host.ownCode,`${who} left the ship at ${stage}`);
      assert.match(v.health,new RegExp(`\\b${who}$`,'i'));
      // Compare each player's own rank and HP against all four independent Crew menus.
      const expected = `${v.berth.split(' / ')[0]} ${hp(v)}`;
      for (const observer of crew) {
        const rows = f.hud[observer].rows.filter(r=>r.key.startsWith('pick:') && r.text.split(' • ')[0]===who);
        assert.equal(rows.length,1,`${stage}: ${observer} missing ${who}`);
        assert.equal(rows[0].sub.toUpperCase().replace(/\s+/g,' '),expected,`${stage}: ${observer} disagrees about ${who}`);
      }
    }
    assert.deepEqual([...f.photos].sort(),names,`Missing photo at ${stage}`);
    for (const name of names) {
      const image = readFileSync(join(folder,`${stage}-${name}.png`));
      assert.equal(image.toString('ascii',1,4),'PNG');
      assert.equal(image.readUInt32BE(16),run.viewport.width);
      assert.equal(image.readUInt32BE(20),run.viewport.height);
      assert.equal(image.subarray(-8,-4).toString('ascii'),'IEND');
      screenshots++;
    }
  }
  return screenshots;
}

export function verify(run, folder) {
  const screenshots = checkFrames(run,folder);
  const at = (stage,who) => run.frames[stage].hud[who];
  const input = (from,to,who,action,count=1) => {
    const matches = run.inputs.filter(e=>e.who===who && e.input===action && e.ms>=(run.frames[from]?.ms||0) && e.ms<=run.frames[to].ms);
    assert.equal(matches.length,count,`${from} → ${to}: ${who} ${action}`);
  };
  const roster = (stage,roles,health) => {
    for (const [i,who] of crew.entries()) {
      const v = at(stage,who);
      assert.equal(v.berth,roles[i],`${stage} / ${who}`);
      assert.equal(hp(v),health[i],`${stage} / ${who}`);
    }
  };
  const captain='CAPTAIN / HELM', officer='OFFICER / LOWER DECK', hand='DECKHAND / LOWER DECK';
  const initial=[captain,officer,officer,hand], duel=[captain,'OFFICER / TOP DECK',officer,hand];
  const final=[hand,captain,officer,hand];
  roster('01-crew',initial,[240,160,160,120]);
  input(null,'01-crew','Rook','1');
  assert.match(at('01-crew','Rook').toast,/only the captain steers/i);
  assert.match(at('01-crew','Rook').choices,/raise mutiny/i);
  assert.doesNotMatch(at('01-crew','Gale').choices,/raise mutiny/i);
  input('01-crew','02-declared','Rook','click mutiny');
  input('02-declared','02-hatch','Rook','f');
  assert.match(at('02-hatch','Rook').toast,/target on another deck/i);
  assert.match(at('02-hatch','Rook').readiness,/Gale.*Helm.*Ready/i);
  roster('02-hatch',initial,[240,160,160,120]);
  input('02-hatch','03-duel','Vale','click mutiny');
  input('02-hatch','03-duel','Rook','3');
  roster('03-duel',duel,[240,160,160,120]);
  for (const who of crew) {
    assert.match(at('02-declared',who).log,/Rook has raised the red flag.*mutiny/i);
    assert.match(at('03-duel',who).log,/Vale has raised the red flag.*mutiny/i);
    assert.match(at('03-duel',who).alarm,/hostile aboard/i);
    assert.match(at('05-takeover',who).log,/Gale down.*Rook seized the helm/i);
    assert.doesNotMatch(at('05-takeover',who).choices,/hostiles/i);
  }
  assert.match(at('03-duel','Rook').readiness,/Gale.*10\.0 M/i);
  assert.match(at('03-duel','Rook').secondary,/sidearm/i);
  assert.match(at('03-duel','Pip').primary,/cutlass/i);
  input('03-duel','04-return-fire','Pip','Space');
  input('03-duel','04-return-fire','Gale','click sidearm');
  input('03-duel','05-takeover','Rook','f',8);
  assert.match(at('04-return-fire','Rook').log,/Rook hit Gale.*Gale hit Rook.*Pip hit Vale/i);
  roster('04-return-fire',duel,[208,111,117,120]);
  const damage = (target,from,to) => run.hits.filter(h=>h.target===target && h.ms>=run.frames[from].ms && h.ms<=run.frames[to].ms);
  const shots = damage('Gale','03-duel','05-takeover');
  assert.deepEqual(shots.map(h=>h.after),[208,176,144,112,80,48,16,0]);
  assert(shots.every(h=>h.who==='Rook' && h.action==='f'));
  roster('05-takeover',final,[0,166,117,120]);
  input('05-takeover','05-medbay','Gale','click mutiny');
  assert.match(at('05-medbay','Gale').alarm,/medbay/i);
  assert.match(at('05-medbay','Gale').toast,/recovering in the medbay/i);
  assert.doesNotMatch(at('05-medbay','Rook').alarm,/hostile/i);
  roster('06-recovered',final,[120,166,117,120]);
  input('05-medbay','06-recovered','Gale','1');
  assert.match(at('06-recovered','Gale').toast,/only the captain steers/i);
  input('06-recovered','06-refused','Gale','Enter');
  assert.match(at('06-refused','Gale').toast,/helm|captain/i);
  input('06-refused','07-underway','Rook','Enter');
  const ore = at('06-refused','Gale').target;
  assert.match(ore,/^Iron · \d+$/i);
  for (const who of ['Gale','Rook']) {
    const before = at('06-refused',who), after = at('07-underway',who), arrival = at('08-challenge',who);
    for (const view of [before,after,arrival]) assert.equal(view.target,ore);
    assert.equal(speed(before),0);
    assert.match(before.pilot,/set course/i);
    assert.match(after.radarcap,/pilot engaged/i);
    assert(speed(after)>0 && parseFloat(before.dist)-parseFloat(after.dist)>=20,`${who}: no course progress`);
    assert.equal(speed(arrival),0);
    assert(parseFloat(arrival.dist)<=54);
  }
  input('07-underway','08-challenge','Vale','click mutiny');
  roster('08-challenge',final,[120,166,117,120]);
  const former = at('08-challenge','Gale');
  assert.doesNotMatch(former.choices,/sidearm/i);
  assert.match(former.primary,/cutlass/i);
  assert.match(at('08-challenge','Rook').log,/Vale.*mutiny/i);
  input('08-challenge','09-defence','Vale','f');
  input('08-challenge','09-defence','Gale','Space');
  roster('09-defence',final,[88,166,74,120]);
  input('09-defence','10-suppressed','Pip','Space');
  input('09-defence','10-suppressed','Gale','Space');
  const blows = damage('Vale','08-challenge','10-suppressed');
  assert.deepEqual(blows.map(h=>[h.who,h.after]),[['Gale',74],['Pip',31],['Gale',0]]);
  assert.match(at('10-suppressed','Vale').alarm,/medbay/i);
  roster('10-suppressed',final,[88,166,0,120]);
  roster('11-watch',final,[88,166,160,120]);
  input('10-suppressed','11-watch','Vale','1');
  assert.match(at('11-watch','Vale').toast,/only the captain steers/i);
  for (const who of crew) {
    assert.match(at('10-suppressed',who).log,/Vale down.*Gale hit Vale.*Pip hit Vale/i);
    assert.doesNotMatch(at('11-watch',who).alarm,/hostile|medbay/i);
    assert.doesNotMatch(at('11-watch',who).choices,/hostiles/i);
  }
  return {ship:former.ownCode,captain:'Rook',former:'Gale',suppressed:'Vale',screenshots,
    staleDeckWarning:/another deck/i.test(at('04-return-fire','Rook').toast),
    medbayHelmPrompts:/throttle/i.test(at('05-medbay','Gale').guide)};
}

// Preserve the two historical report links without offering a fallback for new evidence.
export const archives = ['run-2026-12-29T10-28-15-366Z-Kkf6U1','run-2026-12-29T10-23-11-316Z-wVPCmj'];
export function archived(id) {
  assert(archives.includes(id),'Use a documented Stage-J archive ID');
  const folder = join(root,id,'proof');
  const run = JSON.parse(readFileSync(join(folder,'match.json'),'utf8'));
  assert.equal(run.format,undefined);
  assert.match(run.exe,/Stage-J[\\/]SolarCutthroats\.exe$/);
  assert.equal(run.result,'PASS',run.failure);
  assert.equal(run.closed,true);
  assert.deepEqual(run.saveFiles,[]);
  assert.deepEqual(readdirSync(join(root,id)),['proof']);
  assert.equal(run.inputs.at(-1).input,'click end hosted match');
  console.log('ARCHIVE Stage-J PASS',id,verify(run,folder));
}
if (process.argv[1] && pathToFileURL(process.argv[1]).href === import.meta.url) archived(process.argv[2]);