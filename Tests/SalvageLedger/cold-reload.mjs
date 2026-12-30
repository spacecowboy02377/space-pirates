// Short companion to the full recovery test: what if a player follows the primary button first?
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {run} from './sandbox.mjs';
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');

await run(chromium,async({tab,boot,stop,bank,pair,blockReplace,unblock,shot,event,report})=>{
  const p=await tab();
  const key=k=>p.keyboard.press(k);
  const shown=(q,hasText)=>p.locator(q+':visible').filter({hasText}).waitFor();
  const row='#choices button[data-key="buy:4"]';
  const log=async label=>{
    event(label,{visible:await p.locator('body').innerText()});await shot(p,label);
  };
  async function launch(credits,tank){
    await p.waitForSelector('#menu.solo:has([data-design].chosen) #launch:enabled');
    await shown('#menu .sound',/sound off/i);await shown('#menu .quality',/lean/i);
    await p.click('[data-design="5"]');await p.click('[data-raid="0"]');await p.click('#launch');
    await p.waitForSelector('#game:visible',{timeout:80000});await shown('#radio',/solo/i);
    await shown('#ownCode',/hull 05/i);await shown('#berth',/captain.*helm/i);
    await shown('#wallet',new RegExp(`^${credits} cr`,'i'));await shown('#suit span',new RegExp(`^${tank}\\.0 s`,'i'));
  }
  await p.click('#menu .sound');await p.locator('#menu .quality').dblclick({delay:100});
  await launch(250,30);
  report.renderer=await p.evaluate(()=>{
    const gl=document.querySelector('#sky').getContext('webgl2');
    return gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);
  });assert.match(report.renderer,/SwiftShader/i);
  await key('o');await shown('#alarm',/serviced/i);await key('g');await shown('#berth',/Anchorage/i);
  await p.keyboard.down('w');try{await p.waitForSelector(row);}finally{await p.keyboard.up('w');}
  await p.click(row);await shown('#wallet',/^165 cr/i);await shown('#suit span',/^35\.0 s/i);
  const stored=pair()[0];assert.equal(bank('First suit banked').current.kit,1);
  await blockReplace();await p.click(row);await shown('#toast',/Unable to save loadout at port/i);
  await log('01-failure');await shown('#wallet',/^80 cr/i);await shown('#suit span',/^40\.0 s/i);
  await key('Escape');await p.waitForSelector('#pause');await p.click('#leave');
  await p.waitForSelector('#launch:enabled');await log('02-normal-exit');
  assert.equal(pair()[0],stored,'Failed leave changed the test ledger');
  if(!/unable|unsaved|retry|failed/i.test(await p.innerText('#note')))
    report.findings.push({code:'silent-exit',problem:'Leaving a blocked save drops the unbanked purchase without confirmation or a menu warning.'});
  // Keep the obstruction in place across the next start: no late successful close can explain the result.
  await launch(165,35);await log('03-left-and-rejoined');await unblock();assert.equal(pair()[0],stored);
  await stop('Abrupt sim exit; player presses Reload before relaunching Flight');
  await shown('#recoveryInfo',/choose hull 05/i);await log('04-reload-offer');
  const failed=p.waitForEvent('requestfailed',{predicate:r=>r.isNavigationRequest()&&r.url()===report.url+'/'});
  await p.click('#reloadFlight',{noWaitAfter:true});const request=await failed;
  const failure=request.failure().errorText;event('Navigation while Flight stopped',{failure});
  assert.match(failure,/ERR_CONNECTION_REFUSED/);
  await shown('body',/ERR_CONNECTION_REFUSED/i);await log('05-reload-while-down');
  assert(!await p.isVisible('#recoveryInfo'));
  report.findings.push({code:'reload-while-down',problem:'Reload before restarting Flight replaces recovery instructions with a browser connection error.'});
  await boot();await p.reload({waitUntil:'load'});await launch(165,35);
  await key('o');await shown('#alarm',/serviced/i);await log('06-back-in-play');
  assert.equal(pair()[0],stored);
});
