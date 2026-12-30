// Two real 80 -> 165 credit rollbacks, comparing a cold scene with a previously visited helm.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {run} from './sandbox.mjs';
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');

await run(chromium,async({tab,boot,stop,damage,bank,shot,event,openingFrames,report})=>{
  const p=await tab(),key=k=>p.keyboard.press(k);
  const shown=(q,hasText,timeout=16000)=>p.locator(q+':visible').filter({hasText}).waitFor({timeout});
  const buy='#choices button[data-key="buy:4"]';
  const ready=async design=>{
    await p.waitForSelector('#menu.solo:has([data-design].chosen) #launch:enabled');
    await shown('#menu .quality',/Lean/i);await shown('#menu .sound',/Sound off/i);
    await p.click(`[data-design="${design}"]`);await p.click('[data-raid="0"]');
  };
  const launch=async design=>{
    await ready(design);await p.click('#launch');await shown('#berth',/Captain.*Helm/i,70000);
    await shown('#ownCode',new RegExp('Hull 0'+design,'i'));await shown('#radio',/Solo/i);
  };
  async function buySecond(first=false){
    await key('o');await shown('#alarm',/serviced/i);await key('g');await shown('#berth',/Anchorage/i);
    await p.keyboard.down('w');try{await p.waitForSelector(buy);}finally{await p.keyboard.up('w');}
    if(first){await p.click(buy);await shown('#wallet',/^165 cr/i);await shown('#suit span',/^35\.0 s/i);}
    await p.click(buy);await shown('#wallet',/^80 cr/i);await shown('#suit span',/^40\.0 s/i);
    const {current,previous}=bank('Both tiers earned in Trade');
    assert.deepEqual([current.credits,current.kit,previous.credits,previous.kit],[80,2,165,1]);
  }
  await p.click('#menu .sound');await p.locator('#menu .quality').dblclick({delay:100});await launch(5);
  report.renderer=await p.evaluate(()=>{
    const gl=document.querySelector('#sky').getContext('webgl2');
    return gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);
  });assert.match(report.renderer,/SwiftShader/i);
  for(const phase of ['cold','warm']){
    await buySecond(phase==='cold');await shot(p,phase+'-before');
    await stop('Stopped before '+phase+' recovery');await shown('#recoveryInfo',/hull 05/i);
    damage();await boot();await Promise.all([p.waitForEvent('load'),p.click('#reloadFlight')]);
    if(phase==='warm'){
      await launch(2);await shown('#wallet',/^250 cr/i);await shot(p,'warm-other-ship');
      await key('Escape');await p.click('#leave');
    }
    await ready(5);const flush=await openingFrames(p,phase+'-frame');
    const observer=await p.evaluateHandle(()=>{
      const messages=[],toast=document.getElementById('toast');
      const watch=new MutationObserver(()=>messages.push({at:Date.now(),text:toast.innerText,rect:toast.getBoundingClientRect().toJSON()}));
      watch.observe(toast,{subtree:true,childList:true,characterData:true});return {messages,watch};
    });
    await p.click('#launch');await shown('#berth',/Captain.*Helm/i,70000);await shown('#wallet',/^165 cr/i);await shown('#suit span',/^35\.0 s/i);
    await p.waitForFunction(()=>!document.querySelector('#toast').textContent);
    const messages=await observer.evaluate(({messages,watch})=>{watch.disconnect();return messages;});await observer.dispose();
    const notice=messages.find(x=>x.rect.width&&x.rect.height&&/Recovered solo design 05 from backup/i.test(x.text));
    event(phase+' HUD',{messages});await shot(p,phase+'-restored');await flush(notice?.at??Date.now());
    assert(notice,'No backup notice on '+phase+' HUD');assert.equal(bank(phase+' restored').current.credits,165);
  }
});
