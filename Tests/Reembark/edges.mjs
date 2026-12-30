// Extend the old in-page link without changing the original launch/GC witnesses.
import assert from 'node:assert/strict';
import {join} from 'node:path';
export function observe(){
  const ops=[];let link;
  const gl=WebGL2RenderingContext.prototype,blit=gl.blitFramebuffer;bench.blitCount=0;
  gl.blitFramebuffer=function(...args){bench.blitCount++;return blit.apply(this,args);};
  bench.Local=class extends bench.Local {
    constructor(...args){super(...args);link=this;}
    send(text){super.send(text);const {op,x,y,z,design,mode}=JSON.parse(text);ops.push({op,x,y,z,design,mode});}
  };
  bench.inject=data=>link.onmessage({data});
  bench.cut=()=>{link.readyState=3;link.onerror(new Event('error'));link.onclose({code:1006});};
  bench.ops=()=>ops.splice(0);
  bench.idle=()=>new Promise(ok=>requestAnimationFrame(()=>requestAnimationFrame(()=>ok())));
  bench.ui=()=>{
    const $=k=>document.getElementById(k);
    return {menu:!$('menu').hidden,game:!$('game').hidden,loading:!$('loading').hidden,paused:!$('pause').hidden,disabled:$('launch').disabled,
      reload:document.querySelectorAll('#reloadFlight').length,note:$('note').textContent,info:$('recoveryInfo')?.textContent,
      focus:document.activeElement.id,codeCleared:!$('code').value,audio:window.__audio.ctx?.state,callsign:$('callsign').value,
      navigation:performance.getEntriesByType('navigation')[0].type,origin:performance.timeOrigin};
  };
}
export function clean(c){
  assert.deepEqual(c.inventory.renderList,[0,0,0]);assert.deepEqual(c.alive,[]);assert.deepEqual(c.attributeRefs,[]);
  for(const [k,v] of Object.entries(c.world))if(!['sceneChildren','cutterPool'].includes(k))assert(!v,'leftover '+k);
  assert.deepEqual(c.timers,[]);assert.equal(c.frames.length,1);assert.equal(c.sockets,1);
  assert.equal(c.callbacks.watchdogs+c.bus+c.oneShots+c.media+c.error,0);assert(!c.lost);
}
export async function exercise(page,groups,checkpoint,out){
  const result={},row=k=>groups.find(g=>g.route===k).rows[0];
  const ops=()=>page.evaluate(()=>bench.ops()),ui=()=>page.evaluate(()=>bench.ui());
  const launch=async (tag,mode,design)=>{
    const name=mode==='join'?'Mate 1':'Pilot 1';
    const s=await page.evaluate(a=>bench.step(a),{tag,mode,name,design,raid:tag==='raid',...row(tag)});
    assert.equal(s.design,design);assert.equal(s.name,name);assert.equal(s.online,mode!=='solo');
    assert.equal(s.host,mode!=='join');assert.equal(s.intervals,0);
    const sent=await ops();assert.equal(sent.filter(m=>m.op==='start').length,1);
    const move=sent.find(m=>m.op==='move');assert.deepEqual([move.x,move.y,move.z],[0,0,0]);
    return {tag,design,frame:s.frame,player:s.player,ship:s.ship,sent};
  };
  const idle=async()=>{await page.evaluate(()=>bench.idle());const u=await ui();assert(u.menu&&!u.game&&!u.loading&&!u.paused);return u;};
  const after=async key=>{const c=await checkpoint(true);result[key]=c;clean(c);};
  const late=async()=>{await page.evaluate(packet=>bench.inject(packet),row('join').packet);await idle();assert.deepEqual(await ops(),[]);};
  // A cancelled/expired join must not accept a late first world on the menu.
  await ops();await late();await after('timeoutMenu');
  result.join=await launch('join','join',24);
  await page.keyboard.down('w');await page.keyboard.down('ArrowRight');
  result.missingWatched=await page.evaluate(()=>bench.remember());
  const empty=JSON.parse(groups.find(g=>g.route==='resume').rows.at(-1).packet);
  assert.equal(empty.world,null);assert.equal(empty.ui,null);empty.notice='';empty.status='';
  await page.evaluate(packet=>bench.inject(packet),JSON.stringify(empty));
  result.missing=await idle();result.missingOps=await ops();
  assert.equal(result.missing.note,'Connection ended. Check with the host before rejoining.');
  assert(!result.missing.disabled&&!result.missing.reload);assert(result.missingOps.some(x=>x.op==='move'&&x.z===1));
  assert.deepEqual(result.missingOps.slice(-2).map(m=>[m.op,m.z]),[['move',0],['stop',undefined]]);
  await late();await after('missingMenu');
  result.retry=await launch('resume','join',24);assert.equal(result.retry.player,result.join.player);assert(result.retry.frame>result.join.frame);
  await page.keyboard.up('w');await page.keyboard.up('ArrowRight');assert.deepEqual(await ops(),[]);
  result.retryWatched=await page.evaluate(()=>bench.remember());await page.evaluate(()=>bench.finish());await after('retryMenu');await ops();
  result.host=await launch('host','host',5);await page.keyboard.press('Escape');assert((await ui()).paused);
  // Escape releases helm input while the online bridge is still up.
  result.pauseOps=await ops();assert.deepEqual(result.pauseOps.map(m=>[m.op,m.x,m.y,m.z]),[['move',0,0,0]]);
  result.cutWatched=await page.evaluate(()=>bench.remember());await page.evaluate(()=>bench.cut());
  result.cut=await idle();assert(result.cut.disabled&&result.cut.codeCleared&&result.cut.reload===1&&result.cut.focus==='note');
  assert.match(result.cut.info,/Host match to start a new one/);assert.equal(result.cut.audio,'closed');
  assert.deepEqual(await ops(),[]);await late();await after('cutMenu');
  await page.screenshot({path:join(out,'host-cut.png')});
  await Promise.all([page.waitForEvent('load'),page.locator('#reloadFlight').click()]);
  await page.waitForSelector('#launch:enabled');result.reload=await idle();
  assert.notEqual(result.reload.origin,result.cut.origin);assert.equal(result.reload.navigation,'reload');
  assert.equal(result.reload.callsign,result.cut.callsign);assert.equal(result.reload.reload,0);assert.deepEqual(await ops(),[]);
  result.different=await launch('raid','solo',10);result.lastWatched=await page.evaluate(()=>bench.remember());
  await page.evaluate(()=>bench.finish());await after('differentMenu');await ops();
  // Null heartbeat while waiting for the first packet is not a match exit.
  await page.click('[data-mode="join"]');await page.fill('#code','OfflineFixture');await page.click('#launch');
  await page.waitForFunction(()=>bench.checkpoint().callbacks.watchdogs===1);
  await page.evaluate(packet=>bench.inject(packet),JSON.stringify(empty));await page.evaluate(()=>bench.idle());
  result.pending=await ui();assert(result.pending.loading&&!result.pending.game);assert.deepEqual((await ops()).map(m=>m.op),['start']);
  await page.evaluate(()=>bench.cut());result.pendingCut=await idle();assert(result.pendingCut.disabled&&result.pendingCut.reload===1);
  await late();await after('pendingMenu');assert.equal(result.pendingMenu.callbacks.cancelled,2);
  return result;
}
