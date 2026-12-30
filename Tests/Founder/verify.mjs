// Offline replay of visible HUD checkpoints + events received by each real Flight page.
import assert from 'node:assert/strict';
import {existsSync, readdirSync, readFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';

export const root=fileURLToPath(new URL('../../Evidence/Founder/',import.meta.url));
export const crews=['host','rival'];
export const stageJ={
  'SolarCutthroats.exe':'c717b84df5be8d245b96c8cad14affe1019aa057b707de31a3870b93aebceee4',
  'SolarCutthroats.dll':'798eb5756d0056e21b3f02beaca6fb25c48702611a0ee880781905a9fe243b73',
  'Flight/flight.js':'33d97b13bc37c7a38b56fc8e379222f943145caa58f90126da0982c22cf38878',
  'Flight/index.html':'4ac64bdc11b2fd20f8cb6f7e057d311f769482eeb13da6afc0c00568f4011671',
  'Flight/style.css':'b847f8e8e50bf6919418d49d9eb820b4a36da3904f35937f774d2f731f743b09'
};
const at=(run,tag,who)=>{
  const v=run.views[tag]?.[who];
  assert(v,`Missing ${tag} / ${who}`);
  assert.match(v.health,/240 HP/i,`${tag}: captain must remain alive`);
  return v;
};
const id=v=>Number(v.ownCode.match(/#(\d+)/)[1]);
function score(h,shots,robots,claims,lost) {
  assert.match(h.sheet,/Voyage log/i);
  for(const line of [`Shots ${shots} · Robots ${robots}`,`Crew claims ${claims} · Salvage ${claims}`,
    `Ships lost ${lost} · Times down 0`,'Boardings 0 · Takedowns 0','Crew: Captures 0 · Bounties 0'])
    assert(h.choices.toLowerCase().includes(line.toLowerCase()),`Missing ${line} in ${h.choices}`);
}
function one(list,pattern,ship){
  const found=list.filter(e=>e.ship===ship&&pattern.test(e.text));
  assert.equal(found.length,1,`Expected exactly one ${pattern} on #${ship}`);
  return found[0];
}
function loss(run,tag,loser,winner,title,signal,kind,reward,credits=250){
  const death=at(run,tag+'-loss',loser),luck=at(run,tag+'-loss',winner);
  assert.match(death.loss,title);assert.match(death.rescue,/Rescue in [1-5] s/i);assert.equal(death.disabled,true);
  assert(!luck.loss);assert(luck.log.includes('Salvaged '+death.ownName));
  assert.equal(luck.wallet.toLowerCase(),`250 cr · ${reward} hold`);
  assert.equal(death.wallet.toLowerCase(),`${credits} cr · 0 hold`);
  const ready=at(run,tag+'-ready',loser),back=at(run,tag+'-back',loser);
  assert.equal(ready.disabled,false);assert.match(ready.rescue,/^Relaunch$/i);
  assert(Math.abs(ready.ms-death.ms-5000)<700,`Rescue gate ${ready.ms-death.ms} ms`);
  assert(!back.loss);assert.match(back.log,/relaunched · 12 s grace|relaunched • 12 s grace/i);
  assert.deepEqual([back.hull,back.air,back.kPa],[100,100,100]);
  assert.match(back.berth,/Captain.*Helm/i);assert.notEqual(id(back),id(death));assert.equal(back.ownName,death.ownName);
  assert.equal(id(at(run,tag+'-back',winner)),id(luck));
  assert.equal(at(run,tag+'-back',winner).wallet,luck.wallet);
  const views=crews.map(who=>{
    const events=run.trace[who].events;
    const event=one(events,signal,id(death));assert.equal(event.kind,kind);
    const salvage=events.filter(e=>e.ship===id(luck)&&e.frame===event.frame&&e.text==='Salvaged '+death.ownName);
    assert.equal(salvage.length,1,'Salvage must be simultaneous and unique');
    const launch=one(events,/relaunched/,id(back));assert(launch.frame-event.frame>=149,'Early relaunch');
    return event.frame;
  });
  assert.equal(views[0],views[1],'Host and peer must agree on loss frame');
  const winnerHistory=run.trace[winner].samples.filter(s=>s.ship===id(luck));
  const before=winnerHistory.findLast(s=>s.frame<views[0]),after=winnerHistory.find(s=>s.frame>=views[0]);
  assert(before&&after&&before.cargo===0);assert.equal(after.claims,before.claims+1);
  assert.equal(after.cargo,reward);assert.equal(after.mode,0);
  const samples=run.trace[loser].samples;
  const wreck=samples.find(s=>s.ship===id(death)&&s.mode===(kind==='explosion'?3:4));
  const fresh=samples.find(s=>s.ship===id(back));
  assert(wreck&&fresh&&fresh.mode===0&&fresh.grace>10&&fresh.grace<=12);
  assert.deepEqual([wreck.hull,Math.ceil(wreck.air),Math.ceil(wreck.pressure)],[death.hull,death.air,death.kPa]);
  assert.deepEqual([wreck.holes,fresh.holes,wreck.cargo,fresh.cargo],[[],[],0,0]);
  assert.equal(wreck.claims,fresh.claims);assert.equal(wreck.crew.length,3);assert.deepEqual(wreck.crew,fresh.crew);
  assert.equal(back.wallet,death.wallet);assert.match(back.readiness,/70 rounds/i);
  return {frame:views[0],hull:death.hull,air:death.air,kPa:death.kPa,hold:reward,oldId:id(death),newId:id(back),gateMs:ready.ms-death.ms};
}
export function split(run){
  assert.deepEqual(run.hashes,stageJ,'Use the frozen Stage-J files');
  assert.equal(run.origin,'http://127.0.0.1:39454');
  assert.deepEqual(run.args,['--no-browser','--port','39454','--saves',run.saves]);
  for(const who of crews){
    const settings=run.settings[who];assert.match(settings.sound,/sound off/i);assert.match(settings.quality,/lean/i);
    assert.equal(settings.crew,'3 / 12');assert(!run.inputs.some(e=>/^v$/i.test(e.key||e.down||'')));
  }
  const host=at(run,'start','host'),rival=at(run,'start','rival');
  assert.notEqual(id(host),id(rival));assert.match(host.radio,/1 LINK/i);
  for(const h of [host,rival]){
    assert.deepEqual([h.hull,h.air,h.kPa],[100,100,100]);assert.match(h.berth,/Captain.*Helm/i);
    assert.match(h.wallet,/^250 cr · 0 hold$/i);assert.match(h.choices,/repair watch\s*standby/i);
  }
  for(const [i,hull] of [76,52,28,4].entries()){
    const tag=`split-hit${i+1}`,v=at(run,tag,'rival'),g=at(run,tag,'host');
    assert.equal(v.hull,hull);assert(v.air>0&&v.kPa>0&&!v.loss);
    assert.equal(g.target,rival.ownName);assert.match(g.detail,new RegExp(`\\b${hull}% hull`,'i'));
    assert.match(g.log,/Hull hit/i);assert.match(g.readiness,new RegExp(`${69-i} rounds`,'i'));
  }
  assert.match(at(run,'split-hit4','rival').alarm,/Disabled/i);
  assert.match(at(run,'split-hit4','host').detail,/Disabled/i);
  assert.match(at(run,'split-robot','rival').meter,/hands free/i);
  const sealed=at(run,'split-sealed','rival'),recovered=at(run,'split-recovered','rival');
  assert.match(sealed.log,/Hull sealed.*outer skin exposed/i);assert(sealed.kPa<100&&sealed.air<100);
  assert.deepEqual([recovered.hull,recovered.air,recovered.kPa],[76,sealed.air,100]);
  assert.match(recovered.choices,/Hull.*24.*Outer skin/i);
  const out=loss(run,'split','rival','host',/Hull split/i,/split apart/,'explosion',Math.floor(105/4));
  assert.equal(out.hull,0);assert(out.air>0&&out.kPa>0);
  const hits=run.trace.host.events.filter(e=>e.ship===id(host)&&e.frame<=out.frame&&/Hull hit/.test(e.text));
  assert.equal(hits.length,5);assert.equal(hits.at(-1).frame,out.frame);
  assert.equal(run.inputs.filter(k=>k.who==='host'&&k.key==='Space'&&k.ms<at(run,'split-loss','host').ms).length,5);
  score(at(run,'split-log','host'),5,0,1,0);score(at(run,'split-log','rival'),0,1,0,1);
  assert.match(at(run,'split-log','rival').choices,/Hull split: patch the outer skin/i);
  return out;
}
export function air(run){
  const breached=at(run,'air-hit','host'),gun=at(run,'air-hit','rival');
  assert.equal(breached.hull,76);assert.match(breached.alarm,/1 air leak.*R to repair/i);
  assert.match(gun.log,/Hull hit/i);assert.match(gun.readiness,/69 rounds/i);
  assert.match(breached.wallet,/^250 cr · 26 hold$/i);
  const wound=at(run,'air-hole','host');assert.match(wound.choices,/standby.*Hull.*24.*air leak/i);
  const zero=at(run,'air-zero','host');
  assert.equal(zero.kPa,0);assert(zero.air>=45&&zero.air<=47);assert.equal(zero.hull,76);assert(!zero.loss);
  const late=at(run,'air-late','host');assert.equal(late.kPa,0);assert(late.air>0&&!late.loss);assert.match(late.advice,/too late/i);
  const edge=at(run,'air-edge','host');assert.deepEqual([edge.hull,edge.air,edge.kPa],[76,1,0]);assert(!edge.loss);
  const event=loss(run,'air','host','rival',/Air exhausted/i,/ran out of air/,'alarm',Math.floor((105+26)/4));
  assert.deepEqual([event.hull,event.air,event.kPa],[76,0,0]);
  const breach=one(run.trace.host.events,/Hull breached/,id(breached));
  assert.equal(one(run.trace.rival.events,/Hull breached/,id(breached)).frame,breach.frame);
  const ticks=event.frame-breach.frame+1; // Ballistics precedes LifeSupport: hit frame also drains gas.
  assert.equal(ticks,3615,'Wrong leak lifetime in 30 Hz steps');
  const active=run.trace.host.samples.filter(s=>s.ship===id(breached)&&s.frame>=breach.frame&&s.frame<event.frame);
  assert(active.length>=118,'Incomplete leak trace');
  const hole=active[0].holes[0];assert(hole&&hole.open&&hole.zone===1&&hole.loss===24&&hole.done===0&&hole.worker===0);
  for(const [i,s] of active.entries()){
    assert.equal(s.hull,76);assert.equal(s.mode,0);assert.equal(s.manual,true);assert.equal(s.leaks,1);
    assert.equal(s.cargo,26);assert.deepEqual(s.holes,[hole]);assert(s.air>0);
    const age=(s.frame-breach.frame+1)/30;
    assert(Math.abs(s.air-(100-.83*age))<.02,'Reserve did not drain at 0.83 percentage points/s');
    assert(Math.abs(s.pressure-Math.max(0,100-1.55*age))<.02,'Cabin did not drain at 1.55 kPa/s');
    if(i)assert(s.air<active[i-1].air&&s.pressure<=active[i-1].pressure);
  }
  const vacuum=active.find(s=>s.pressure===0);assert(vacuum&&vacuum.frame-breach.frame>=1935&&vacuum.frame-breach.frame<=1940);
  assert(active.at(-1).air<.15,'No positive reserve sample close to loss');
  assert.equal(run.inputs.filter(k=>k.who==='rival'&&k.key==='Space'&&k.ms<at(run,'air-loss','rival').ms).length,1);
  score(at(run,'air-log','host'),5,0,1,1);score(at(run,'air-log','rival'),1,1,1,1);
  assert.match(at(run,'air-log','host').choices,/Air lost: seal leaks, then dock/i);
  assert.match(at(run,'air-log','rival').choices,/Hull split: patch the outer skin/i);
  return {...event,breachFrame:breach.frame,ticks,firstVacuumFrame:vacuum.frame,airAtVacuum:vacuum.air,
    vacuumSeconds:(event.frame-vacuum.frame)/30,lastAir:active.at(-1).air,unattendedSamples:active.length};
}
function cashout(run,tag,wallets,payments){
  for(const [i,who] of crews.entries()){
    const dock=at(run,tag+'-dock',who),cast=at(run,tag+'-cast',who);
    assert.match(dock.alarm,/serviced/i);assert(dock.log.includes(`+${payments[i]} cr`));
    assert.equal(dock.wallet.toLowerCase(),`${wallets[i]} cr · 0 hold`);
    assert.match(cast.log,/Clear of Anchorage/i);assert(!cast.alarm);assert.equal(cast.wallet,dock.wallet);
    assert.equal(id(dock),id(cast));assert.match(cast.berth,/Captain.*Helm/i);
  }
}
export function payment(run){
  cashout(run,'first',[250,282],[0,32]);
  for(const who of crews){
    const receipt=at(run,'first-receipt',who);
    assert.match(receipt.choices,who==='host'?/Deliveries 0 · Pay 0 cr/i:/Deliveries 1 · Pay 32 cr/i);
    if(who==='rival')assert.match(receipt.choices,/Your share 32 · Contract 0 cr/i);
  }
}
// Repeat on the peer after a successful patch, so the case is not limited to a fresh, single breach.
export function remaining(run){
  const pair=at(run,'last-two','rival'),sole=at(run,'last-one','rival');
  assert.match(pair.alarm,/2 air leaks/i);assert.match(sole.alarm,/1 air leak.*R to repair/i);
  assert.equal(pair.hull,52);assert.equal(sole.hull,52);assert(sole.air<pair.air&&sole.kPa<pair.kPa);
  assert.match(sole.choices,/Hull.*24.*Air leak.*Hull.*24.*Outer skin/i);
  assert.match(sole.log,/Hull sealed/i);assert.equal(sole.ownCode,pair.ownCode);
  const event=loss(run,'last','rival','host',/Air exhausted/i,/ran out of air/,'alarm',26,282);
  assert.deepEqual([event.hull,event.air,event.kPa],[52,0,0]);
  const {samples,events}=run.trace.rival;
  const onShip=events.filter(e=>e.ship===id(pair));
  const breaches=onShip.filter(e=>e.kind==='breach');assert.equal(breaches.length,2);
  const seal=one(onShip,/Hull sealed/,id(pair)),robot=one(onShip,/Robot working/,id(pair)),place=one(onShip,/Deploying nanite/,id(pair));
  assert.equal(robot.frame-place.frame,90);assert.equal(seal.frame-robot.frame,450);
  const two=samples.find(s=>s.ship===id(pair)&&s.leaks===2);
  const remaining=samples.filter(s=>s.ship===id(pair)&&s.frame>=seal.frame&&s.frame<event.frame);
  const first=remaining[0],open=first.holes.filter(b=>b.open);
  assert.equal(open.length,1);assert.equal(first.holes.length,2);
  assert.deepEqual(first.holes.map(b=>b.id),two.holes.map(b=>b.id));
  assert(open[0].worker===0&&open[0].done===0);assert(remaining.length>60);
  for(const s of remaining){
    assert.equal(s.mode,0);assert.equal(s.leaks,1);assert.equal(s.hull,52);assert(s.air>0&&s.manual);
    assert.deepEqual(s.holes,first.holes);
    const seconds=(s.frame-first.frame)/30;
    assert(Math.abs(first.air-.83*seconds-s.air)<.02);
    assert(Math.abs(Math.max(0,first.pressure-1.55*seconds)-s.pressure)<.02);
  }
  // Air drains before the robot completes. Two-leak frames spend two charges, including the seal tick.
  const leakTicks=event.frame-breaches[0].frame+1+seal.frame-breaches[1].frame+1;
  assert.equal(leakTicks,3615,'Incorrect combined leak exposure');
  score(at(run,'last-log','host'),7,0,2,1);score(at(run,'last-log','rival'),1,2,1,2);
  assert.match(at(run,'last-log','rival').choices,/Air lost: seal leaks, then dock/i);
  cashout(run,'final',[276,282],[26,0]);
  for(const [i,who] of crews.entries()){
    const receipt=at(run,'final-receipt',who);assert(receipt.choices.includes(`Deliveries 1 · Pay ${[26,32][i]} cr`));
    const moving=at(run,'underway',who);assert.match(moving.berth,/Captain.*Helm/i);
    assert.equal(id(moving),id(receipt));assert.match(moving.radio,who==='host'?/1 LINK/i:/HOLD TO TALK/i);
    assert(Number(moving.speeds.match(/([\d.]+) m\/s/i)?.[1])>=2,'Helm not moving after relaunch');
  }
  return {...event,leakTicks,breachFrames:breaches.map(e=>e.frame),sealFrame:seal.frame,lastHoleTicks:event.frame-seal.frame};
}
// Observations, not requirements: don't bake the current HUD defects into the success criteria.
export function hudWarnings(run){
  const warnings=[];
  const edge=at(run,'air-edge','host'),sealed=at(run,'split-recovered','rival');
  if(/too late/i.test(edge.advice)&&/R to repair/i.test(edge.alarm))warnings.push(`air-edge-host: ${edge.alarm} vs ${edge.advice}`);
  const reserve=sealed.choices.match(/Reserve (\d+)%/i);
  if(reserve&&+reserve[1]!==sealed.air)warnings.push(`split-recovered-rival: gauge ${sealed.air}% vs H ${reserve[1]}%`);
  const pair=at(run,'last-two','rival'),recommended=pair.advice.match(/\((\d+)\/2\)/);
  const work=run.trace.rival.samples.find(s=>s.ship===id(pair)&&s.leaks===2&&s.holes.some(b=>b.worker===s.player));
  if(work&&recommended){
    const slot=work.holes.findIndex(b=>b.worker===work.player);
    if(slot+1!==+recommended[1])warnings.push(`last-two-rival: advice ${recommended[0]} but R starts ${slot+1}/2 (#${work.holes[slot].id}) at frame ${work.frame}`);
  }
  return warnings;
}
export function verify(run,folder){
  const result={split:split(run),air:air(run)};payment(run);
  result.last=remaining(run);
  assert.deepEqual(run.errors,[]);assert.equal(run.closed,true);assert.equal(run.menus,true);
  assert.deepEqual(readdirSync(join(folder,'saves')),[]);
  for(const file of run.photos){
    assert(/^[\w-]+\.png$/.test(file));const image=readFileSync(join(folder,file));
    assert.equal(image.toString('ascii',1,4),'PNG');
    assert.deepEqual([image.readUInt32BE(16),image.readUInt32BE(20)],[run.viewport.width,run.viewport.height]);
  }
  return {...result,photos:run.photos.length,hudWarnings:hudWarnings(run)};
}
if(process.argv[1]&&pathToFileURL(process.argv[1]).href===import.meta.url){
  const name=process.argv[2]||(existsSync(root)&&readdirSync(root).filter(f=>f.startsWith('run-')).sort().at(-1));
  assert(name&&/^run-[\w-]+$/.test(name),'Missing private Stage-J two-crew Flight proof');
  const dir=join(root,name),run=JSON.parse(readFileSync(join(dir,'match.json'),'utf8'));
  const result=verify(run,dir);assert.equal(run.result,'PASS');console.log('PASS',name,result);
}
