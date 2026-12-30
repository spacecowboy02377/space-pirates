// Replay the assertions against an archived run without starting Flight or Chrome.
import assert from 'node:assert/strict';
import {readFileSync, readdirSync} from 'node:fs';
import {join, normalize} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';

export const root = fileURLToPath(new URL('../../Evidence/RejoinFlow/', import.meta.url));
export const origin = 'http://127.0.0.1:39456';
export const frozen = {
  'SolarCutthroats.exe': 'c717b84df5be8d245b96c8cad14affe1019aa057b707de31a3870b93aebceee4',
  'SolarCutthroats.dll': '798eb5756d0056e21b3f02beaca6fb25c48702611a0ee880781905a9fe243b73',
  'Flight/flight.js': '33d97b13bc37c7a38b56fc8e379222f943145caa58f90126da0982c22cf38878',
  'Flight/index.html': '4ac64bdc11b2fd20f8cb6f7e057d311f769482eeb13da6afc0c00568f4011671'
};
export const ledger = dir => JSON.parse(readFileSync(join(dir,'Captain-24.json'),'utf8').replace(/^\uFEFF/,''));
const bank = {credits:165, kit:1, blade:0, gun:0, contract:1, design:24, plates:0, rig:0, level:0, crawl:false};
const count = (text, pattern) => (text.match(pattern) || []).length;

function checkCard(card) {
  assert(card.menu && !card.game && !card.loading && !card.pause && card.disabled, 'dead bridge must disable Set sail');
  assert.equal(card.note.toLowerCase(),'local flight deck disconnected.');
  assert.equal(card.buttons,1); assert(card.hittable); assert.equal(card.focus,'note');
  assert.match(card.reload,/^reload flight deck$/i);
  assert.match(card.tip,/if flight has closed, run play\.cmd again/i);
  assert.match(card.info,/choose hull 24 after reloading.+last successful port save.+credits, equipment and any accepted contract, not cargo, contract progress or position/i);
  assert.doesNotMatch(card.info,/private|rejoin/i);
}

function checkLink(link, click) {
  assert.equal(link.url,'ws://127.0.0.1:39456/flight');
  assert(link.open < click && click <= link.sent[0]?.at && link.close > link.sent.at(-1).at, 'socket chronology');
  // Set sail prepares the renderer before sending start; empty heartbeats during preparation are normal.
  assert(link.idle.some(s=>s.at<click) && link.idle.every(s=>s.empty && s.at<=link.first.at), 'expected only menu heartbeats until the first playable frame');
  assert.equal(link.sent.filter(m=>m.op==='start').length,1,'unexpected automatic or duplicate start');
  const start=link.sent[0];
  assert.equal(start.op,'start'); assert.equal(start.mode,'solo'); assert.equal(start.design,24);
  assert.equal(start.name,'Harrier'); assert.equal(start.raid,false); assert.equal(start.crew,5);
  assert.equal(link.first.online,false); assert.equal(link.first.name,'Harrier');
  assert(link.first.at >= start.at && link.first.room===1 && !link.first.paused);
}

export function verify(run, dir) {
  const {players,links,actions:a,shots:s}=run;
  assert.deepEqual(run.errors,[]); assert(run.browserClosed);
  assert.deepEqual(run.hashes,frozen);
  assert.equal(normalize(run.saves),normalize(dir));
  assert.equal(players.length,2); assert.equal(links.length,2);
  const [first,next]=players, [old,live]=links;
  for(const p of players){
    assert.equal(p.banner,'SOLAR CUTTHROATS   /   '+origin);
    assert.deepEqual(p.args,['--no-browser','--port','39456','--saves',run.saves]);
    assert(p.pid>0 && p.ready<p.kill && p.kill<=p.exit && p.signal==='SIGKILL','expected our live child to be terminated');
  }
  assert.notEqual(first.pid,next.pid); assert(first.exit<next.ready);
  checkLink(old,a.launch); checkLink(live,a.relaunch);
  assert(first.ready<=old.open && a.hold<first.kill && first.kill<=old.close && old.close<=s.lost.at);
  assert(s.lost.at<next.ready && next.ready+1000<=s.waiting.at && s.waiting.at<=a.reload && a.reload<=live.open);
  const waiting=live.idle.filter(f=>f.at<a.relaunch);
  assert(waiting.length>=2 && waiting.at(-1).at-waiting[0].at>=900,'no full idle heartbeat before relaunch');
  assert.deepEqual(run.served.map(r=>r.sha256),[frozen['Flight/flight.js'],frozen['Flight/flight.js']]);
  assert(run.transport.every(e=>!e.url || e.at>=a.early && e.url===origin+'/' && /ERR_CONNECTION_REFUSED/.test(e.error)),'unexpected HTTP failure');
  for(const file of [...Object.values(s).map(shot=>shot.file),'early.png']){
    assert(/^[\w-]+\.png$/.test(file));
    const png=readFileSync(join(dir,'proof',file));
    assert.equal(png.toString('ascii',1,4),'PNG');
    assert.deepEqual([png.readUInt32BE(16),png.readUInt32BE(20)],[run.viewport.width,run.viewport.height]);
  }
  for(const shot of Object.values(s)){
    assert.deepEqual(shot.history,s.initial.history,`duplicate or changed navigation: ${shot.file}`);
    assert.equal(shot.url,origin+'/');
  }
  assert.equal(s.initial.history.entries.filter(u=>u===origin+'/').length,1);
  assert.equal(s.initial.navigation,'navigate'); assert.equal(s.waiting.navigation,'navigate');
  assert.equal(s.menu.navigation,'reload'); assert.equal(s.restored.navigation,'reload');
  for(const v of [s.initial,s.menu]){
    assert(v.menu && !v.disabled && !v.game && !v.loading && v.buttons===0);
    assert.equal(v.callsign,'Harrier'); assert.match(v.quality,/lean/i); assert.match(v.sound,/sound off/i);
    assert.equal(v.mode,'solo');
  }
  assert.equal(s.initial.design,'24'); assert.equal(s.initial.raid,'0'); assert.equal(s.initial.crew,'5 / 12');
  assert.equal(old.first.bank.credits,250); assert.equal(old.first.bank.kit,0); assert.equal(old.first.tankMax,30);
  assert.match(s.fitted.choices,/Pressure suit\s+1/i); assert.match(s.banked.choices,/Signed\s*•\s*Iron run/i);
  assert(s.banked.state.docked); assert.deepEqual(s.banked.state.bank,bank);
  for(const key of ['buy:4','quest:1'])assert.equal(old.sent.filter(m=>m.key===key).length,1);
  for(const saved of [run.atPort,run.afterCrash,run.afterReturn,ledger(dir)])assert.deepEqual(saved,bank);
  assert.deepEqual(readdirSync(dir).filter(n=>/\.tmp$|\.lock$|^Captain-(?!24\.)/.test(n)),[]);
  const held=old.sent.filter(m=>m.at>=a.hold && m.op==='move');
  assert(held.length>=2 && held.slice(-2).every(m=>m.x===1 && m.y===1 && m.z===1),'no sustained D/E/W');
  assert.equal(old.sent.at(-1).op,'move'); assert(!old.sent.some(m=>m.op==='stop'));
  assert.match(s.underway.berth,/captain.*helm/i); assert.match(s.underway.readiness,/[1-9]\d*% sail.*aim [1-9]/i);
  const lost=old.last;
  assert(lost.room===1 && !lost.docked && !lost.paused && lost.throttle>.08 && lost.pitch>0 && lost.yaw>0);
  assert.equal(lost.progress,1); assert.equal(lost.cargo,84); assert.notDeepEqual(lost.p,old.first.p);
  assert.match(s.underway.wallet,/84 hold/i); assert.match(s.underway.log,/Iron secured/i);
  checkCard(s.lost); checkCard(s.waiting); assert.equal(s.waiting.info,s.lost.info);
  assert.equal(live.sent[1].op,'move'); assert(live.sent[1].at<a.release);
  assert.deepEqual(live.sent.filter(m=>m.op==='press').map(m=>m.key),['tab:6','dock','tab:7','tab:8']);
  assert(live.sent.slice(1).every(m=>m.x===0 && m.y===0 && (m.op==='press'||m.op==='move'&&m.z===0)), 'trim or steering replayed');
  assert.deepEqual(live.neutral[0],live.first);
  assert(live.neutral.length>=10 && live.neutral.at(-1).frame-live.first.frame>=30,'observe more than two input leases');
  for(const f of live.neutral){
    assert(f.at<=a.release && f.room===1 && f.tab===0 && !f.paused && !f.online && !f.docked);
    assert.deepEqual(f.bank,bank); assert.equal(f.tankMax,35);
    assert.deepEqual(f.p,old.first.p); assert.deepEqual(f.f,old.first.f);
    assert.deepEqual([f.throttle,f.pitch,f.yaw,f.speed,f.nav,f.cargo,f.gold,f.progress],[0,0,0,0,0,0,0,0]);
  }
  assert.match(s.restored.berth,/captain.*helm/i); assert.match(s.restored.ownCode,/hull 24/i);
  assert.match(s.restored.wallet,/165 cr.*0 hold/i); assert.match(s.restored.suit,/35\.0 s/i);
  assert.match(s.restored.readiness,/\b0% sail/i); assert.doesNotMatch(s.restored.readiness,/aim/i);
  assert.equal(s.restored.log,''); assert.equal(s.restored.buttons,0);
  assert.equal(count(s.trade.choices,/Iron run\s*•\s*pending/gi),1);
  assert.match(s.redock.alarm,/Anchorage.*serviced/i); assert(s.redock.state.docked);
  assert.equal(count(s.redock.log,/repairs and supplies/gi),1); assert.doesNotMatch(s.redock.log,/fitted|signed|secured|paid/i);
  assert.match(s.log.choices,/Deliveries 0.*Pay 0 cr/i); assert.match(s.log.choices,/Contracts 0/i);
  assert.equal(count(s.log.choices,/Service 1\b/gi),1); assert.doesNotMatch(s.log.choices,/Mined|Last sale|Your share/i);
  checkCard(s.again); assert(next.kill<=live.close && live.close<=s.again.at && s.again.at<=a.early);
  assert.equal(s.selection.info,s.again.info); assert(s.selection.disabled && s.selection.hittable);
  assert.match(run.early.error,/ERR_CONNECTION_REFUSED/); assert.match(run.early.text,/ERR_CONNECTION_REFUSED/); assert.equal(run.early.buttons,0);
  assert.deepEqual(run.early.history,s.initial.history);
  return {pids:players.map(p=>p.pid),port:39456,bank,unbanked:lost.cargo,neutralTicks:live.neutral.at(-1).frame-live.first.frame,
    menuAfterReload:[s.menu.design,s.menu.raid,s.menu.crew],history:s.menu.history,early:run.early.error,images:Object.keys(s).length+1};
}

if(process.argv[1] && pathToFileURL(process.argv[1]).href===import.meta.url){
  const id=process.argv[2] || readdirSync(root).filter(n=>n.startsWith('run-')).sort().at(-1);
  assert(/^run-[\w-]+$/.test(id),'Expected an Evidence/RejoinFlow run ID');
  const dir=join(root,id), run=JSON.parse(readFileSync(join(dir,'proof','report.json'),'utf8'));
  const result=verify(run,dir); assert.equal(run.result,'PASS');
  console.log('PASS',id,result);
}
