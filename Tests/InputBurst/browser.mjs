// Real offline Chromium. In-memory bundle, local Stage-J assets, stdin-only Bridge, no listener or devices.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {createInterface} from 'node:readline';
import {createRequire} from 'node:module';
import {join,resolve} from 'node:path';
const require=createRequire(resolve('Playtest/package.json'));
const {build}=require('esbuild'),{chromium}=require('playwright-core');
const src=resolve('Playtest/src'),origin='http://input.invalid',site=process.argv[3];
const script=(await build({absWorkingDir:src,entryPoints:['flight.js'],bundle:true,format:'esm',write:false,minify:true})).outputFiles[0].contents;
const proc=spawn('dotnet',[process.argv[2]],{stdio:['pipe','pipe','inherit']});
const done=once(proc,'exit'),inbox=createInterface({input:proc.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
async function dispatch(packets,ticks=0){
  proc.stdin.write(JSON.stringify({packets,ticks})+'\n');
  const line=await inbox.next();assert(!line.done);return JSON.parse(line.value);
}
async function test(browser,fault,kind,hint,recover){
  const page=await browser.newPage({offline:true,serviceWorkers:'block',viewport:{width:1280,height:720}});
  page.setDefaultTimeout(35000);
  let failed=true,hits=0;
  const errors=[];
  page.on('pageerror',err=>errors.push(err.message));
  try{
    await page.route('**/*',async route=>{
      const url=new URL(route.request().url());assert.equal(url.origin,origin);
      const path=url.pathname.slice(1)||'index.html';assert.match(path,/^(?:[a-zA-Z0-9_-]+\/)*[a-zA-Z0-9_-]+\.[a-z0-9]+$/);
      if(path===fault&&failed){
        hits++;
        if(kind==='abort')return route.abort('failed');
        if(kind==='404')return route.fulfill({status:404,body:''});
        return route.fulfill({status:200,body:'invalid asset'});
      }
      if(path==='flight.js')return route.fulfill({contentType:'application/javascript',body:Buffer.from(script)});
      await route.fulfill({path:join(['index.html','style.css','mark.svg'].includes(path)?src:site,path)});
    });
    await page.addInitScript(()=>{
      localStorage.setItem('sc-quality','0');
      window.sent=[];window.untrusted=0;
      for(const name of ['keydown','keyup'])addEventListener(name,e=>{if(!e.isTrusted)untrusted++;});
      window.WebSocket=class {
        constructor(){this.readyState=1;window.link=this;queueMicrotask(()=>this.onopen());}
        send(data){sent.push(JSON.parse(data));}
        close(code=1006){this.readyState=3;this.onclose({code});}
      };
    });
    const take=()=>page.evaluate(()=>sent.splice(0));
    const feed=view=>page.evaluate(v=>link.onmessage({data:JSON.stringify(v)}),view);
    await page.goto(origin);assert.equal(await page.evaluate(()=>navigator.onLine),false);
    await page.locator('#launch').click();await page.locator('#note.bad').waitFor();
    const note=await page.innerText('#note');console.log(kind,fault,note);
    assert.equal(note,hint);assert.equal(hits,fault?1:0);
    assert.deepEqual((await take()).map(m=>m.op),['stop']);
    assert(await page.isVisible('#menu')&&await page.isHidden('#loading')&&await page.isHidden('#game'));
    assert(await page.isEnabled('#launch'));
    if(recover){
      failed=false;
      if(recover==='reload')await page.reload();
      await page.locator('#launch').click();await page.waitForFunction(()=>sent.some(m=>m.op==='start'));
      const start=await take();assert.equal(start.length,1);assert.equal(start[0].mode,'solo');
      await feed((await dispatch(start)).view);
      await page.waitForFunction(()=>!document.getElementById('game').hidden&&Number(document.getElementById('sky').dataset.tris)>0);
      assert.equal(await page.evaluate(()=>document.activeElement.id),'sky');await take();
      const press=async(...keys)=>{for(const k of keys)await page.keyboard.press(k);return dispatch(await take());};
      const gun=await press('4','f');assert.equal(gun.view.ui.kind,1);assert.equal(gun.view.world.ships[0].focus,0);
      const deck=await press('2','e');assert.equal(deck.view.ui.room,2);assert.equal(deck.axes.y,0);
      await feed(deck.view);await page.keyboard.press('1');await page.keyboard.down('e');
      const helm=await dispatch(await take());assert.equal(helm.axes.y,1);
      await page.keyboard.up('e');assert.equal((await dispatch(await take())).axes.y,0);
      assert.equal(await page.evaluate(()=>untrusted),0);
      await page.evaluate(()=>link.close());assert(await page.isVisible('#reloadFlight'));
      assert.equal(await page.evaluate(()=>document.activeElement.id),'note');
      assert.deepEqual(await take(),[]);await dispatch([{op:'stop'}]);
      console.log(recover,'→ rendered; trusted 4/F, 2/E, reverse 1/E, release, manual recovery passed');
    }
    assert.deepEqual(errors,[]);
  }finally{await page.context().close();}
}
const audio='Audio failed. Restore files and retry, or reload (F5).';
const fallback='Launch failed. Reload (F5) or re-extract the full game.';
const file=f=>`Could not load ${f}. Restore the files and retry.`;
try{
  for(const disabled of [true,false]){
    const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--disable-background-networking','--disable-component-update','--disable-sync','--host-resolver-rules=MAP * ~NOTFOUND',
        '--no-proxy-server','--mute-audio','--use-fake-device-for-media-stream',...(disabled?['--disable-webgl']:['--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader'])]});
    console.log('Chromium',browser.version());
    try{
      if(disabled)await test(browser,'','no WebGL','WebGL 2 failed. Enable graphics acceleration or try another browser.');
      else for(const args of [
        ['surface/Earth.png','abort',file('Earth.png')],['surface/Earth.png','corrupt',file('Earth.png'),'retry'],
        ['hull/02.glb','404',file('02.glb')],['surface/Sky.hdr','404',file('Sky.hdr')],['hull/deck.json','corrupt',fallback],
        ['fx/wind.wav','404',audio,'retry'],['fx/wind.wav','corrupt',audio,'reload']
      ])await test(browser,...args);
    }finally{await browser.close();}
  }
}finally{proc.stdin.end();assert.equal((await done)[0],0);}
