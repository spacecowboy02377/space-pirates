// node Playtest/qa/bilge.mjs — visible UI only; no game hooks, packets, save edits or virtual time.
import assert from 'node:assert/strict';
import {chromium} from 'playwright-core';
import {setTimeout as delay} from 'node:timers/promises';
import {trial} from '../../Tests/Bilge/flight.mjs';

const key = async (p,k) => { await p.bringToFront(); await p.keyboard.press(k); };
const choice = (p,k) => p.locator(`#choices button[data-key="${k}"]`);
const cabin = /Lower deck/i, eva = /Keel EVA/i, helm = /Captain.*Helm/i;
const free = /Nanites.*hands free/i;
const fitted = /Keel crawlway\s*1\s*Fitted/i;
const wound = /Keel\s*−17\s*Air leak/i;
const seconds = (a,b) => (b.ms-a.ms)/1000;

// The tray and progress meter retain stale text when hidden. Read one visible HUD frame at a time.
async function hud(p) {
  return p.evaluate(() => {
    const text = q => {
      const e=document.querySelector(q);
      return e?.getClientRects().length ? e.innerText.trim().replace(/\s+/g,' ') : '';
    };
    const gauge = n => text(`#gauges .scale:nth-child(${n}) span`);
    const [,air,kPa]=gauge(2).match(/^(\d+)%\s*\/\s*(\d+) kPa$/i)||[];
    const meter=text('#meterText');
    return {ms:Math.round(performance.now()), ship:text('#ownName'), id:text('#ownCode'), berth:text('#berth'),
      hull:parseInt(gauge(1)), air:+air, kPa:+kPa, tank:parseFloat(text('#suit span')), hp:parseInt(text('#health span')),
      credits:parseInt(text('#wallet')), alarm:text('#alarm'), advice:text('#advice'), meter,
      progress:parseInt(meter.match(/\d+(?=%)/)?.[0]), log:text('#log'), toast:text('#toast'),
      sheet:text('#sheet'), panel:text('#choices'), repair:text('#choices button[data-key^="repair:"]'),
      watch:text('#choices [data-key="assist"]'), target:text('#target'), detail:text('#detail'),
      distance:parseInt(text('#dist')), pilot:text('#pilot'), primary:text('#primary'), sector:text('#sector'), readiness:text('#readiness'), radio:text('#radio')};
  });
}

await trial(chromium,async ({client,shot,report}) => {
  function record(label,s) {
    report.checkpoints.push({label,...s});
    console.log(label,`${s.berth} | ${s.hull}% hull | ${s.air}% air / ${s.kPa} kPa | ${s.tank}s suit | ${s.credits} cr`,s.advice,s.meter);
    return s;
  }
  async function until(p,label,condition,timeout=6000,check=()=>{}) {
    report.phase=label;
    const end=performance.now()+timeout;
    let s;
    do {
      s=await hud(p);
      assert(s.berth && [s.hull,s.kPa,s.air,s.tank,s.credits].every(Number.isFinite),`Lost HUD at ${label}: ${JSON.stringify(s)}`);
      check(s);
      if(condition(s)) return record(label,s);
      await delay(60);
    } while(performance.now()<end);
    assert.fail(`${label}: timed out; last HUD ${JSON.stringify(s)}`);
  }
  function timed(label,a,b,expected) {
    const actual=seconds(a,b), tolerance=0.6;
    report.timings.push({label,actual,expected,tolerance,unit:'s'});
    assert(Math.abs(actual-expected)<=tolerance,`${label}: ${actual} s, expected ${expected} ± ${tolerance} s`);
  }

  // Stationary rivals, no volley. Wait for an actual solution, not a fixed delay after protection.
  async function hit(p,gun,stock) {
    const stage=stock?'stock':'fitted';
    await key(p,'2');await key(p,'h');
    const clean=await until(p,stage+' / manual cabin watch',s=>cabin.test(s.berth)&&/Standby/i.test(s.watch)&&/No damage reported/i.test(s.panel));
    assert.deepEqual([clean.hull,clean.air,clean.kPa,clean.tank,clean.credits],[100,100,100,30,stock?250:95]);
    await key(gun,'t');
    await until(gun,stage+' / lock',s=>/Secondhand Ghost/i.test(s.target)&&/100% hull/i.test(s.detail));
    if(stock){
      await key(gun,'4');await key(gun,'k');
      await choice(gun,'area:3').click();await choice(gun,'kind:3').click();await key(gun,'k');
    }
    const aim=await until(gun,stage+' / laser bears',s=>/Starboard 1/i.test(s.berth)&&/Solar laser/i.test(s.primary)&&
      /Keel/i.test(s.sector)&&/Wind.*Lead/i.test(s.advice)&&!s.sheet,11000);
    assert.match(aim.readiness,stock?/70 rounds/i:/69 rounds/i);
    assert.doesNotMatch(aim.readiness,/AIM/i);
    await key(gun,'Space');
    const shotHUD=await until(gun,stage+' / confirmed keel impact',s=>/Keel hit/i.test(s.log)&&/83% hull/i.test(s.detail));
    assert.match(shotHUD.readiness,stock?/69 rounds/i:/68 rounds/i);
    if(stock)await shot(gun,'01-keel-hit');
    await p.bringToFront();
    const breach=await until(p,stage+' / single open keel wound',s=>wound.test(s.repair)&&/Keel breached.*losing air/i.test(s.log)&&/1 air leak.*R to repair/i.test(s.alarm));
    assert.equal(breach.hull,83);assert.match(breach.berth,cabin);
    assert.match(breach.advice,stock?/Seal Keel.*6 EVA OK/i:/Seal Keel.*crawlway/i);
    const row=p.locator('#choices button[data-key^="repair:"]');
    assert.equal(await row.count(),1);
    const id=await row.getAttribute('data-key');
    await until(p,stage+' / active leak',s=>s.air<100&&s.kPa<99&&wound.test(s.repair));
    await shot(p,stock?'02-stock-needs-eva':'07-crawlway-available');
    await key(p,'h');
    return id;
  }

  // Give both open breaches the identical command from the identical berth. On stock R is
  // not rejected: it moves the captain outside. The closed skin must still do this after fitting.
  async function repair(p,stage,photo) {
    const inside=stage==='crawlway', skin=stage==='skin';
    const site=inside?cabin:eva;
    const before=await hud(p);
    assert.match(before.berth,cabin);assert.equal(before.tank,30);
    await key(p,'r');
    const start=await until(p,stage+' / placing',s=>/Deploying tool/i.test(s.meter)&&/hold still/i.test(s.alarm),6000,s=>{
      if(inside){assert.match(s.berth,cabin);assert.equal(s.tank,30,'Crawlway took a detour through EVA');}
    });
    assert.match(start.berth,site);assert.match(start.log,/Deploying nanite tool.*Keel/i);
    assert(start.progress<=15,'Missed the start of placement');
    let last=start.progress;
    const placing=await until(p,stage+' / suit check',s=>s.progress>=20,2000,s=>{
      assert.match(s.berth,site);assert.match(s.meter,/Deploying tool/i);
      assert(s.progress>=last);last=s.progress;
      if(inside)assert.equal(s.tank,30);
    });
    if(!inside)assert(placing.tank<30,'An exterior repair must cost suit air');
    await shot(p,photo);
    const robot=await until(p,stage+' / robot starts',s=>free.test(s.meter),4400,s=>{
      assert.match(s.berth,site);assert.equal(s.hull,83);
      if(inside)assert.equal(s.tank,30);
      if(free.test(s.meter))return;
      assert.match(s.meter,/Deploying tool/i);assert.match(s.alarm,/hold still/i);
      assert(s.progress>=last);last=s.progress;
    });
    assert(last>=80 && robot.progress<10,'Missing placement-to-robot transition');
    assert.match(robot.log,/Robot working.*hands free/i);
    if(!inside)assert(robot.tank<=27.5,'Keel EVA did not drain the suit');
    timed(stage+' placement',start,robot,3);
    await key(p,'1');
    const away=await until(p,stage+' / left for helm',s=>helm.test(s.berth)&&free.test(s.meter),1800);
    assert(seconds(robot,away)<2);last=away.progress;
    if(inside)await shot(p,'09-hands-free');
    let middle;
    const done=await until(p,stage+' / completed away',s=>!s.meter,17500,s=>{
      assert.match(s.berth,helm);assert.equal(s.hp,240);
      if(!s.meter)return;
      assert.match(s.meter,free);assert(s.progress>=last);last=s.progress;
      assert.equal(s.hull,83,'Premature structural repair');
      if(skin){assert.equal(s.alarm,'');assert.equal(s.air,before.air);}
      else assert.match(s.alarm,/1 air leak.*sealing/i);
      if(!middle && s.progress>=50)middle=record(stage+' / halfway',s);
    });
    assert(middle && last>=95,'Autonomous meter ended early');
    timed(stage+' autonomous',robot,done,15);
    assert.match(done.log,inside?/Keel sealed.*outer skin exposed/i:/Keel restored/i);
    assert.equal(done.alarm,'');assert.equal(done.hull,inside?83:100);
    if(!skin)assert(done.air<middle.air && middle.air<away.air && done.kPa<middle.kPa && middle.kPa<away.kPa,'Leak stopped before robot completion');
    else assert.equal(done.air,before.air);
    return done;
  }

  async function dock(p,label,combat=false) {
    if(combat){
      await key(p,'Tab');await choice(p,'target:-1').click();await key(p,'Tab');
      const port=await until(p,label+' / port clear',s=>/Anchorage/i.test(s.target)&&/Neutral port/i.test(s.detail)&&!s.sheet,24000);
      assert(port.distance<=99,'Lost docking range');
    }
    await key(p,'o');
    const berthed=await until(p,label+' / serviced',s=>/Anchorage.*serviced/i.test(s.alarm)&&/Cast off/i.test(s.panel));
    assert.deepEqual([berthed.hull,berthed.air,berthed.kPa],[100,100,100]);
  }
  async function walk(p,k,stall) {
    await p.keyboard.down(k);
    try {await p.locator('#choices').filter({hasText:stall}).waitFor({timeout:4500});}
    finally {await p.keyboard.up(k);}
  }
  async function shop(p,label,buy,photo) {
    await key(p,'g');
    await until(p,label+' / market',s=>/Anchorage/i.test(s.berth)&&/Trade/i.test(s.sheet));
    await walk(p,'w',/Pressure suit/i);await walk(p,'a',/Keel crawlway/i);
    if(buy){
      const offer=await until(p,label+' / stock offer',s=>/Keel crawlway\s*0\s*155 cr/i.test(s.panel));
      assert.equal(offer.credits,250);assert.match(await choice(p,'buy:0').innerText(),/Keel crawlway/i);
      if(label==='private')await shot(p,'05-stock-offer');
      await choice(p,'buy:0').click();
    }
    const fit=await until(p,label+' / fitted',s=>fitted.test(s.panel)&&(!buy||/Keel crawlway fitted/i.test(s.log)));
    assert.equal(fit.credits,95);assert.equal(await choice(p,'buy:0').count(),0,'Duplicate purchase available');
    await shot(p,photo);
  }
  async function depart(p) {
    await key(p,'o');await until(p,'Cast off',s=>helm.test(s.berth)&&!s.sheet&&!s.alarm&&s.credits===95&&/Clear of Anchorage/i.test(s.log));
  }
  // The combat setup is within docking range. Cross the 99 m boundary for a real return voyage.
  async function sailHome(p) {
    await key(p,'h');
    await until(p,'At helm after repairs',s=>!s.sheet&&helm.test(s.berth)&&/Anchorage/i.test(s.target)&&s.distance<=99);
    await p.keyboard.down('w');
    try {await until(p,'Beyond docking range',s=>/Anchorage/i.test(s.target)&&s.distance>=150,9000);}
    finally {await p.keyboard.up('w');}
    await key(p,'c');await key(p,'p');
    await until(p,'Homeward from outside port',s=>/Anchorage/i.test(s.target)&&s.distance>=150&&/Cancel/i.test(s.pilot));
    await shot(p,'12b-homeward');
    await until(p,'Back within docking range',s=>/Anchorage/i.test(s.target)&&s.distance<=90&&/Neutral port/i.test(s.detail),24000);
  }
  async function leave(p) {
    await key(p,'Escape');await p.click('#leave');await p.waitForSelector('#menu');
  }

  const p=await client('host'), gun=await client('join');
  const launch=await until(p,'Two captains',s=>/1 link/i.test(s.radio));
  await key(p,'h');await choice(p,'assist').click();
  await until(p,'Repair watch disabled',s=>/Standby/i.test(s.watch));await key(p,'h');
  const stockId=await hit(p,gun,true);
  await repair(p,'stock','03-stock-eva');
  await key(p,'h');await until(p,'Stock EVA restored structure',s=>/No damage reported/i.test(s.panel)&&s.hull===100);
  await shot(p,'04-stock-restored');
  await dock(p,'Private purchase',true);await shop(p,'private',true,'06-purchased');await depart(p);
  const id=await hit(p,gun,false);
  assert.notEqual(id,stockId,'Expected a fresh wound');
  const seal=await repair(p,'crawlway','08-cabin-placement');
  await key(p,'2');await key(p,'h');
  const remaining=await until(p,'Same wound, only skin left',s=>cabin.test(s.berth)&&/Keel.*17.*Outer skin/i.test(s.repair)&&/Keel skin.*6 EVA OK/i.test(s.panel));
  assert.equal(remaining.hull,83);assert.equal(remaining.air,seal.air);
  assert.equal(await choice(p,id).count(),1);assert.doesNotMatch(remaining.advice,/crawlway/i);
  await shot(p,'10-exterior-still-required');await key(p,'h');
  await repair(p,'skin','11-skin-eva');
  await key(p,'h');
  const restored=await until(p,'Skin repaired / no damage',s=>/No damage reported/i.test(s.panel)&&s.kPa===100&&s.hull===100);
  assert.equal(restored.air,seal.air);assert.match(restored.watch,/Standby/i);
  await until(gun,'Rival confirms recovery',s=>/100% hull/i.test(s.detail)&&/68 rounds/i.test(s.readiness));
  await shot(p,'12-fully-restored');
  await sailHome(p);await dock(p,'Private return');await shop(p,'private return',false,'13-return-fitted');
  assert.equal((await hud(p)).id,launch.id,'Changed hull mid-match');
  await leave(p);await gun.waitForSelector('#menu');await Promise.all([p.context().close(),gun.context().close()]);

  // Private matches are not save slots. Independently exercise real solo persistence on the
  // same design, starting with a clean purse, then launch in a second empty browser context.
  const solo=await client('solo');
  await dock(solo,'Solo purchase');await shop(solo,'solo',true,'14-solo-purchase');await depart(solo);
  await dock(solo,'Solo return');await leave(solo);await solo.context().close();
  const reload=await client('solo');
  const saved=await until(reload,'New solo voyage / saved wallet',s=>/SOLO/i.test(s.radio)&&s.credits===95);
  assert.match(saved.ship,/Secondhand Ghost/i);
  await dock(reload,'Solo reload');await shop(reload,'solo reload',false,'15-solo-reloaded');
  await leave(reload);
});
