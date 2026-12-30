// Audit the most recent live capture, or a specific run named in FLEET_RUN.
import assert from 'node:assert/strict';
import {existsSync, readFileSync, readdirSync} from 'node:fs';
import {join} from 'node:path';
import test from 'node:test';
import {fileURLToPath} from 'node:url';

const root = fileURLToPath(new URL('../../Evidence/FleetQA/', import.meta.url));
const run = process.env.FLEET_RUN || (existsSync(root) && readdirSync(root).filter(k => /^run-[\dTZ-]+$/.test(k)).sort().at(-1));
const folder = join(root, run || 'no-run');
const report = join(folder, 'fleet.json');
const proof = existsSync(report) && JSON.parse(readFileSync(report, 'utf8'));
// Older, archived runs predate pinned identities and order-aware pilot buttons.
const pinned = proof?.schema === 2 || proof?.schema === 3;
const bound = proof?.schema === 3 || proof?.frames?.['06-appointed']?.Atlas?.rows?.some(r=>/^command:\d+:/.test(r.key));
const fullName = view => pinned ? `#${view.ownCode.split('#')[1]} ${view.ownName}` : view.ownName;
const crewLabel = view => pinned ? `#${view.ownCode.split('#')[1]} Ghost` : view.ownName;
const releaseLabel = number => pinned ? `Release helm #${number}` : 'Release helm';
function orderKey(view,escort,recall=false){
  if(!bound)return `command:${escort}`;
  const destination=recall ? escort : /^(?:Gold|Iron) · (\d+)$/.exec(view.target)?.[1];
  const flagship=/^Hull \d+ \/ #(\d+)$/.exec(view.ownCode)?.[1];
  assert(destination&&flagship,'Expected a labelled destination and flagship number');
  assert.equal(view.rows.filter(r=>r.key.startsWith(`command:${escort}:`)).length,1);
  return `command:${escort}:${destination}:${flagship}`;
}
function hud(stage, name) {
  const frame = proof?.frames?.[stage]?.[name];
  assert.ok(frame, `Missing real ${stage} HUD for ${name}; run node Playtest/qa/fleet.mjs`);
  assert.match(frame.health, new RegExp(name, 'i'), 'identify the player on their own HUD');
  return frame;
}
function picture(stage, name) {
  const png = readFileSync(join(folder, `${stage}-${name}.png`));
  assert.equal(png.toString('ascii', 1, 4), 'PNG');
  assert.ok(png.readUInt32BE(16) >= 1280 && png.readUInt32BE(20) >= 720);
}

test('three live players: one flagship with a human officer, one rival captain', () => {
  const host = hud('01-crews', 'Atlas');
  const officer = hud('01-crews', 'Piper');
  const rival = hud('01-crews', 'Sable');
  assert.equal(proof.contexts, 3);
  assert.deepEqual(proof.errors, []);
  assert.match(host.radio, /\b2 LINK\b/i);
  assert.match(host.ownName, /^Keelwing$/i);
  assert.match(host.berth, /^Captain\s*\/\s*Helm$/i);
  assert.equal(officer.ownCode, host.ownCode);
  assert.match(officer.berth, /^Officer\s*\/\s*Lower deck$/i);
  assert.match(rival.ownName, /^Secondhand Ghost$/i);
  assert.notEqual(rival.ownCode, host.ownCode);
  assert.match(rival.berth, /^Captain\s*\/\s*Helm$/i);
  assert.match(host.target, /Secondhand Ghost/i);
  assert.ok(parseFloat(host.dist) > 0 && parseFloat(host.dist) < 64);
  assert.match(host.sector, /Ion drive/i);
  assert.match(host.primary, /Storm lance/i);
  picture('01-crews', 'Atlas');
});

function row(view, key) {
  assert.equal(view.panel, 'Crew');
  const result = view.rows.find(r => r.key === key);
  assert.ok(result, `Missing ${key} from ${view.health}'s crew panel`);
  return result;
}

test('a living rival voluntarily yields after the drive hit and boarding', () => {
  const boarder = hud('02-boarded', 'Atlas');
  const defender = hud('02-boarded', 'Sable');
  assert.match(boarder.berth, /Captain \/ Boarding/i);
  assert.match(boarder.detail, /Disabled/i);
  assert.match(defender.log, /Drive damaged/i);
  assert.match(defender.alarm, /Hostile aboard/i);
  assert.match(row(defender, 'yield').text, /Surrender/i);
  assert.match(defender.health, /240 HP/i);
  const yielded = hud('03-terms', 'Sable');
  assert.match(yielded.log, /offers surrender/i);
  assert.match(yielded.alarm, /Colours struck/i);
  assert.match(yielded.health, /240 HP/i);
  const terms = hud('03-terms', 'Atlas');
  assert.match(terms.detail, /Surrendered/i);
  assert.match(terms.alarm, /Enemy surrendered/i);
  assert.equal(row(terms, 'accept').text, 'Accept their crew');
  assert.equal(row(terms, 'execute').text, 'Claim bounty');
  picture('02-boarded', 'Sable');
  picture('03-terms', 'Atlas');
  picture('03-terms', 'Sable');
});

test('acceptance recruits the former captain as a deckhand without helm authority', () => {
  const winner = hud('04-recruited', 'Atlas');
  const recruit = hud('04-recruited', 'Sable');
  assert.match(winner.primary, /Assign captain/i);
  assert.match(winner.detail, /Prize/i);
  assert.match(winner.log, /captured/i);
  assert.equal(recruit.ownCode, winner.ownCode);
  assert.match(recruit.berth, /^Deckhand \/ Lower deck$/i);
  assert.match(recruit.health, /120 HP/i);
  assert.match(recruit.toast, /Only the captain steers/i);
  const entry = winner.rows.find(r => r.text === (pinned ? `P${r.key.split(':')[1]} Sable` : 'Sable'));
  assert.match(entry?.sub, /^Deckhand\s+120$/i);
  picture('04-recruited', 'Sable');
});

test('the named human officer, not an AI or the surrendered captain, takes the exact prize hull', () => {
  const named = hud('05-nominee', 'Atlas');
  const before = hud('05-nominee', 'Piper');
  assert.match(before.berth, /Officer \/ Lower deck/i);
  assert.match(before.toast, /Only the captain steers/i);
  const selected = named.rows.filter(r => r.selected && r.key.startsWith('pick:'));
  assert.equal(selected.length, 1);
  const id = selected[0].key.split(':')[1];
  assert.match(id,/^[1-9]\d*$/);
  const title = pinned ? `P${id} Piper` : 'Piper';
  if(pinned)assert.ok(before.health.endsWith(title));
  assert.equal(selected[0].text, title);
  assert.match(selected[0].sub, /^Officer\s+160$/i);
  const hull = hud('01-crews','Sable').ownCode.split('#')[1];
  assert.equal(row(named, pinned ? `appoint:${id}:${hull}` : 'appoint').text, `Promote ${title}`);
  const prize = hud('06-appointed', 'Piper');
  const host = hud('06-appointed', 'Atlas');
  assert.equal(prize.ownCode, hud('01-crews', 'Sable').ownCode);
  assert.equal(host.ownCode, before.ownCode);
  assert.match(prize.berth, /^Captain \/ Helm$/i);
  assert.match(prize.health, /240 HP/i);
  assert.match(prize.log, /Piper takes command under Atlas/i);
  assert.match(prize.alarm, /Under flagship orders/i);
  assert.match(host.primary, /Fleet orders/i);
  const number = prize.ownCode.split('#')[1];
  assert.equal(row(host, orderKey(host,number,true)).text, `Recall ${crewLabel(prize)}`);
  assert.equal(row(host, `release:${number}`).text, releaseLabel(number));
  picture('05-nominee', 'Atlas');
  picture('06-appointed', 'Piper');
});

test('the flagship dispatches the prize to the selected deposit and can override its captain', () => {
  const planned = hud('07-destination', 'Atlas');
  const before = hud('07-destination', 'Piper');
  const number = before.ownCode.split('#')[1];
  const order = row(planned, orderKey(planned,number));
  assert.equal(order.text, `Order ${crewLabel(before)}`);
  assert.match(order.sub, /^(Iron|Gold) · \d+$/);
  assert.equal(order.sub, planned.target);
  assert.equal(before.target, planned.target);
  assert.match(before.pilot, pinned ? /Flagship orders/i : /Set course/i);
  if(pinned){assert.equal(before.pilotLocked,true);assert.equal(before.selectedCourse,false);}
  const underway = hud('08-under-orders', 'Piper');
  assert.equal(underway.target, planned.target);
  assert.match(underway.pilot, pinned ? /Flagship orders/i : /Cancel/i);
  if(pinned){assert.equal(underway.pilotLocked,true);assert.equal(underway.selectedCourse,true);}
  assert.match(underway.log, /Flagship orders received/i);
  assert.match(underway.alarm, /Under flagship orders/i);
  assert.match(underway.toast, bound ? /^Flagship course • ask the flagship to release your helm$/i : /Flagship course • desert in Crew to break away/i);
  assert.ok(parseFloat(underway.dist) <= parseFloat(before.dist) - 25, 'prize closed at least 25 m on the chosen deposit');
  assert.ok(parseFloat(underway.dist) > 54, 'still in transit, not auto-released by arrival');
  assert.equal(row(hud('08-under-orders', 'Atlas'), `release:${number}`).text, releaseLabel(number));
  picture('07-destination', 'Atlas');
  picture('08-under-orders', 'Piper');
});

test('release ends the order, not the alliance; the prize captain can set course and arrive', () => {
  const host = hud('09-released', 'Atlas');
  const free = hud('09-released', 'Piper');
  const number = free.ownCode.split('#')[1];
  assert.equal(row(host, orderKey(host,number)).text, `Order ${crewLabel(free)}`);
  assert.ok(!host.rows.some(r => r.key.startsWith('release:')));
  assert.match(free.log, /Helm released • still in fleet/i);
  assert.match(free.pilot, /Set course/i);
  if(pinned){assert.equal(free.pilotLocked,false);assert.equal(free.selectedCourse,false);}
  assert.match(free.radarcap, /Tactical/i);
  assert.equal(free.alarm, '');
  assert.ok(parseFloat(free.dist) > 54, 'manual release before arrival');
  assert.equal(row(free, 'break').text, 'Desert fleet');
  assert.equal(row(free, 'break').sub, '−20% power');
  const ownCourse = hud('10-free-helm', 'Piper');
  assert.equal(ownCourse.target, hud('07-destination', 'Atlas').target);
  assert.match(ownCourse.pilot, /Cancel/i);
  assert.match(ownCourse.radarcap, /Pilot engaged/i);
  assert.equal(ownCourse.alarm, '');
  assert.equal(ownCourse.toast, '');
  const arrived = hud('11-deposit', 'Piper');
  assert.equal(arrived.target, ownCourse.target);
  assert.ok(parseFloat(arrived.dist) <= 54);
  assert.ok(Number(arrived.speeds.match(/([\d.]+) m\/s$/)?.[1]) < 8, 'below the mining speed limit');
  assert.match(arrived.pilot, /Set course/i);
  assert.match(arrived.primary, /Mine/i);
  assert.equal(row(arrived, 'break').text, 'Desert fleet');
  picture('09-released', 'Piper');
  picture('10-free-helm', 'Piper');
  picture('11-deposit', 'Piper');
});

test('desertion revokes flagship commands and applies the 20% penalty to the prize, not the flagship', () => {
  const before = hud('11-deposit', 'Atlas');
  const deserter = hud('12-deserted', 'Piper');
  const host = hud('12-deserted', 'Atlas');
  const recruit = hud('12-deserted', 'Sable');
  const number = deserter.ownCode.split('#')[1];
  assert.equal(before.target, fullName(deserter));
  assert.match(before.primary, /Fleet orders/i);
  assert.equal(row(before, orderKey(before,number,true)).text, `Recall ${crewLabel(deserter)}`);
  assert.equal(host.panel, 'Crew');
  assert.equal(host.target, before.target);
  assert.match(host.primary, /Storm lance/i);
  assert.ok(!host.rows.some(r => /^(command|release|target):/.test(r.key)));
  assert.match(host.radio, /\b2 LINK\b/i);
  assert.equal(deserter.panel, 'Crew');
  assert.ok(!deserter.rows.some(r => r.key === 'break'));
  assert.match(deserter.berth, /Captain \/ Helm/i);
  assert.equal(deserter.ownCode, hud('01-crews', 'Sable').ownCode);
  assert.equal(deserter.alarm, 'Deserter • −20% until victory');
  assert.match(deserter.log, /Deserter • minus 20% power until victory/i);
  assert.doesNotMatch(host.alarm + recruit.alarm, /Deserter|20%/i);
  assert.equal(recruit.ownCode, host.ownCode);
  assert.match(recruit.berth, /Deckhand \/ Lower deck/i);
  assert.equal(recruit.panel, 'Crew');
  assert.ok(!recruit.rows.some(r => /^(command:|release:|break$|appoint(?:$|:))/.test(r.key)));
  const rival = hud('13-rivals', 'Piper');
  assert.equal(rival.target, fullName(host));
  assert.match(rival.primary, /Storm lance/i);
  assert.equal(rival.alarm, deserter.alarm, 'debuff persists after the event log clears');
  assert.doesNotMatch(rival.log, /Deserter/i);
  picture('12-deserted', 'Atlas');
  picture('12-deserted', 'Piper');
  picture('13-rivals', 'Piper');
});
