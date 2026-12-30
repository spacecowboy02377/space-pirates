// Replay the paired, visible HUD observations without connecting to a player.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {basename,join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';

export const rounds = view => Number(view.readiness.match(/(\d+) rounds?\b/i)?.[1]);
export const flares = view => Number(view.readiness.match(/(\d+) flares?\b/i)?.[1]);
export const hp = view => Number(view.health.match(/(\d+) HP\b/i)?.[1]);
const duel = view => Number(view.readiness.match(/Rook\s*\/\s*(\d+) HP/i)?.[1]);
const hasField = /Interception field.*3\.6 s/i;
const stock = view => [rounds(view),flares(view)];
const idle = view => /point defen[cs]e/i.test(view.primary) && /mark/i.test(view.secondary);
export function shipLabel(run,view) {
  if(run.schema!==2)return view.ownName;
  const code=view.ownCode.match(/#\d+$/)?.[0];
  assert.ok(code,'Missing ship ID on player HUD');
  return `${code} ${view.ownName}`;
}
export function audit(run,folder) {
  const f = run.frames;
  const frame = name=>{
    const pair = f[name];
    assert(pair, 'Missing paired HUD: '+name);
    for (const crew of ['Beacon','Rook']) {
      const hud = pair[crew];
      assert.match(hud.health,new RegExp(crew,'i'));
      assert(hud.berth && Number.isFinite(hud.hull),`Lost ${crew} HUD at ${name}`);
    }
    return pair;
  };
  const first = frame('helm');
  assert.deepEqual(run.viewport,{width:960,height:600});
  assert.deepEqual(run.errors,[]);
  assert.equal(Object.keys(run.players).length,2);
  for(const p of Object.values(run.players)) {
    assert.match(p.quality,/lean/i);assert.match(p.sound,/sound off/i);
  }
  assert.match(first.Beacon.radio,/1 link/i);
  assert.notEqual(first.Beacon.ownCode,first.Rook.ownCode);
  assert.equal(shipLabel(run,first.Beacon),first.Rook.target);
  assert.equal(shipLabel(run,first.Rook),first.Beacon.target);
  assert.match(first.Beacon.berth,/captain.*helm/i);
  assert.deepEqual(stock(first.Beacon),[70,6]);
  assert.match(first.Beacon.toast,/lookout|watch/i);
  const options=frame('options').Beacon;
  assert(options.rows.some(r=>/mark.*14 s/i.test(r[1])), 'Missing advertised 14 s mark');
  assert(options.rows.some(r=>r[0]==='flare' && /intercept/i.test(r[1])));
  const mark = frame('mark').Beacon;
  assert.match(mark.berth,/watch|lookout/i);
  assert(idle(mark));
  assert.match(mark.log,/Secondhand Ghost marked.*lead assist/i);
  assert.deepEqual(stock(mark),[70,6]);
  const point = frame('point');
  assert.deepEqual(stock(point.Beacon),[69,6]);
  assert.match(point.Beacon.log,/Secondhand Ghost.*Hull hit/i);
  assert.match(point.Beacon.detail,/91% hull/i);
  assert.equal(point.Rook.hull,91);
  const active = frame('armed');
  assert.equal(flares(active.Beacon),5);
  assert.match(active.Beacon.log,hasField);
  const intercept = frame('intercept');
  assert.match(intercept.Rook.log,/shot deflected/i);
  assert.deepEqual(stock(intercept.Rook),[69,6]);
  assert.equal(intercept.Beacon.hull,100);
  assert.match(intercept.Rook.detail,/100% hull/i);
  const cold = frame('cooldown').Beacon;
  assert.equal(flares(cold),5);
  assert.match(cold.berth,/watch|lookout/i);
  assert.match(cold.sheet,/gunnery/i);
  const control = frame('control');
  assert.equal(control.Rook.berth,intercept.Rook.berth);
  assert.equal(control.Rook.dist,intercept.Rook.dist);
  assert.equal(control.Rook.sector,intercept.Rook.sector);
  assert.equal(control.Rook.primary,intercept.Rook.primary);
  assert.deepEqual(stock(control.Rook),[68,6]);
  assert.match(control.Rook.log,/Keelwing.*Hull hit/i);
  assert.match(control.Rook.detail,/76% hull/i);
  assert.equal(control.Beacon.hull,76);
  assert.match(control.Beacon.log,/Hull breached/i);
  assert(run.times.firstShot<3600 && run.times.retry>3600 && run.times.control>run.times.retry);
  assert(run.times.second>run.times.control && run.times.second<9000);
  assert(run.rearm.length>1 && run.rearm.slice(0,-1).every(r=>r.stock===3));
  assert.equal(run.rearm.at(-1).stock,2);
  assert(run.rearm.at(-1).elapsed>run.rearm.at(-2).elapsed);
  let ammo = rounds(control.Rook);
  for(const weapon of ['missile','repeater','laser']) {
    const hit = frame(weapon);
    assert.match(hit.Rook.primary,new RegExp(weapon,'i'));
    assert.match(hit.Rook.log,/shot deflected/i);
    assert.equal(rounds(hit.Rook),ammo-1,'One round per '+weapon);
    assert(run.times[weapon]>0 && run.times[weapon]<3600,'Shot outside field: '+weapon);
    ammo = rounds(hit.Rook);
    assert.equal(hit.Beacon.hull,control.Beacon.hull,weapon+' hit through screen');
  }
  const deployments = ['armed','second','third','fourth','fifth','sixth'].map(name=>frame(name).Beacon);
  assert.deepEqual(deployments.map(flares),[5,4,3,2,1,0]);
  for(const hud of deployments) assert.match(hud.log,hasField);
  const repeat = frame('repeat').Beacon;
  assert.notEqual(repeat.berth,deployments[4].berth);
  assert.equal(flares(repeat),1,'Changing watch bypassed ship cooldown');
  const dry = frame('dry').Beacon;
  assert.equal(flares(dry),0);
  assert.doesNotMatch(dry.log,hasField);
  assert(run.times.dry>run.times.second,'Empty test still within measured rearm interval');
  assert.match(frame('barred').Beacon.toast,/combat|closed|locked/i);
  assert.equal(flares(frame('barred').Beacon),0);
  assert(run.times.barred<32000 && run.times.dock>32000);
  const docked = frame('docked').Beacon;
  assert.match(docked.alarm,/anchorage.*serviced|docked|moored/i);
  assert.match(docked.log,/repairs and supplies/i);
  assert.deepEqual(stock(docked),[70,6]);
  assert.equal(docked.hull,100);
  const restocked = frame('restocked').Beacon;
  assert.equal(flares(restocked),5);assert.match(restocked.log,hasField);
  const lance = frame('lance').Rook;
  assert.match(lance.primary,/storm lance/i);
  assert.match(lance.sector,/ion drive/i);
  assert.match(lance.detail,/under sail/i);
  assert.equal(lance.target,shipLabel(run,first.Beacon));
  const board = frame('board');
  assert.match(board.Beacon.alarm,/hostile aboard/i);
  assert.match(board.Beacon.berth,/watch|lookout/i);
  assert.match(board.Beacon.primary,/repel/i);
  assert.match(board.Beacon.secondary,/sidearm/i);
  assert.match(board.Rook.berth,/boarding/i);
  assert.match(board.Rook.detail,/disabled/i);
  assert.match(board.Rook.log,/Rook boarded Keelwing/i);
  assert(parseFloat(board.Rook.dist)>0 && parseFloat(board.Rook.dist)<64);
  assert.equal(duel(board.Beacon),240);
  assert.equal(hp(board.Rook),240);
  for(const [stage,expected] of [['sidearm',191],['repel',141]]) {
    const hit=frame(stage);
    assert.equal(hit.Beacon.berth,board.Beacon.berth);
    assert.match(hit.Beacon.log,/Beacon hit Rook/i);
    assert.equal(duel(hit.Beacon),expected,stage+' damage');
    assert.equal(hp(hit.Rook),expected,stage+' not mirrored on boarder');
    assert.equal(hit.Rook.hull,board.Rook.hull,'Duel shot hit rival hull');
  }
  const down = frame('down');
  assert.equal(hp(down.Rook),0);assert.match(down.Rook.alarm,/medbay/i);
  assert.doesNotMatch(down.Beacon.alarm,/hostile aboard/i);
  assert(idle(down.Beacon),'Watch did not switch back to ship controls');
  assert.equal(down.Beacon.berth,board.Beacon.berth);
  assert.deepEqual(stock(down.Beacon),stock(restocked),'Repel spent ship ammunition');
  const pictures = Object.values(f).flatMap(pair=>[pair.Beacon?.shot,pair.Rook?.shot]).filter(Boolean);
  assert(pictures.length>=8,'Missing visual evidence');
  for(const shot of pictures) {
    assert.equal(basename(shot),shot);
    const jpg=readFileSync(join(folder,shot));
    assert.equal(jpg.readUInt16BE(),0xffd8);assert.equal(jpg.readUInt16BE(jpg.length-2),0xffd9);
  }
  const issues=[];
  if (/F\s+mark/i.test(board.Beacon.guide)) issues.push('Boarded watch still advertises F mark while F shoots the boarder.');
  const {markPixels,boardOverlap,sidearmOverlap}=run.sights;
  if (markPixels>80 && boardOverlap>0.90 && sidearmOverlap>0.90 && mark.dist===board.Beacon.dist && mark.sector===board.Beacon.sector)
    issues.push('Ship-sight label persists during Repel Boarder and the sidearm hit; compare mark, board and sidearm images.');
  const interceptRow = cold.rows.find(r=>r[0]==='flare')?.[1] || '';
  const rearmText = [cold.guide,cold.readiness,cold.toast,cold.alarm,interceptRow].join(' ');
  if (/^ready/i.test(cold.readiness) && !/cool|rearm|charg(?:ing|es in)|wait|ready in|\d+(?:\.\d+)?\s*s\b/i.test(rearmText))
    issues.push('No separate flare cooldown indication on the lookout or Intercept row; L rejected with stock remaining.');
  if (deployments[3].toast && deployments[3].toast===run.rearm.at(-2).toast && /lookout|countermeasures|cooldown|rearm/i.test(deployments[3].toast))
    issues.push('Previous rejection toast remains after a fresh field deploys and consumes a charge.');
  if (/\b1 flares\b/i.test(repeat.readiness)) issues.push('Single remaining charge displayed as 1 FLARES.');
  return {mechanics:'pass',rearmRejectedMs:run.rearm.at(-2).elapsed,rearmAcceptedMs:run.rearm.at(-1).elapsed,pictures:pictures.length,issues};
}
if(process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  const directory = resolve(process.argv[2]);
  const run = JSON.parse(readFileSync(join(directory,'screen.json'),'utf8'));
  const report = audit(run,directory);
  console.log(report);
  if (process.argv.includes('--strict') && report.issues.length) process.exitCode = 2;
}
