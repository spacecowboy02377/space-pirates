// node Playtest/qa/salvage-ledger.mjs [--strict-ux]
// Shipped UI only: no socket messages, game hooks, simulated clock, or seeded ledger.
import assert from 'node:assert/strict';
import {chromium} from 'playwright-core';
import {run} from '../../Tests/SalvageLedger/sandbox.mjs';

const text=(p,q)=>p.locator(q).innerText().then(s=>s.trim().replace(/\s+/g,' '));
const wait=(p,q,hasText,timeout=14000)=>p.locator(q+':visible').filter({hasText}).waitFor({timeout});
const key=(p,k)=>p.keyboard.press(k);
const choice=k=>`#choices button[data-key="${k}"]`;
const waitHelm=p=>wait(p,'#berth',/Captain.*Helm/i);
const waitDock=p=>wait(p,'#alarm',/serviced/i);
const pending=/Iron run\s*•\s*pending/i;
const stock={credits:250,kit:0,contract:0};
const fitted={credits:165,kit:1,contract:1};
const upgraded={credits:80,kit:2,contract:1};
const paid={credits:165+84+175,kit:1,contract:0};

// Read rendered labels, never hidden/stale text from the last voyage.
async function visible(p){
  return p.evaluate(()=>{
    const read=e=>e?.getClientRects().length?e.innerText.trim().replace(/\s+/g,' '):'';
    const ids=['action','note','recoveryInfo','reloadFlight','ownCode','berth','wallet','suit','alarm','advice','toast','log','target','dist','sheet','choices','pauseTip','radio'];
    return Object.fromEntries(ids.map(id=>[id,read(document.getElementById(id))]).filter(([,v])=>v));
  });
}
// Timestamp DOM changes, not the time needed to capture a software-rendered frame.
async function watchToast(p){
  return p.evaluateHandle(()=>{
    const node=document.querySelector('#toast'),changes=[];
    const observer=new MutationObserver(()=>{
      const r=node.getBoundingClientRect();
      changes.push({ms:Math.round(performance.now()),at:Date.now(),text:node.innerText.trim(),
        displayed:r.height>0&&r.width>0&&r.top>=0&&r.bottom<=innerHeight&&r.left>=0&&r.right<=innerWidth&&getComputedStyle(node).visibility==='visible'});
    });
    observer.observe(node,{childList:true,subtree:true,characterData:true});
    return {observer,changes};
  });
}
async function holdTo(p,k,q){
  await p.keyboard.down(k);
  try{await p.locator(q+':visible').waitFor({timeout:6500});}finally{await p.keyboard.up(k);}
}
async function leave(p){
  await key(p,'Escape');await p.click('#leave');await p.waitForSelector('#launch:enabled');
}
async function dock(p){await key(p,'o');await waitDock(p);}
async function armourer(p){
  await key(p,'g');await wait(p,'#berth',/Anchorage/i);
  await holdTo(p,'w',choice('buy:4'));
}
async function signIron(p){
  // A slow CPU frame can carry D all the way to the right wall. Release before
  // looking for the row and follow the player's own left/right stall advice.
  for(let n=0;n<9;n++){
    const left=/step left/i.test(await text(p,'#advice'));
    await p.keyboard.press(left?'a':'d',{delay:n===0?940:190});
    await p.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve()))));
    if(await p.isVisible(choice('quest:1'))){
      await p.click(choice('quest:1'));await wait(p,'#choices',pending);return;
    }
  }
  assert.fail('Could not reach the factor: '+JSON.stringify(await visible(p)));
}
async function suit(p,expected){
  await p.click(choice('buy:4'));
  await wait(p,'#wallet',new RegExp(`^${expected.credits} cr`,'i'));
  await wait(p,'#choices',new RegExp(`Pressure suit\\s+${expected.kit}`,'i'));
}
function assertBank(bank,expected){
  assert.deepEqual(bank,{...expected,design:5,blade:0,gun:0,plates:0,rig:0,level:0,crawl:false});
}
async function trade(p){
  if(!await p.isVisible('#tray'))await key(p,'u');
  await wait(p,'#sheet',/Trade/i);
}
async function assertCargo(p,expected,hold=0){
  await wait(p,'#wallet',new RegExp(`^${expected.credits} cr\\s*·\\s*${hold} hold$`,'i'));
  await wait(p,'#suit span',new RegExp(`^${30+expected.kit*5}\\.0 s$`,'i'));
  await trade(p);
  await wait(p,'#choices',expected.contract?(hold?/Iron run\s*•\s*dock to collect/i:pending):/No contract/i);
  assert.match(await text(p,'#choices'),new RegExp(`${expected.credits} CR / ${hold} IN HOLD`,'i'));
}
async function mine(p){
  await trade(p);await key(p,'n');await wait(p,'#target',/iron/i);
  await key(p,'Enter');await wait(p,'#choices',/Mine deposit/i,35000);
  await key(p,'m');await wait(p,'#meterText',/%/);
  await wait(p,'#wallet',/84 hold/i,25000);await assertCargo(p,fitted,84);
}

await run(chromium,async ({tab,boot,stop,bank,pair,damage,blockReplace,unblock,shot,openingFrames,event,report})=>{
  async function capture(p,label){
    const hud=await visible(p);event(label,{hud});await shot(p,label);return hud;
  }
  function finding(code,problem){
    report.findings.push({code,problem});console.log('UX',code,problem);
  }
  async function menu(p,design=5,raid=false){
    await p.bringToFront();await p.waitForSelector('#launch:enabled');
    assert.match(await text(p,'#menu .sound'),/Sound off/i);assert.match(await text(p,'#menu .quality'),/Lean/i);
    await p.click(`[data-design="${design}"]`);await p.click(`[data-raid="${Number(raid)}"]`);
    assert(await p.isVisible('#menu.solo [data-mode="solo"].chosen'));
    const controls=await p.locator('#menu :is(button,label,select):visible').allInnerTexts();
    return {action:await text(p,'#action'),note:await text(p,'#note'),controls:controls.map(s=>s.trim().replace(/\s+/g,' '))};
  }
  async function launch(p,design=5){
    await p.click('#launch');await p.locator('#game:visible').waitFor({timeout:80000});
    assert(await p.isVisible('#game'),await text(p,'#note'));
    await waitHelm(p);await wait(p,'#radio',/^solo/i);
    await wait(p,'#ownCode',new RegExp('Hull '+String(design).padStart(2,'0'),'i'));
    if(!report.renderer){
      report.renderer=await p.evaluate(()=>{
        const gl=document.querySelector('#sky').getContext('webgl2');
        return gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);
      });assert.match(report.renderer,/SwiftShader/i);
    }
  }
  async function disconnected(p,label){
    await wait(p,'#note',/Local flight deck disconnected/i);
    await wait(p,'#recoveryInfo',/Choose hull 05 after reloading/i);
    assert(await p.isDisabled('#launch'));assert(!await p.isVisible('#game'));
    assert.equal(await p.getAttribute('#reloadFlight','aria-describedby'),'recoveryInfo');
    const hint=await text(p,'#recoveryInfo');assert.match(hint,/last successful port save.*credits, equipment and any accepted contract, not cargo, contract progress or position/i);
    assert.match(await text(p,'#commission'),/PLAY\.cmd again/i);
    await capture(p,label);
  }
  async function recover(p){
    await boot();await Promise.all([p.waitForEvent('load'),p.click('#reloadFlight')]);
    // Bare HTML has an enabled button before the module creates cards and connects.
    await p.waitForSelector('#menu.solo:has([data-design].chosen) #launch:enabled');
    const defaults=await p.evaluate(()=>({design:document.querySelector('[data-design].chosen').dataset.design,raid:document.querySelector('[data-raid].chosen').dataset.raid,name:document.querySelector('#callsign').value}));
    event('Reloaded menu defaults',{defaults});return defaults;
  }
  const p=await tab();await p.click('#menu .sound');await p.locator('#menu .quality').dblclick({delay:100});
  await p.fill('#callsign','Marlin');const emptyMenu=await menu(p);event('No save menu',emptyMenu);
  assert.deepEqual(pair(),[null,null]);await capture(p,'01-empty-menu');
  await launch(p);await assertCargo(p,stock);await capture(p,'02-new-helm');assert.deepEqual(pair(),[null,null]);
  await dock(p);await armourer(p);await suit(p,fitted);await signIron(p);await assertCargo(p,fitted);
  const first=bank('Banked at factor');assertBank(first.current,fitted);assertBank(first.previous,{...fitted,contract:0});
  await capture(p,'03-banked');await key(p,'o');await waitHelm(p);await mine(p);
  const loaded=await capture(p,'04-before-crash');assert(parseInt(loaded.dist)<=54);
  const stored=pair();await stop('Abrupt process loss: iron collected, not delivered');await disconnected(p,'05-interrupted');
  assert.deepEqual(pair(),stored);
  const defaults=await recover(p);assert.equal(defaults.name,'Marlin');
  await capture(p,'06-reloaded-defaults');const savedMenu=await menu(p);event('Existing save menu',savedMenu);
  await capture(p,'07-same-hull');await launch(p);const welcome=await visible(p);await assertCargo(p,fitted);
  await key(p,'n');await wait(p,'#target',/iron/i);const restored=await capture(p,'08-primary');
  assert(parseInt(restored.dist)>54);assert.deepEqual(pair(),stored);
  if(emptyMenu.action===savedMenu.action&&emptyMenu.note===savedMenu.note&&!/load|resum|restor|continu|fresh|start over/i.test([savedMenu.note,...savedMenu.controls,welcome.toast].join(' ')))
    finding('implicit-load','No first-visit vs continue distinction or confirmation of an ordinary port load.');
  await dock(p);await wait(p,'#choices',pending);

  // The losing tab must stay actionable, and the original captain must retain control.
  async function refused(page,pattern,label){
    await page.click('#launch');await wait(page,'#note.bad',pattern,75000);
    assert(!await page.isVisible('#game'));assert(await page.isVisible('#launch:enabled'));
    assert(!await page.isVisible('#loading'));return capture(page,label);
  }
  const q=await tab();await q.fill('#callsign','Petrel');await menu(q);
  const lock=await refused(q,/05 is already in use.*other voyage.*another ship/i,'09-other-captain');
  assert.deepEqual(pair(),stored);await p.bringToFront();await key(p,'o');await waitHelm(p);
  await p.waitForFunction(()=>!document.querySelector('#alarm').textContent.includes('serviced'));
  await assertCargo(p,fitted);event('Original captain can still cast off',{hud:await visible(p)});
  const other=await menu(q,2);
  if(other.note===lock.note){
    await capture(q,'10-stale-other-captain');
    finding('stale-refusal','Choosing another ship leaves the previous hull’s refusal attached to Set sail.');
  }
  await launch(q,2);await assertCargo(q,stock);await capture(q,'11-other-hull');await leave(q);
  await p.bringToFront();await leave(p);await p.close();await menu(q);
  await launch(q);await assertCargo(q,fitted);await capture(q,'12-released-lease');
  assert.match(await text(q,'#health'),/Petrel/i);assert.deepEqual(pair(),stored);

  async function failedPurchase(label){
    await dock(q);await armourer(q);await blockReplace();
    await q.click(choice('buy:4'));await wait(q,'#toast',/Unable to save loadout at port/i);
    await capture(q,label);
    await assertCargo(q,upgraded);await wait(q,'#choices',/Pressure suit\s+2/i);
    assert.equal(pair()[0],stored[0],'Failed rewrite replaced a good primary');
    bank('Unsaved tier 2: on disk');
  }
  const watched=await watchToast(q);await failedPurchase('13-unsaved-purchase');
  await q.waitForFunction(()=>!document.getElementById('toast').innerText.trim());
  const changes=await watched.evaluate(({observer,changes})=>{observer.disconnect();return changes;});await watched.dispose();
  const firstWarning=changes.find(x=>/Unable to save/i.test(x.text));
  assert(firstWarning&&changes.at(-1).text==='');
  event('Failure toast expired with lock still held',{changes,observedMs:changes.at(-1).ms-firstWarning.ms});
  const faded=await capture(q,'14-after-toast');await key(q,'Escape');await q.waitForSelector('#pause');
  const paused=await capture(q,'15-unsaved-pause');
  if(!/unsaved|unable to save|retry|save failed/i.test([faded.alarm,faded.advice,faded.log,faded.choices,paused.pauseTip].join(' ')))
    finding('no-dirty-state','Save failure expires while the unsaved equipment and wallet still look final. Pause offers no warning or retry.');
  await stop('Abrupt process loss with unresolved port save');await disconnected(q,'16-unsaved-interruption');
  await unblock();assert.equal(pair()[0],stored[0]);await recover(q);await menu(q);await launch(q);
  await assertCargo(q,fitted);await capture(q,'17-last-successful');

  // Try that same purchase again, this time clearing the conflict while still in port.
  await failedPurchase('18-retry-before');await unblock();await key(q,'u');
  await wait(q,'#toast',/Loadout saved at port/i);await capture(q,'19-retry-ok');
  const retry=bank('Tier 2 retry banked');assertBank(retry.current,upgraded);assertBank(retry.previous,fitted);
  await leave(q);await menu(q);await launch(q);await assertCargo(q,upgraded);await capture(q,'20-retried-continue');

  // Faults are byte truncations of progress just earned by this player, not fixture ledgers.
  await stop('Corrupt primary while stopped');await disconnected(q,'21-pre-backup');
  damage();await recover(q);await menu(q);
  const opening=await watchToast(q),flush=await openingFrames(q);
  await launch(q);await assertCargo(q,fitted);
  const repaired=bank('Fallback repaired primary');assertBank(repaired.current,fitted);assertBank(repaired.previous,fitted);
  await q.waitForFunction(()=>!document.getElementById('toast').innerText.trim());
  const messages=await opening.evaluate(({observer,changes})=>{observer.disconnect();return changes;});await opening.dispose();
  event('Backup HUD transitions',{messages});
  const fallback=messages.find(x=>x.displayed&&/Recovered solo design 05 from backup/i.test(x.text));
  await flush(fallback?.at??Date.now());
  const tradeView=await capture(q,'23-backup-trade');
  if(fallback&&!/earlier|lost|rollback|previous|older|last|\d+ cr/i.test(fallback.text)&&!/backup/i.test(tradeView.choices+' '+tradeView.log))
    finding('backup-context','Backup toast names the hull but not the possible rollback, and Trade has no recovery record.');
  await mine(q);await key(q,'p');await wait(q,'#target',/Anchorage/i);
  await q.waitForFunction(()=>parseInt(document.getElementById('dist').innerText)<90,undefined,{timeout:36000});
  await dock(q);await assertCargo(q,paid);await capture(q,'24-recovered-and-paid');
  const settled=bank('Real delivery after backup recovery');assertBank(settled.current,paid);assertBank(settled.previous,fitted);
  await leave(q);await menu(q,5,true);await launch(q);await assertCargo(q,paid);
  const resumed=await capture(q,'25-paid-raid');assert.doesNotMatch(resumed.toast||'',/backup/i);

  // When neither copy is usable, leave both intact; a different ship must still work.
  await stop('Corrupt both copies while stopped');await disconnected(q,'26-pre-refusal');
  const broken=damage(true);await recover(q);await menu(q);
  const rejection=await refused(q,/Cannot recover.*05.*Captain-05\.json.*\.bak.*retrying/i,'27-both-broken');
  assert.deepEqual(pair(),broken);await menu(q,24);
  const selected=await capture(q,'28-different-ship');assert.deepEqual(pair(),broken);
  if(!/another ship|another (?:design|hull)|different (?:ship|design|hull)/i.test(rejection.note))
    finding('broken-guidance','Both-broken notice points to two file names but omits the available alternate-hull route.');
  event('Refusal still visible after changing design',{stale:selected.note===rejection.note});
  await launch(q,24);await assertCargo(q,stock);await dock(q);await assertCargo(q,stock);
  await capture(q,'29-safe-alternative');await leave(q);assert.deepEqual(pair(),broken);
  await menu(q);await refused(q,/Cannot recover.*Captain-05\.json.*\.bak/i,'30-still-protected');assert.deepEqual(pair(),broken);
  assert(fallback,'Earlier bank loaded but no visible backup notice on the player HUD');
});
