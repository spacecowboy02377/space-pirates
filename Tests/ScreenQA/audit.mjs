// Current K panel contract. Replay only the visible HUD, input timeline and saved screenshots.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {basename,join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {flares,hp,rounds,shipLabel} from '../Lookout/audit.mjs';
import {target} from '../Lookout/player.mjs';

const stock=h=>[rounds(h),flares(h)];
const row=(h,key,re)=>h.rows.some(([id,label])=>id===key && re.test(label));
const field=/Interception field.*3\.6 s/i;
const idle=h=>/point defen[cs]e/i.test(h.primary) && /mark target/i.test(h.secondary);
const recharge=h=>Number(h.rows.find(([,s])=>/intercept recharging/i.test(s))?.[1].match(/(\d+)\s*s\b/i)?.[1]);

export function auditStage(run,folder) {
  assert.deepEqual(run.errors,[]);
  if(run.source.candidate==='Focused')assert.equal(target(run.source.url).url,run.source.url);
  else assert.equal(run.source.candidate,'Stage-H');
  assert.deepEqual(Object.keys(run.players).sort(),['Beacon','Rook']);
  for(const p of Object.values(run.players)) {
    assert.match(p.sound,/sound off/i);assert.match(p.quality,/lean/i);
  }
  const f=run.frames,issues=[];
  const input=(from,to,who,control)=>assert(run.events.some(([ms,name,key])=>
    name===who && key===control && ms>=f[from].ms && ms<=f[to].ms),`No ${who} ${control}: ${from} → ${to}`);
  const helm=f.helm.Beacon,take=f.take.Beacon,options=f.options.Beacon;
  assert.match(helm.radio,/1 link/i);assert.match(helm.berth,/captain.*helm/i);
  assert.match(helm.toast,/watch|lookout/i);assert.deepEqual(stock(helm),[70,6]);
  assert.equal(helm.target,shipLabel(run,f.helm.Rook));assert.equal(f.helm.Rook.target,shipLabel(run,helm));
  assert.match(take.berth,/helm/i);assert(row(take,'look',/take lookout/i));
  assert(!row(take,'flare',/./),'Flare offered away from a lookout');
  input('take','options','Beacon','click Take lookout');
  assert.match(options.berth,/watch|lookout/i);assert.deepEqual(stock(options),[70,6]);
  assert(row(options,'flare',/intercept\s*\/\s*L\b.*6 left/i),'No actual L button after taking watch');
  if(/chart/i.test(options.secondary)) {
    assert(f.chart && row(options,'tab:1',/chart.*F\b/i),'Missing Chart fallback before spotting');
    input('options','chart','Beacon','f');
    assert.match(f.chart.Beacon.sheet,/chart/i);
    assert.doesNotMatch(f.chart.Beacon.log,/marked/i);
    if(/F\s+mark/i.test(options.guide))issues.push('F opens Chart during join grace, but the lookout guide says F mark.');
  }
  const ready=f.spotReady.Beacon,mark=f.mark.Beacon;
  assert(idle(ready) && row(ready,'spot',/mark target\s*F\b/i),'K must offer F Mark target when eligible');
  assert.doesNotMatch(ready.log,/marked/i);
  input('spotReady','mark','Beacon','f');
  assert.equal(mark.target,shipLabel(run,f.mark.Rook));assert.equal(mark.berth,options.berth);
  assert.match(mark.log,/Secondhand Ghost marked.*lead assist/i);assert.deepEqual(stock(mark),[70,6]);
  input('mark','point','Beacon','Space');
  assert.match(f.point.Beacon.log,/Secondhand Ghost.*hull hit/i);assert.deepEqual(stock(f.point.Beacon),[69,6]);
  assert.match(f.point.Beacon.detail,/91% hull/i);assert.equal(f.point.Rook.hull,91);

  input('point','armed','Beacon','l');
  const deflected=f.intercept,control=f.control,cold=f.cooldown.Beacon;
  assert.equal(flares(f.armed.Beacon),5);assert.match(f.armed.Beacon.log,field);
  assert.doesNotMatch(f.armed.Rook.log,/shot deflected/i);
  input('active','intercept','Rook','Space');
  assert.match(deflected.Rook.log,/shot deflected/i);assert.equal(deflected.Beacon.hull,100);
  assert.match(deflected.Rook.detail,/100% hull/i);assert.match(deflected.Rook.primary,/cannon/i);
  assert.deepEqual([f.armed,deflected,control].map(p=>rounds(p.Rook)),[70,69,68]);
  input('expired','cooldown','Beacon','l');
  assert.equal(flares(cold),5);assert(recharge(cold)>0,'Missing K recharge timer');
  assert(!row(cold,'flare',/./),'Cooling flare is still clickable');
  input('cooldown','control','Rook','Space');
  for(const key of ['berth','dist','target','sector','primary'])assert.equal(control.Rook[key],deflected.Rook[key],key);
  assert.match(control.Rook.log,/Keelwing.*hull hit/i);assert.match(control.Rook.detail,/76% hull/i);
  assert.equal(control.Beacon.hull,76);assert.match(control.Beacon.log,/hull breached/i);
  const t=run.times;
  assert(t.firstShot>0 && t.firstShot<3600 && t.retry>3600 && t.control>t.retry && t.second>t.control);
  const armedAgain=f.rearmed.Beacon;
  assert(row(armedAgain,'flare',/intercept\s*\/\s*L\b.*5 left/i));assert.equal(flares(armedAgain),5);
  input('rearmed','second','Beacon','click flare');
  assert.equal(flares(f.second.Beacon),4);assert.match(f.second.Beacon.log,field);
  assert.equal(recharge(f.second.Beacon),6,'Click must restart the six-second K countdown');
  assert(recharge(f.second.Beacon)>recharge(cold),'K countdown did not reset');
  const probes=run.rearm;
  assert(probes.length>1 && probes.slice(0,-1).every(p=>p.stock===4));
  const last=probes.at(-1),rejected=probes.at(-2);
  const clicked=run.events.find(([,who,key])=>who==='Beacon' && key==='click flare')[0];
  const keys=run.events.filter(([ms,who,key])=>ms>clicked && ms<f.third.ms && who==='Beacon' && key==='l');
  assert.deepEqual(probes.map(p=>p.elapsed),keys.map(([ms])=>ms-clicked),'Rearm samples must follow real L presses');
  assert(last.elapsed>rejected.elapsed && last.stock===3);assert.doesNotMatch(rejected.log,field);
  // The click precedes host receipt and HUD repaint. Check the advertised
  // interval against the probe bracket without pretending to know a tick.
  assert(rejected.elapsed<6500 && last.elapsed>5500 && last.elapsed<7500,'Rearm inconsistent with 6 s countdown');
  assert.match(last.log,field);assert.equal(flares(f.third.Beacon),3);
  if(rejected.toast && rejected.toast===last.toast && /lookout|countermeasures|rearm/i.test(last.toast))
    issues.push('Previous L rejection remains visible after a fresh field deploys.');

  assert.match(f.lance.Rook.primary,/storm lance/i);assert.match(f.lance.Rook.sector,/ion drive/i);
  assert.match(f.lance.Rook.detail,/under sail/i);assert.equal(f.lance.Rook.target,shipLabel(run,helm));
  input('lance','board','Rook','Space');input('lance','board','Rook','b');
  const board=f.board;
  assert.match(board.Rook.berth,/boarding/i);assert.match(board.Rook.detail,/disabled/i);
  assert.match(board.Rook.log,/Rook boarded Keelwing/i);assert.match(board.Beacon.alarm,/hostile aboard/i);
  assert.equal(board.Beacon.berth,options.berth);
  assert(parseFloat(board.Rook.dist)>0 && parseFloat(board.Rook.dist)<64,'Outside boarding range');
  assert(row(f.lance.Beacon,'spot',/mark target/i),'No pre-boarding K mark control');
  assert.match(board.Beacon.primary,/repel boarder/i);assert.match(board.Beacon.secondary,/sidearm/i);
  assert(!row(board.Beacon,'spot',/./),'K offers ship spotting while fighting a boarder');
  assert(row(board.Beacon,'primary',/repel boarder.*space/i),'K must show the Space boarder action');
  assert(row(board.Beacon,'sidearm',/sidearm.*\bF\b/i),'K must show the F sidearm action');
  input('board','sidearm','Beacon','f');input('sidearm','repel','Beacon','Space');
  for(const [label,expected] of [['board',240],['sidearm',191],['repel',141]]) {
    const {Beacon:a,Rook:b}=f[label];
    assert.equal(a.berth,options.berth);assert.equal(b.hull,board.Rook.hull);
    assert.equal(hp(b),expected);assert.match(a.readiness,new RegExp(`Rook\\s*/\\s*${expected} HP`,'i'));
    if(label!=='board')assert.match(a.log,/Beacon hit Rook/i);
  }
  assert.equal(hp(f.down.Rook),0);assert.match(f.down.Rook.alarm,/medbay/i);
  assert.doesNotMatch(f.down.Beacon.alarm,/hostile aboard/i);assert(idle(f.down.Beacon));
  assert.equal(f.down.Beacon.berth,options.berth);assert.deepEqual(stock(f.down.Beacon),stock(f.third.Beacon));
  if(/F\s+mark/i.test(board.Beacon.guide))issues.push('Boarded watch still advertises F mark while F fires the sidearm.');
  const {markPixels,boardOverlap,sidearmOverlap}=run.sights;
  if(markPixels>80 && boardOverlap>.9 && sidearmOverlap>.9 && mark.dist===board.Beacon.dist && mark.sector===board.Beacon.sector)
    issues.push('Ship sight caption persists during Repel Boarder and the sidearm hit.');
  const pictures=Object.values(f).flatMap(p=>[p.Beacon?.shot,p.Rook?.shot]).filter(Boolean);
  for(const name of ['take','options','spotReady','mark','cooldown','rearmed','third','board','sidearm','repel'])
    assert.equal(f[name].Beacon.shot,name+'-Beacon.jpg');
  for(const name of pictures) {
    assert.equal(basename(name),name);
    const jpg=readFileSync(join(folder,name));
    assert.equal(jpg.readUInt16BE(),0xffd8);assert.equal(jpg.readUInt16BE(jpg.length-2),0xffd9);
  }
  const markDurationLabel=ready.rows.find(([,text])=>/mark.*\d+\s*s\b/i.test(text))?.[1] ?? null;
  if(run.source.candidate==='Focused')assert.match(markDurationLabel || '',/mark.*14\s*s\b/i,'Missing 14 s mark duration');
  return {mechanics:'pass',markDurationLabel,rearmRejectedMs:rejected.elapsed,rearmAcceptedMs:last.elapsed,pictures:pictures.length,issues};
}
if(process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  const folder=resolve(process.argv[2]);
  const run=JSON.parse(readFileSync(join(folder,'screen.json'),'utf8'));
  if(run.source.candidate==='Stage-H' || run.source.exe)assert(run.stopped,'Owned QA player did not stop');
  const report=auditStage(run,folder);
  console.log(report);
  if(process.argv.includes('--strict') && report.issues.length)process.exitCode=2;
}
