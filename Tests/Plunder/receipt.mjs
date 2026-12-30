// Recheck a recorded match without starting Chromium or reading a save.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {resolve} from 'node:path';
import {pathToFileURL} from 'node:url';

export function wallet(hud) {
  const match = hud.wallet.match(/^(\d+) cr\s*·\s*(\d+) hold$/i);
  assert(match, `Unreadable wallet: ${hud.wallet}`);
  return {credits: Number(match[1]), hold: Number(match[2])};
}

export function verify(run) {
  const at = (stage, who) => {
    const shot = run.shots.find(s => s.stage === stage && s.who === who);
    assert(shot, `Missing ${stage} / ${who}`);
    return shot.hud;
  };
  const initial = at('01-chart','miner'), pirate = at('01-chart','captain');
  const hands = ['captain', 'officer'];
  assert.match(initial.radio, /2 LINK/i);
  assert.match(initial.target, /^Iron · \d+$/i);
  assert.equal(pirate.target, initial.target);
  assert.notEqual(initial.ownCode, pirate.ownCode);
  assert.equal(pirate.ownCode, at('01-chart','officer').ownCode);
  const worth = Number(initial.detail.match(/(\d+) cr/i)?.[1]);
  assert.equal(worth, 84, 'Expected the starter iron shipment');
  for (const who of ['miner', 'captain']) {
    const racing = at('02-race', who);
    assert.match(racing.radarcap, /pilot engaged/i);
    assert.equal(racing.target, initial.target);
    assert(parseInt(racing.dist) < parseInt(at('01-chart', who).dist), `${who} did not close`);
    const contest = at('03-contested', who);
    assert.equal(contest.target, initial.target);
    assert(parseInt(contest.dist) <= 54);
    assert(Number(contest.speeds.match(/([\d.]+) m\/s/i)?.[1]) < 8);
  }
  assert.match(at('03-contested','miner').meterText, /extract iron/i);
  assert.match(at('03-contested','captain').toast, /unclaimed|claimed|occupied|another crew/i);
  assert.match(at('04-loaded','miner').log, /iron secured/i);
  assert.match(at('04-loaded','officer').log, /Silk Knife marked/i);
  assert.match(at('05-disabled','captain').detail, /disabled/i);
  assert.match(at('05-disabled','captain').log, /drive hit/i);
  assert.match(at('06-boarding','miner').alarm, /hostile aboard/i);
  for (const who of hands) {
    assert.match(at('06-boarding',who).berth, /boarding/i);
    assert.equal(at('06-boarding',who).target, initial.ownName);
    assert.match(at('12-redock',who).log, /\+0 cr/i);
  }
  assert.match(at('07-terms','miner').log, /captain down/i);
  assert.match(at('07-terms','captain').choices, /claim bounty/i);
  assert.match(at('08-prize','captain').log, /bounty claimed/i);
  assert.match(at('08-prize','miner').alarm, /rescue skiff/i);
  const locked = at('09-lockout','captain'), neutral = at('10-refused','captain');
  for (const h of [locked,neutral]) {
    assert.match(h.target, /^anchorage$/i);
    assert(parseInt(h.dist) < 99);
  }
  assert.match(locked.detail, /lockout/i);
  assert.match(locked.toast, /port closed/i);
  assert.match(neutral.detail, /neutral port/i);
  assert.match(at('10-refused','officer').toast, /captain/i);
  // A target lock is not a race, nor is a delayed toast proof of who docked.
  function inputBetween(who, input, from, to) {
    const boundary = stage => run.shots.find(s=>s.stage===stage).ms;
    const event = run.inputs.find(e=>e.who===who && e.input===input && e.ms>=boundary(from) && e.ms<=boundary(to));
    assert(event, `No ${who} ${input} between ${from} and ${to}`);
    return event.ms;
  }
  const starts = ['miner','captain'].map(who=>inputBetween(who,'Enter','01-chart','02-race'));
  assert(Math.abs(starts[0]-starts[1])<300, 'Captains did not start together');
  assert(inputBetween('miner','m','02-race','03-contested') < inputBetween('captain','m','02-race','03-contested'));
  for (const who of ['miner',...hands]) inputBetween(who,'f','06-boarding','07-terms');
  inputBetween('captain','Click execute','07-terms','08-prize');
  inputBetween('officer','o','09-lockout','10-refused');
  inputBetween('captain','o','10-refused','11-paid');
  const roles = {captain: /Captain.*Helm/i, officer: /Officer/i, miner: /Captain.*Helm/i};
  // Flight-03: first claim on a hull adds 105, declining survivors adds 45.
  // Check the delta over BOTH bonuses, not just a nonzero pirate hold.
  const gross = worth + 105 + 45;
  const share = gross / hands.length;
  const receipts = {};
  for (const [who, role] of Object.entries(roles)) {
    const start = at('01-chart', who);
    assert.match(start.berth, role);
    const {credits, hold} = wallet(start);
    assert.equal(hold, 0);
    const aboard = who !== 'miner';
    const check = (stage, expectedHold, gain = 0) => {
      assert.deepEqual(wallet(at(stage, who)), {credits: credits + gain, hold: expectedHold}, `${who} / ${stage}`);
    };
    check('04-loaded', aboard ? 0 : worth);
    check('08-prize', aboard ? gross : 0);
    check('10-refused', aboard ? gross : 0);
    check('11-paid', 0, aboard ? share : 0);
    check('12-redock', 0, aboard ? share : 0);
    const paid = at('11-paid', who);
    assert.match(paid.berth, role);
    if (aboard) {
      assert.equal(paid.ownCode, start.ownCode);
      assert.match(paid.alarm, /serviced/i);
      assert(paid.log.includes(`+${share} cr`));
    } else {
      assert.notEqual(paid.ownCode, start.ownCode, 'The losing captain did not get a fresh hull');
    }
    receipts[who] = {before:credits, after:wallet(paid).credits, gain:wallet(paid).credits-credits};
  }
  assert.equal(receipts.captain.gain + receipts.officer.gain, gross);
  assert.deepEqual(run.errors, []);
  return {iron:worth, firstCapture:105, bounty:45, gross, receipts};
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const dir = resolve(process.argv[2] || 'Evidence/Plunder');
  const run = JSON.parse(readFileSync(resolve(dir,'match.json'),'utf8'));
  console.log(verify(run));
  for (const shot of run.shots) {
    const image = readFileSync(resolve(dir,shot.file));
    assert.equal(image.toString('ascii',1,4), 'PNG');
    assert.equal(image.readUInt32BE(16), run.viewport.width);
    assert.equal(image.readUInt32BE(20), run.viewport.height);
  }
  assert.equal(run.closed, true);
  assert.equal(run.result, 'PASS');
  console.log(`${run.shots.length} PNGs checked; match closed`);
}
