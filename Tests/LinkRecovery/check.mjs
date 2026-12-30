// From project root: node --test Tests/LinkRecovery/check.mjs
// Offline Chromium: real menu, HUD, controller and Foley; no HTTP server or game process.
import assert from 'node:assert/strict';
import {before, after, test} from 'node:test';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {mkdirSync, mkdtempSync, rmSync} from 'node:fs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const play=join(root,'Playtest'), out=join(root,'Evidence','LinkRecovery');
const require=createRequire(join(play,'package.json'));
const origin='http://127.0.0.1:39189'; // Synthetic origin intercepted in the browser, never contacted.
let browser, temp, script, fullScript, pcm;
const errors=[];
before(async()=>{
  mkdirSync(out,{recursive:true}); temp=mkdtempSync(join(out,'temp-'));
  process.env.TMP=process.env.TEMP=process.env.TMPDIR=temp;
  const {chromium}=require('playwright-core'), {build}=require('esbuild');
  const options={absWorkingDir:play,bundle:true,write:false,format:'esm',platform:'browser',target:'chrome110',minify:true};
  // Also compile the unmodified renderer graph, without writing to a shared build.
  const full=await build({...options,entryPoints:['src/flight.js','src/pcm.js'],outdir:temp});
  fullScript=full.outputFiles.find(f=>f.path.endsWith('flight.js')).contents;
  pcm=full.outputFiles.find(f=>f.path.endsWith('pcm.js')).contents;
  console.log('Flight in-memory build:',full.outputFiles.map(f=>f.contents.length),'bytes');
  const app=await build({...options,entryPoints:['src/flight.js'],plugins:[{name:'no-gpu',setup(b){
    b.onLoad({filter:/[/\\]stage\.js$/},()=>({contents:`export class Ocean {
      prepare(){ return window.preparing; } reset(){} snapshot(){} draw(dt,track,aim){window.aim=aim;} resize(){} quality(){}
    }`}));
  }}]});
  script=app.outputFiles[0].contents;
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio','--use-fake-device-for-media-stream']});
});
after(async()=>{
  await browser?.close(); if(temp)rmSync(temp,{recursive:true,force:true});
  assert.deepEqual(errors,[]);
});
function resource(path,bundle){
  if(path==='/flight.js'||path==='/pcm.js')return {body:Buffer.from(path==='/flight.js'?bundle:pcm),contentType:'application/javascript'};
  if(path==='/')return {path:join(play,'src','index.html'),headers:{'Content-Security-Policy':
    "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self' blob: ws://127.0.0.1:39189; object-src 'none'; frame-ancestors 'none'; base-uri 'none'"}};
  if(['/style.css','/mark.svg'].includes(path))return {path:join(play,'src',path)};
  const font=path.match(/^\/fonts\/(cinzel|barlow-condensed|ibm-plex-mono)\.woff2$/)?.[1];
  if(font)return {path:join(play,'node_modules/@fontsource',font,'files',`${font}-latin-${font==='ibm-plex-mono'?400:600}-normal.woff2`)};
  if(/^\/(cards\/\d\d\.jpg|fx\/[a-z]+\.wav)$/.test(path))return {path:join(root,'Unity/Assets/Resources',path.replace('/cards/','Cards/').replace('/fx/','Foley/'))};
  throw Error('Unexpected request: '+path);
}
async function offlinePage(t,bundle){
  const page=await browser.newPage({offline:true,serviceWorkers:'block',viewport:{width:1280,height:720}});
  t.after(()=>page.context().close());page.setDefaultTimeout(5000);
  page.on('pageerror',e=>errors.push(e.message));
  page.on('console',m=>{if(m.type()==='error'&&m.text()!=='No open berth')errors.push(m.text());});
  await page.route('**/*',route=>{
    const u=new URL(route.request().url());assert.equal(u.origin,origin);
    return route.fulfill(resource(u.pathname,bundle));
  });
  return page;
}
async function deck(t,refuse=false){
  const page=await offlinePage(t,script);
  await page.addInitScript(refuse=>{
    window.sent=[];window.sockets=0;
    // Real stream/track and PCM pipeline, but no device access or mic permission.
    const Audio=AudioContext;
    window.micRequests=0;window.voicePlays=0;
    navigator.mediaDevices.getUserMedia=async()=>{
      micRequests++;
      const synth=new Audio(), bus=synth.createMediaStreamDestination(), pulse=synth.createConstantSource();
      pulse.connect(bus);pulse.start();window.track=bus.stream.getAudioTracks()[0];
      await window.permission;return bus.stream;
    };
    window.AudioContext=class extends Audio {
      constructor(...args){super(...args);window.mixer=this;}
      createBuffer(channels,count,rate){
        if(rate===16000&&count===320)voicePlays++;
        return super.createBuffer(channels,count,rate);
      }
    };
    window.WebSocket=class {
      constructor(url){
        if(url!==`ws://${location.host}/flight`)throw Error('Unexpected socket');
        window.sockets++;window.link=this;this.readyState=0;
        queueMicrotask(()=>{if(refuse){this.close(1006);return;}this.readyState=1;this.onopen();});
      }
      send(data){sent.push(typeof data==='string'?JSON.parse(data):{voice:data.byteLength});}
      frame(data){this.onmessage({data:data instanceof ArrayBuffer?data:JSON.stringify(data)});}
      close(code=1000){this.readyState=3;this.onclose({code,wasClean:code===1000});}
    };
  },refuse);
  await page.goto(origin+'/'); if(!refuse)await page.waitForSelector('#launch:enabled');
  return page;
}
// Narrow Check-D helm fixture. Private roles and loss events are simulated, not network traces.
async function enter(page,mode='join'){
  await page.click(`[data-mode="${mode}"]`);
  if(mode!=='solo')await page.fill('#code','test-only-crew');
  await page.click('#launch'); await page.waitForFunction(()=>sent.at(-1)?.op==='start');
  await page.evaluate(mode=>{
    const hand={id:1,name:'Kit',ship:1,room:1,rank:2,hp:240,tank:30,credits:250};
    const ship={id:1,design:2,name:'Keelwing',p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1},mode:0,hull:100,air:100,pressure:100,throttle:0,ammo:70,flares:6,special:0,cargo:0,gold:0};
    const ui={room:1,tab:0,rankName:'Captain',roomName:'Helm',speed:0,sail:1,hpMax:240,tankMax:30,warning:'',tip:'',port:ship.p,items:[]};
    link.frame({id:1,version:1,online:mode!=='solo',host:mode!=='join',ui,world:{frame:1,people:[hand],ships:[ship],nodes:[],events:[],holes:[]}});
  },mode);
  await page.waitForSelector('#game:visible');
}

async function capture(p,name){
  await p.evaluate(async()=>{
    await document.fonts.ready;await document.getElementById('portrait').decode();
    await Promise.all(document.getElementById('portrait').getAnimations().map(a=>a.finished));
  });
  const fit=await p.evaluate(()=>{
    const box=sel=>document.querySelector(sel).getBoundingClientRect();
    const panel=box('.manifest'),button=box('#reloadFlight');
    return panel.top>=box('header').bottom&&panel.bottom<=box('#selection').top&&
      document.elementFromPoint(button.x+button.width/2,button.y+button.height/2)?.id==='reloadFlight';
  });
  assert(fit,'recovery panel or action obscured');
  await p.screenshot({path:join(out,name+'.png')});
}

test('private bridge loss offers one manual reload to a clean menu, not a restored berth',async t=>{
  const p=await deck(t);await p.fill('#callsign','Harrier');await p.click('#menu .quality');await enter(p);
  const quality=await p.textContent('#menu .quality');
  await p.evaluate(()=>link.close(1006));
  assert(await p.isVisible('#menu')&&await p.isHidden('#game')&&await p.isDisabled('#launch'));
  const reload=p.getByRole('button',{name:/reload/i});
  assert.equal(await reload.count(),1,'no reload action for the dead bridge');
  assert.equal(await reload.getAttribute('type'),'button');
  const message=await p.locator('#commission').innerText();
  assert.match(message,/local flight deck/i);assert.match(message,/private match.+not saved/i);
  assert.match(message,/callsign.+settings/i);
  assert.match(message,/join crew/i);assert.match(message,/PLAY\.cmd/i);
  assert.equal(await p.evaluate(()=>sockets),1);
  assert.equal(await p.inputValue('#code'),'');
  assert(!await p.evaluate(()=>JSON.stringify(localStorage).includes('test-only-crew')));
  await capture(p,'Join');
  await Promise.all([p.waitForEvent('load'),reload.click()]);
  await p.waitForSelector('#launch:enabled');
  assert.equal(await reload.count(),0);assert.equal(await p.inputValue('#code'),'');
  assert.equal(await p.inputValue('#callsign'),'Harrier');assert.equal(await p.textContent('#menu .quality'),quality);
  assert.deepEqual(await p.evaluate(()=>sent),[]);
  assert.equal(await p.evaluate(()=>performance.getEntriesByType('navigation')[0].type),'reload');
});

test('a failed restart check keeps the recovery card and a single keyboard retry',async t=>{
  const p=await deck(t);await p.click('[data-design="24"]');await enter(p,'solo');
  await p.evaluate(()=>link.close(1006));
  const before=await p.innerText('#recoveryInfo'),history=await p.evaluate(()=>window.history.length);
  const requests=[];
  await p.route(origin+'/',route=>{
    requests.push(route.request().isNavigationRequest());
    return route.fulfill({status:200,contentType:'text/html',body:'Waiting for the game to start'});
  },{times:1});
  await p.keyboard.press('Tab');await p.keyboard.press('Enter');
  await p.waitForFunction(()=>document.querySelector('#reloadFlight:not(:disabled)')||!document.getElementById('menu'));
  assert.deepEqual(requests,[false],'Do not navigate away from recovery on a reused port');
  assert.equal(await p.innerText('#recoveryInfo'),before);assert.match(await p.innerText('#note'),/PLAY\.cmd/);
  assert.equal(await p.evaluate(()=>window.history.length),history);
  assert.equal(await p.evaluate(()=>sockets),1);
  await Promise.all([p.waitForEvent('load'),p.click('#reloadFlight')]);
  await p.waitForSelector('#launch:enabled');assert.deepEqual(await p.evaluate(()=>sent),[]);
});

test('loading traps focus, ignores held Enter and accepts a deliberate Escape',async t=>{
  const p=await deck(t);await p.focus('#launch');await p.keyboard.down('Enter');
  await p.waitForFunction(()=>sent.some(m=>m.op==='start'));
  const onCancel=()=>p.locator('#loading button:focus').count();assert.equal(await onCancel(),1);
  await p.keyboard.down('Enter');await p.keyboard.up('Enter');
  for(const key of ['Tab','Shift+Tab']){await p.keyboard.press(key);assert.equal(await onCancel(),1);}
  await p.keyboard.press('Escape');await p.waitForSelector('#loading',{state:'hidden'});
  assert.equal(await p.evaluate(()=>document.activeElement.id),'launch');
  assert.deepEqual(await p.evaluate(()=>sent.map(m=>m.op)),['start','stop']);
});

test('a host can start a new private match, not restore the old one',async t=>{
  const p=await deck(t);await enter(p,'host');await p.keyboard.press('Escape');
  assert(await p.isVisible('#pause'));await p.evaluate(()=>link.close(1006));
  assert(await p.isHidden('#pause'));const text=await p.locator('#commission').innerText();
  assert.match(text,/private match.+not saved/i);assert.match(text,/host match.+new/i);
  assert.doesNotMatch(text,/join crew|berth/i);
});

test('solo explains the last successful per-design port save, not a checkpoint',async t=>{
  const p=await deck(t);await p.click('[data-design="24"]');await enter(p,'solo');
  await p.evaluate(()=>link.close(1006));
  const text=await p.locator('#commission').innerText();
  for(const term of [/last successful/i,/port|Anchorage/i,/24/,/credits/i,/equipment/i,/contract/i,/not.+cargo.+position/i])assert.match(text,term);
  assert.doesNotMatch(text,/private match|rejoin/i);
  await p.setViewportSize({width:810,height:960});await capture(p,'Solo');
});

test('a cleanly closed bridge at the menu offers reload without claiming a match was lost',async t=>{
  const p=await deck(t);await p.click('[data-mode="join"]');await p.evaluate(()=>link.close(1000));
  assert.match(await p.innerText('#note'),/closed/i);
  assert.doesNotMatch(await p.innerText('#commission'),/berth|cargo|private match/i);
  assert(await p.isVisible('#reloadFlight'));assert.deepEqual(await p.evaluate(()=>sent),[]);
});

test('loss with D/E/W, trim and live V held stops capture, queued playback and late frames',async t=>{
  const p=await deck(t);await enter(p);
  for(const key of ['d','e','w','ArrowRight','v'])await p.keyboard.down(key);
  await p.waitForFunction(()=>aim.x>0&&sent.some(m=>m.x===1&&m.y===1&&m.z===1)&&sent.some(m=>m.voice===641));
  const before=await p.evaluate(()=>{
    link.frame(new ArrayBuffer(652));
    const count=sent.length;link.close(1006);return count;
  });
  assert.deepEqual(await p.evaluate(()=>[track.readyState,aim.x,aim.y,voicePlays]),['ended',0,0,1]);
  await p.evaluate(()=>link.frame(new ArrayBuffer(652)));
  await p.keyboard.up('v');await p.keyboard.down('v');await p.keyboard.press('Space');
  await p.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
  assert.deepEqual(await p.evaluate(()=>[voicePlays,micRequests,sent.length,sockets,mixer.state]),[1,1,before,1,'closed']);
});

test('permission granted after disconnect disposes of the late track without transmitting',async t=>{
  const p=await deck(t);await enter(p);
  await p.evaluate(()=>{window.permission=new Promise(resolve=>window.grant=resolve);});
  await p.keyboard.down('v');await p.waitForFunction(()=>window.track?.readyState==='live');
  await p.evaluate(()=>{link.close(1006);grant();});
  await p.waitForFunction(()=>track.readyState==='ended');
  assert(!await p.evaluate(()=>sent.some(m=>m.voice)));
});

test('a refused initial bridge offers retry without inventing a lost session',async t=>{
  const p=await deck(t,true);
  assert.match(await p.innerText('#note'),/unavailable|could not connect/i);
  assert(await p.isVisible('#reloadFlight')&&await p.isDisabled('#launch'));
  assert.doesNotMatch(await p.innerText('#commission'),/berth|cargo|private match/i);
  assert.deepEqual(await p.evaluate(()=>[sent,sockets]),[[],1]);
});

test('error then close cancels pending preparation exactly once; stale callbacks cannot restart it',async t=>{
  const p=await deck(t);
  await p.evaluate(()=>{window.preparing=new Promise(resolve=>window.ready=resolve);});
  await p.click('#launch');await p.waitForSelector('#loading');
  await p.evaluate(()=>link.onerror?.(new Event('error')));
  assert(await p.isHidden('#loading')&&await p.isDisabled('#launch'));
  await p.evaluate(()=>{link.close(1006);link.onopen();ready();});
  assert.equal(await p.locator('#reloadFlight').count(),1);
  assert(await p.isDisabled('#launch'));assert.deepEqual(await p.evaluate(()=>[sent,sockets]),[[],1]);
});

test('leaving the page deliberately ends input and mic without prompting or reconnecting',async t=>{
  const p=await deck(t);await enter(p);await p.keyboard.down('w');await p.keyboard.down('v');
  await p.waitForFunction(()=>sent.some(m=>m.z===1)&&sent.some(m=>m.voice));
  await p.evaluate(()=>dispatchEvent(new PageTransitionEvent('pagehide',{persisted:false})));
  assert.deepEqual(await p.evaluate(()=>[track.readyState,link.readyState,sockets]),['ended',3,1]);
  assert.equal(await p.locator('#reloadFlight').count(),0);
});

test('a page restored from browser history cannot resume voice or auto-rejoin',async t=>{
  const p=await deck(t);await enter(p);
  await p.evaluate(()=>{
    dispatchEvent(new PageTransitionEvent('pagehide',{persisted:true}));
    dispatchEvent(new PageTransitionEvent('pageshow',{persisted:true}));
  });
  assert(await p.isVisible('#reloadFlight')&&await p.isDisabled('#launch'));
  assert.deepEqual(await p.evaluate(()=>[link.readyState,sockets,sent.filter(m=>m.op==='start').length]),[3,1,1]);
});

test('join rejection and remote host departure keep the bridge live for an explicit retry',async t=>{
  const p=await deck(t);await p.click('[data-mode="join"]');await p.fill('#code','test-only-crew');
  await p.click('#launch');await p.waitForFunction(()=>sent.at(-1)?.op==='start');
  await p.evaluate(()=>link.frame({version:1,status:'No open berth',online:true,world:null}));
  assert.equal(await p.innerText('#note'),'No open berth');assert(await p.isEnabled('#launch'));
  assert.equal(await p.inputValue('#code'),'test-only-crew');assert.equal(await p.locator('#reloadFlight').count(),0);
  await enter(p);for(const key of ['w','ArrowRight','v'])await p.keyboard.down(key);
  await p.waitForFunction(()=>aim.x>0&&sent.some(m=>m.voice));
  await p.evaluate(()=>{
    link.frame({version:2,online:true,world:null,notice:'Disconnected from captain'});
    link.frame(new ArrayBuffer(652));
  });
  assert.equal(await p.innerText('#note'),'Disconnected from captain');assert(await p.isEnabled('#launch'));
  assert.equal(await p.locator('#reloadFlight').count(),0);
  const neutral={op:'move',x:0,y:0,z:0};
  assert.deepEqual(await p.evaluate(()=>sent.slice(-2)),[neutral,{op:'stop'}]);
  assert.deepEqual(await p.evaluate(()=>[track.readyState,voicePlays,aim.x,aim.y]),['ended',0,0,0]);
  await enter(p);await p.waitForFunction(()=>sent.at(-1).op==='move');
  assert.deepEqual(await p.evaluate(()=>[sockets,sent.at(-1),micRequests]),[1,neutral,1]);
  await p.evaluate(()=>link.frame({version:3,online:true,world:null}));
  assert.match(await p.innerText('#note'),/connection ended/i);
  assert.doesNotMatch(await p.innerText('#note'),/reclaim|restore/i);
  assert(await p.isEnabled('#launch'));
});

test('cancel and End hosted match stay on the live bridge with no recovery card',async t=>{
  const p=await deck(t);await p.click('[data-mode="host"]');await p.fill('#code','test-only-crew');
  await p.click('#launch');await p.waitForFunction(()=>sent.at(-1)?.op==='start');
  await p.click('#loading [data-ui="leave"]');assert(await p.isEnabled('#launch'));
  await enter(p,'host');await p.keyboard.press('Escape');await p.click('#leave');
  assert(await p.isVisible('#menu')&&await p.isEnabled('#launch'));
  assert.equal(await p.locator('#reloadFlight').count(),0);
  assert.deepEqual(await p.evaluate(()=>[link.readyState,sockets,sent.filter(m=>m.op==='stop').length]),[1,1,2]);
});

test('recovery stays actionable by keyboard after a failed fullscreen request',async t=>{
  const p=await deck(t);await enter(p);
  await p.keyboard.down('Enter');
  await p.evaluate(()=>{
    document.documentElement.requestFullscreen=()=>Promise.reject(Error('Denied'));
    link.close(1006);
  });
  await p.keyboard.down('Enter');await p.keyboard.up('Enter');
  assert.equal(await p.evaluate(()=>document.activeElement.id),'note');
  await p.keyboard.press('Tab');assert.equal(await p.evaluate(()=>document.activeElement.id),'reloadFlight');
  await p.click('#menu [data-ui="screen"]');
  assert.match(await p.innerText('#note'),/local flight deck/i);
  await p.click('#menu .sound');await p.click('#menu .sound');
  await p.focus('#reloadFlight');await Promise.all([p.waitForEvent('load'),p.keyboard.press('Enter')]);
  assert(await p.isEnabled('#launch'));assert.deepEqual(await p.evaluate(()=>sent),[]);
});

test('unmodified Flight bundle handles repeated bridge closures under the player CSP',async t=>{
  const p=await offlinePage(t,fullScript),links=[],sent=[];
  await p.routeWebSocket('**',ws=>{links.push(ws);ws.onMessage(m=>sent.push(m));});
  await p.goto(origin+'/');
  for(const code of [1001,1000]){
    await p.waitForSelector('#launch:enabled');const ws=links.at(-1);
    assert.equal(ws.url(),'ws://127.0.0.1:39189/flight');
    await ws.close({code,reason:'test-only'});await p.waitForSelector('#reloadFlight');
    assert(!((await p.innerText('#commission')).includes('test-only')));
    await Promise.all([p.waitForEvent('load'),p.click('#reloadFlight')]);
  }
  await p.waitForSelector('#launch:enabled');assert.equal(links.length,3);assert.deepEqual(sent,[]);
});
