// Short form of Playtest/qa/rejoin-flow.mjs: passive wire observation, actual UI,
// two different banks, one explicitly restarted test-only Kestrel child. No Direct.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {EventEmitter,once} from 'node:events';
import {mkdirSync,readdirSync,readFileSync,writeFileSync,existsSync} from 'node:fs';
import {join} from 'node:path';
import {createServer} from 'node:net';
import {sha} from './snapshot.mjs';
const port=39513,host='127.0.0.1',origin=`http://${host}:${port}`,banner='SOLAR CUTTHROATS   /   '+origin;
const designId=d=>String(d).padStart(2,'0');
const leases=dir=>readdirSync(dir).filter(k=>/\.(?:lock|tmp)$/.test(k));
const ledger=(dir,d)=>JSON.parse(readFileSync(join(dir,`Captain-${designId(d)}.json`),'utf8').replace(/^\uFEFF/,''));
async function free(){
  const probe=createServer();probe.listen({host,port,exclusive:true});await once(probe,'listening');
  probe.close();await once(probe,'close');return true;
}
export async function exercise(target,out,tmp,chromium){
  const saves=join(tmp,'saves'),app=join(target.stage,target.packaged?'SolarCutthroats.exe':'SolarCutthroats.dll');
  mkdirSync(saves);assert.deepEqual(readdirSync(saves),[]);
  const run={saves,initiallyEmpty:true,port,links:[],children:[],errors:[],served:[],starts:[],departures:[],complete:false};
  const events=new EventEmitter(),now=()=>Math.round(performance.now()),latest=()=>run.links.at(-1);
  let active,browser,page;
  const emergency=()=>{if(active?.child.pid&&active.child.exitCode===null&&!active.child.killed)active.child.kill('SIGKILL');};
  process.on('exit',emergency);
  async function boot(){
    assert(!active);await free();assert.equal(sha(readFileSync(app)),target.packaged?target.meta.exeHash:target.meta.dllHash);
    const args=[...(target.packaged?[]:[app]),'--site',join(target.stage,'Flight'),'--no-browser','--port',String(port),'--saves',saves];
    const child=spawn(target.packaged?app:'dotnet',args,{cwd:tmp,windowsHide:true,stdio:['ignore','pipe','pipe'],env:{...process.env,DOTNET_CLI_TELEMETRY_OPTOUT:'1'}});
    const info={args,pid:child.pid,output:''};run.children.push(info);
    const closed=new Promise(ok=>child.once('close',(code,signal)=>{Object.assign(info,{code,signal,exit:now()});ok();}));
    active={child,closed,info};
    await new Promise((ok,fail)=>{
      const t=setTimeout(()=>fail(Error('No private bind: '+info.output)),20000);
      child.once('error',e=>{clearTimeout(t);fail(e);});
      child.stderr.on('data',b=>info.output=(info.output+b).slice(-2000));
      child.stdout.on('data',b=>{
        info.output=(info.output+b).slice(-2000);
        if(!info.ready&&info.output.split(/\r?\n/).includes(banner)){clearTimeout(t);info.ready=now();ok();}
      });
      closed.then(()=>{clearTimeout(t);fail(Error('Child ended before bind: '+info.output));});
    });
    console.log('Owned solo QA host',info.pid,origin);
  }
  async function stop(){if(!active)return;active.info.stopped=now();emergency();await active.closed;active=null;}
  const wait=async condition=>{
    const signal=AbortSignal.timeout(30000);
    while(!condition(latest()))await once(events,'message',{signal});
  };
  function observe(ws){
    const link={url:ws.url(),at:now(),sent:[],idle:[],worlds:[]};run.links.push(link);
    if(link.url!==`ws://${host}:${port}/flight`)run.errors.push('Unexpected socket '+link.url);
    ws.on('close',()=>link.close=now());
    ws.on('framesent',({payload})=>{
      if(typeof payload!=='string'){run.errors.push('Unexpected voice');return;}
      const {op,key,x,y,z,design,mode,raid}=JSON.parse(payload);link.sent.push({at:now(),op,key,x,y,z,design,mode,raid});
      if(op==='start'&&mode!=='solo')run.errors.push('Expected solo');
      events.emit('message');
    });
    ws.on('framereceived',({payload})=>{
      const {id,online,world,ui,status,paused}=JSON.parse(payload);
      if(status||online)run.errors.push(status||'Not solo');
      if(!world){link.idle.push(now());if(ui||id||paused)run.errors.push('Invalid idle');}
      else{
        const h=world.people.find(p=>p.id===id),s=world.ships.find(s=>s.id===h.ship);
        const {design,docked,throttle,cargo,gold,yaw,pitch}=s,{credits,kit,blade,gun,room,name}=h;
        link.worlds.push({at:now(),frame:world.frame,design,docked,room,credits,kit,blade,gun,throttle,cargo,gold,yaw,pitch,name,paused,tab:ui.tab});
      }
      events.emit('message');
    });
  }
  const press=k=>page.keyboard.press(k),shot=k=>page.screenshot({path:join(out,k+'.png')});
  const text=(id,needle)=>page.waitForFunction(([id,needle])=>document.getElementById(id).innerText.toLowerCase().includes(needle),[id,needle]);
  async function launch(design,raid=false){
    const link=latest(),first=link.worlds.length,offset=link.sent.length;
    await page.click(`[data-design="${design}"]`);await page.click(`[data-raid="${Number(raid)}"]`);
    const action=now();await page.click('#launch');await page.waitForSelector('#game:visible',{timeout:90000});
    await text('ownCode','hull '+designId(design));await text('berth','helm');
    await wait(l=>l.worlds.length>first&&l.sent.length>=offset+2);
    const start=link.sent[offset],move=link.sent[offset+1],state=link.worlds[first];
    assert(start.at>=action);assert.deepEqual([start.op,start.mode,start.design,start.raid],['start','solo',design,raid]);
    assert.deepEqual([move.op,move.x,move.y,move.z],['move',0,0,0]);
    assert.deepEqual([state.design,state.name,state.tab,state.room,state.docked,state.paused],[design,'Reembark',0,1,false,false]);
    assert.deepEqual([state.throttle,state.yaw,state.pitch,state.cargo,state.gold],[0,0,0,0,0]);
    const wallet=await page.innerText('#wallet');assert.match(wallet,new RegExp('^'+state.credits+' cr','i'));
    run.starts.push({action,design,raid,first,state,wallet,code:await page.innerText('#ownCode')});
    console.log('Solo',design,state.credits,state.kit,state.blade);return state;
  }
  async function fit(design,item){
    const start=await launch(design);assert.deepEqual([start.credits,start.kit,start.blade],[250,0,0]);
    await press('o');await wait(l=>l.worlds.at(-1).docked);await press('g');await wait(l=>l.worlds.at(-1).room===5);
    const choice=page.locator(`#choices button[data-key="buy:${item}"]`);
    await page.keyboard.down('w');try{await choice.waitFor({state:'visible'});}finally{await page.keyboard.up('w');}
    await choice.click();await wait(l=>l.worlds.at(-1).credits<250);
    const state=latest().worlds.at(-1);await text('wallet',state.credits+' cr');
    const bank=ledger(saves,design);assert.deepEqual([bank.design,bank.credits,bank.kit,bank.blade],[design,state.credits,state.kit,state.blade]);
    assert.deepEqual([bank.kit,bank.blade],item===4?[1,0]:[0,1]);return bank;
  }
  async function depart(){
    const link=latest(),idle=link.idle.length,offset=link.sent.length;
    await press('Escape');await page.click('#leave');await page.waitForSelector('#menu:visible');
    await wait(l=>l.idle.length>idle);const sent=link.sent.slice(offset);
    assert.equal(sent.filter(m=>m.op==='stop').length,1);assert.equal(sent.at(-1).op,'stop');
    assert.deepEqual(leases(saves),[]);assert(await page.isEnabled('#launch'));assert.equal(await page.locator('#reloadFlight').count(),0);
    run.departures.push({sent,idle:link.idle.at(-1),design:link.worlds.at(-1).design});
  }
  try{
    await boot();browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:[...target.flags,'--enable-webgl','--disable-gpu-shader-disk-cache','--mute-audio','--disable-audio-input','--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']});
    run.browser=browser.version();page=await browser.newPage({viewport:{width:960,height:600},serviceWorkers:'block',permissions:[]});page.setDefaultTimeout(25000);
    // A revalidated 304 has no response body to hash. Verify two actual payloads.
    const cdp=await page.context().newCDPSession(page);await cdp.send('Network.enable');
    await cdp.send('Network.setCacheDisabled',{cacheDisabled:true});run.scriptStatuses=[];
    page.on('websocket',observe);page.on('pageerror',e=>run.errors.push(String(e)));
    page.on('console',m=>{
      if(m.type()!=='error')return;
      if(target.early&&!active&&m.location().url===origin+'/'&&m.text()==='Failed to load resource: net::ERR_CONNECTION_REFUSED')return;
      run.errors.push(m.text());
    });
    page.on('response',async r=>{
      if(!r.ok()&&r.status()!==304)run.errors.push(r.url());
      if(r.url()===origin+'/flight.js')try{run.scriptStatuses.push(r.status());run.served.push(sha(await r.body()));}catch(e){run.errors.push(String(e));}
    });
    page.on('request',r=>{if(/^https?:/.test(r.url())&&!r.url().startsWith(origin+'/'))run.errors.push(r.url());});
    await page.goto(origin+'/');await page.waitForSelector('#launch:enabled');await wait(l=>l.idle.length>=1);
    await page.click('#menu .sound');for(let i=0;i<2;i++)await page.click('#menu .quality');
    assert.match(await page.innerText('#menu .quality'),/lean/i);assert.match(await page.innerText('#menu .sound'),/sound off/i);
    await page.fill('#callsign','Reembark');assert.deepEqual(latest().sent,[]);
    run.ghost=await fit(24,4);await depart();run.keel=await fit(2,5);await press('o');await text('berth','helm');
    await page.keyboard.down('w');await page.keyboard.down('ArrowRight');await wait(l=>l.worlds.at(-1).throttle>0&&l.sent.at(-1).z===1);
    assert(!active.child.killed&&active.child.exitCode===null);await stop();await page.waitForSelector('#reloadFlight');
    run.card={note:await page.innerText('#note'),info:await page.innerText('#recoveryInfo'),focus:await page.evaluate(()=>document.activeElement.id)};
    assert.equal(run.card.focus,'note');assert.match(run.card.info,/hull 02/i);assert.match(run.card.note,/disconnected/i);
    assert(await page.isDisabled('#launch')&&await page.isHidden('#game'));assert.equal(await page.locator('#reloadFlight').count(),1);await shot('solo-cut');
    if(target.early){
      // The real process is gone. A premature retry must fail as a fetch, not a navigation.
      const history=await page.evaluate(()=>window.history.length);
      const request=page.waitForEvent('requestfailed',r=>r.url()===origin+'/');
      await page.click('#reloadFlight',{noWaitAfter:true});
      const failed=await request;
      run.early={error:failed.failure().errorText,navigation:failed.isNavigationRequest()};
      assert.equal(run.early.navigation,false,'Lost the recovery card on a premature reload');
      assert.match(run.early.error,/CONNECTION_REFUSED/);
      await text('note','play.cmd');run.early.note=await page.innerText('#note');
      assert.equal(await page.innerText('#recoveryInfo'),run.card.info);
      assert.equal(await page.evaluate(()=>window.history.length),history);
      assert.equal(await page.evaluate(()=>document.activeElement.id),'note');
      assert(await page.isEnabled('#reloadFlight'));assert.equal(run.links.length,1);
      await shot('early-retry');
    }
    assert.deepEqual(leases(saves),[]);await boot();await page.waitForTimeout(1100);assert.equal(run.links.length,1);
    await press('Tab');assert.equal(await page.evaluate(()=>document.activeElement.id),'reloadFlight');
    run.reload=now();await Promise.all([page.waitForEvent('load'),page.click('#reloadFlight')]);await page.waitForSelector('#launch:enabled');
    await wait(l=>run.links.length===2&&l.idle.length>=2&&l.idle.at(-1)-l.idle[0]>=900);
    assert.deepEqual(latest().sent,[]);assert.equal(await page.inputValue('#callsign'),'Reembark');assert.match(await page.innerText('#menu .quality'),/lean/i);
    assert.match(await page.innerText('#menu .sound'),/sound off/i);assert.equal(await page.evaluate(()=>performance.getEntriesByType('navigation')[0].type),'reload');
    for(const bank of [run.ghost,run.keel]){
      const state=await launch(bank.design,true);assert.deepEqual([state.credits,state.kit,state.blade],[bank.credits,bank.kit,bank.blade]);
      await wait(l=>l.worlds.at(-1).frame-state.frame>=30);
      const sample=latest().worlds.slice(run.starts.at(-1).first);assert(sample.every(w=>w.design===bank.design&&!w.throttle&&!w.yaw&&!w.pitch));
      if(bank===run.ghost){await page.keyboard.up('w');await page.keyboard.up('ArrowRight');}
      await shot('restored-'+designId(bank.design));await depart();
      assert.deepEqual(ledger(saves,bank.design),bank);
    }
    run.files=readdirSync(saves).sort();assert.deepEqual(leases(saves),[]);assert.equal(run.links.length,2);
    assert.deepEqual(run.scriptStatuses,[200,200]);assert.deepEqual(run.served,[target.meta.bundleHash,target.meta.bundleHash]);assert.deepEqual(run.errors,[]);
    assert.deepEqual(run.links.map(l=>l.sent.filter(x=>x.op==='start').map(x=>x.design)),[[24,2],[24,2]]);
    assert.deepEqual(run.links.map(l=>l.sent.filter(x=>x.op==='stop').length),[1,2]);run.complete=true;
  }catch(e){run.errors.push(String(e.stack));if(page&&!page.isClosed())await shot('solo-failure').catch(()=>{});throw e;}
  finally{
    try{await browser?.close();run.closed=!browser?.isConnected();}
    finally{await stop();process.off('exit',emergency);run.free=await free();run.released=existsSync(saves)&&leases(saves).length===0;
      writeFileSync(join(out,'solo.json'),JSON.stringify(run,null,2)+'\n',{flag:'wx'});}
  }
  assert(run.closed&&run.released&&run.free&&run.complete);assert.deepEqual(run.errors,[]);
  return {sha256:sha(readFileSync(join(out,'solo.json'))),starts:run.starts.map(s=>s.design),card:run.card,free:run.free,released:run.released};
}
