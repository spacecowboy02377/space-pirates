import assert from 'node:assert/strict';
import {setTimeout as delay} from 'node:timers/promises';

const hulls=['02','05','10','24'];
const files={texture:'surface/Earth.png',model:'hull/02.glb',fittings:'hull/deck.json',sky:'surface/Sky.hdr',audio:'fx/wind.wav'};
export const cases={
  webgl:{}, delay:{}, unavailable:{}, disconnect:{}, 'solo-timeout':{}, refused:{}, timeout:{}, cancel:{},
  bootstrap:{'flight.js':'404'},'audio-offline':{'fx/wind.wav':'abort'},
  ...Object.fromEntries(Object.entries(files).flatMap(([kind,path])=>[
    [kind+'-fetch',{[path]:['texture','fittings'].includes(kind)?'abort':'404'}],
    [kind+'-decode',{[path]:'corrupt'}]
  ])),
  optional:Object.fromEntries(hulls.map((n,i)=>[`hull/lod/${n}.glb`,['404','corrupt','abort','404'][i]]))
};
const refusal='Cannot connect: ConnectionRefused';
const denied='Join failed. Check the code and host availability.';
const slow='Join timed out. Confirm the address, crew code and port.';
const code='offline-only';
const focus=p=>p.evaluate(()=>document.activeElement.id||document.activeElement.tagName);
const ready=p=>p.waitForSelector('#launch:enabled');
const key=(p,k='Enter')=>p.keyboard.press(k);

// Read visible, laid-out UI only. No injected app state, fake clock, or input handlers.
async function note(p,r,match,enabled=true){
  await p.locator('#note').waitFor();
  const s=await p.evaluate(async()=>{
    await document.fonts.ready;
    await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
    const $=id=>document.getElementById(id),n=$('note'),b=$('launch'),range=document.createRange();
    range.selectNodeContents(n);
    const t=range.getBoundingClientRect();
    return {text:n.innerText,focus:document.activeElement.id||document.activeElement.tagName,
      enabled:!b.disabled,bad:n.classList.contains('bad'),status:n.getAttribute('role'),
      menu:!$('menu').hidden&&$('loading').hidden&&$('game').hidden,
      fits:t.width>0&&t.top>=b.getBoundingClientRect().bottom&&t.left>=0&&t.right<=innerWidth&&t.bottom<=$('selection').getBoundingClientRect().top};
  });
  r.messages.push(s);
  assert(s.menu&&s.status==='status'&&s.enabled===enabled,JSON.stringify(s));
  assert.match(s.text,match);
  if(!s.fits)r.issues.push('Status overlaps controls or falls outside the viewport');
  return s;
}
async function failure(p,r,match){
  await p.waitForSelector('#note.bad');
  const s=await note(p,r,match);
  if(s.focus!=='launch')r.issues.push('Retry focus: '+s.focus);
  assert.doesNotMatch(s.text,/undefined|Unexpected token|SyntaxError|DataView|THREE\.|https?:\/\/|\[object /i);
  return s;
}
async function flight(p,r){
  await p.waitForFunction(()=>{
    const g=document.querySelector('#game'),sky=document.querySelector('#sky');
    return !g.hidden&&+sky.dataset.tris>0&&+sky.dataset.craft>0&&document.querySelector('#ownName').innerText==='Keelwing';
  });
  r.frame=await p.locator('#sky').evaluate(c=>({focus:document.activeElement.id,triangles:+c.dataset.tris,craft:+c.dataset.craft}));
  assert.equal(r.frame.focus,'sky');
  assert(await p.isVisible('#sky')&&await p.isHidden('#menu')&&await p.isHidden('#loading'));
}
async function join(p){
  await p.click('[data-mode="join"]');
  await p.fill('#code',code);
  assert.equal(await p.inputValue('#address'),'127.0.0.1');
  await p.click('#launch');
}
async function connecting(p,io){
  await p.waitForFunction(()=>!document.querySelector('#loading').hidden&&document.querySelector('#progress').innerText.includes('Joining your captain'));
  await io.waitStart();
  assert(await p.isVisible('#loading button[data-ui="leave"]'));
  io.status('Joining the crew…');
}
async function keyboardRetry(p){
  for(let i=0;i<20&&await focus(p)!=='launch';i++)await key(p,'Tab');
  assert.equal(await focus(p),'launch','Retry not keyboard reachable');
  await key(p);
}
async function local(p,r,io){
  if(r.id==='delay'){
    const t=performance.now();
    await p.locator('#callsign').press('Enter');
    await delay(19000); // Cross the join deadline using a real pending local handshake.
    await note(p,r,/connecting to local flight deck/i,false);
    await io.shot('delay');
    assert.equal(r.sockets,1);assert.deepEqual(r.ops,[]);
    r.heldMs=Math.round(performance.now()-t);
    if(!await p.isVisible('#reloadFlight')&&!/retry|reload|PLAY\.cmd/i.test(r.messages[0].text))
      r.issues.push('No local recovery action or guidance after 19s connecting');
    io.open();await ready(p);
    await note(p,r,/solo/i);assert.deepEqual(r.ops,[]);
  }else{
    if(r.id==='disconnect'){
      await ready(p);await join(p);await connecting(p,io);
      await io.close();
    }
    await p.waitForSelector('#reloadFlight');
    const state=await note(p,r,r.id==='unavailable'?/local flight deck unavailable/i:/local flight deck disconnected/i,false);
    assert.equal(state.focus,'note');assert(state.bad);
    assert.equal(await p.inputValue('#code'),'');assert(await p.isHidden('#launch'));
    assert.match(await p.innerText('#commission'),/PLAY\.cmd/i);
    assert.equal(await p.getAttribute('#reloadFlight','aria-describedby'),'recoveryInfo');
    await key(p);await key(p,'Space');assert.equal(r.sockets,1);
    await key(p,'Tab');assert.equal(await focus(p),'reloadFlight');
    await io.shot(r.id,'#commission .manifest');
    await Promise.all([p.waitForEvent('load'),key(p)]);await ready(p);
    assert.equal(r.sockets,2);assert.equal(await p.inputValue('#code'),'');
    assert.equal(await p.evaluate(()=>performance.getEntriesByType('navigation')[0].type),'reload');
    assert.equal(await p.locator('#reloadFlight').count(),0);
    r.reloadFocus='note → Tab → reloadFlight → Enter';
    assert.deepEqual(r.ops,r.id==='disconnect'?['start:join']:[]);
  }
  io.allow();await p.click('#launch');await flight(p,r);
  assert.deepEqual(r.ops.filter(o=>o.startsWith('start:')),r.id==='disconnect'?['start:join','start:solo']:['start:solo']);
}
async function soloTimeout(p,r,io){
  await ready(p);await p.click('#launch');await io.waitStart();
  const t=performance.now();
  assert.match(await p.innerText('#progress'),/Clearing the mooring ring/);
  const s=await failure(p,r,/timed out|local flight deck/i);
  r.responseMs=Math.round(performance.now()-t);
  await io.waitOp('stop');assert.deepEqual(r.ops,['start:solo','stop']);
  if(/join|crew code|address/i.test(s.text))r.issues.push('Solo timeout gives multiplayer instructions');
  await io.shot(r.id);io.allow();await keyboardRetry(p);await flight(p,r);
  assert.equal(r.ops.filter(s=>s==='start:solo').length,2);
}
async function remote(p,r,io){
  await ready(p);await join(p);await connecting(p,io);
  if(r.id==='cancel'){
    r.tabPath=[await focus(p)];
    for(let i=0;i<12&&!await p.locator('#loading button:focus').count();i++){
      await key(p,'Tab');r.tabPath.push(await p.evaluate(()=>{const a=document.activeElement;return a.dataset.design||a.id||a.textContent.trim().slice(0,18);}));
    }
    assert(await p.locator('#loading button:focus').count(),'Cancel not keyboard reachable');
    if(r.tabPath.length>2)r.issues.push('Tab visits obscured menu controls before Cancel');
    await io.shot('cancel','#loading > div');
    await key(p);await io.waitOp('stop');await p.waitForSelector('#loading',{state:'hidden'});
    const s=await note(p,r,/same code and port/i);
    if(s.focus!=='launch')r.issues.push('Focus after Cancel: '+s.focus);
  }else{
    const t=performance.now();
    if(r.id==='refused')io.status(refusal);
    const s=await failure(p,r,r.id==='refused'?/connect|refus/i:/timed out/i);
    r.responseMs=Math.round(performance.now()-t);
    if(r.id==='timeout'){
      assert.equal(s.text,slow);assert(r.responseMs>=16500&&r.responseMs<25000,'Unexpected join deadline');
    }else if(s.text===refusal)r.issues.push('ConnectionRefused is shown verbatim without a next step');
    await io.shot(r.id);await io.waitOp('stop');
  }
  assert.deepEqual(r.ops,['start:join','stop']);
  // A late packet from the abandoned attempt must not enter flight.
  io.frame();await p.evaluate(()=>new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(()=>done()))));
  assert(await p.isHidden('#game')&&await p.isHidden('#loading'));
  assert.equal(await p.inputValue('#code'),code);assert.equal(await p.textContent('#action'),'Join voyage');
  if(r.id==='refused'){
    await keyboardRetry(p);await connecting(p,io);io.status(denied);
    assert.equal((await failure(p,r,/code and host/i)).text,denied);await io.waitOp('stop',2);
    assert.deepEqual(r.ops,['start:join','stop','start:join','stop']);
  }
  io.allow();await keyboardRetry(p);await flight(p,r);
  assert.equal(r.ops.filter(o=>o==='start:join').length,r.id==='refused'?3:2);
  assert.equal(r.sockets,1);
}
async function assets(p,r,io){
  const id=r.id,asset=Object.keys(r.faults)[0];
  if(id==='bootstrap'){
    await note(p,r,/reload.*re-extract/i,false);assert.equal(r.sockets,0);assert.deepEqual(r.ops,[]);
    await io.shot(id);io.restore();await p.reload();await ready(p);await p.click('#launch');
    r.recovery='reload';
  }else{
    await ready(p);
    if(id==='webgl')assert(await p.evaluate(()=>document.createElement('canvas').getContext('webgl2')===null));
    await p.click('#launch');
    if(id!=='optional'){
      const match=id==='webgl'?/WebGL 2.*accelerat.*browser/i:id==='audio-offline'?/reload/i:
        id.startsWith('audio')?/audio.*reload/i:/restore.*retry|reload.*re-extract/i;
      const s=await failure(p,r,match);await io.waitOp('stop');assert.deepEqual(r.ops,['stop']);
      if(['texture-fetch','texture-decode','model-fetch','sky-fetch'].includes(id))assert(s.text.includes(asset.split('/').pop()),s.text);
      if(['webgl','texture-fetch','sky-decode','audio-fetch','audio-offline','model-fetch','fittings-decode'].includes(id))await io.shot(id);
      io.restore();await keyboardRetry(p);
      await p.waitForFunction(()=>document.querySelector('#loading').hidden);
      if(await p.isVisible('#menu')){
        const again=await failure(p,r,match);assert.equal(again.text,s.text);await io.waitOp('stop',2);
        assert.deepEqual(r.ops,['stop','stop']);
        if(id==='webgl'){r.recovery='blocked again';return;}
        assert(id.startsWith('audio'),`Retry failed: ${again.text}`);
        assert.equal(r.hits[asset].length,1);r.recovery='reload after failed retry';
        r.issues.push('Set sail retries a rejected audio load without fetching the restored WAV');
        await p.reload();await ready(p);await p.click('#launch');
      }else r.recovery='Enter';
    }
  }
  await flight(p,r);assert.equal(r.ops.filter(o=>o==='start:solo').length,1);
  if(id==='optional'){
    for(const h of hulls)assert.equal(r.hits[`hull/${h}.glb`].at(-1),'stage');
    r.recovery='not needed';
  }else assert.deepEqual(r.hits[asset],[r.faults[asset],'stage']);
}
export async function exercise(page,result,io){
  const fn=['delay','unavailable','disconnect'].includes(result.id)?local:
    ['refused','timeout','cancel'].includes(result.id)?remote:result.id==='solo-timeout'?soloTimeout:assets;
  await fn(page,result,io);
}
