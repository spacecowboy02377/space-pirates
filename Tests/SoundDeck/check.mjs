// node Tests/SoundDeck/check.mjs  — no host, no WebGL, no hardware AudioContext.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {join} from 'node:path';
import {mkdirSync,mkdtempSync,readdirSync,rmSync,writeFileSync} from 'node:fs';
import {root,input,hashes,tapes,provenance} from './inputs.mjs';
import {install,stage} from './offline.mjs';

const out=join(root,'Evidence/SoundDeck');mkdirSync(out,{recursive:true});
const origin='https://sounddeck.invalid',files=new Map();
const put=(path,body,contentType)=>files.set('/'+path,{body,contentType});
const source=(name,type)=>put(name,input('Playtest/src/'+name),type);
for(const name of ['flight','audio','sampler','hud'])source(name+'.js','text/javascript');
source('index.html','text/html');source('style.css','text/css');source('mark.svg','image/svg+xml');
put('stage.js',stage,'text/javascript');
for(const id of ['02','05','10','24'])put('cards/'+id+'.jpg',input('Unity/Assets/Resources/Cards/'+id+'.jpg'),'image/jpeg');
for(const [name,w] of [['cinzel',600],['barlow-condensed',600],['ibm-plex-mono',400]]){
  const p=`Playtest/node_modules/@fontsource/${name}/files/${name}-latin-${w}-normal.woff2`;
  put(`fonts/${name}.woff2`,input(p),'font/woff2');
}
const bank='Unity/Assets/Resources/Foley';
const clips=readdirSync(join(root,bank)).filter(n=>n.endsWith('.wav')).sort();assert.equal(clips.length,20);
for(const name of clips)put('fx/'+name,input(bank+'/'+name),'audio/wav');
put('tapes.json',JSON.stringify(tapes),'application/json');

async function run(browser,rate){
  const context=await browser.newContext({offline:true,serviceWorkers:'block',permissions:[],viewport:{width:1280,height:800}});
  const errors=[];
  await context.addInitScript(install,{rate});
  await context.route('**/*',async route=>{
    const url=new URL(route.request().url()),file=files.get(url.pathname);
    if(url.origin!==origin||!file){errors.push(`Unexpected request: ${url}`);return route.abort();}
    await route.fulfill({...file,headers:{'Permissions-Policy':'microphone=(), camera=(), geolocation=()',
      'Content-Security-Policy':"default-src 'self'; style-src 'self' 'unsafe-inline'; media-src 'none'; worker-src 'none'; frame-src 'none'"}});
  });
  const page=await context.newPage();page.setDefaultTimeout(6500);
  const cdp=await context.newCDPSession(page);
  page.on('pageerror',e=>errors.push(String(e)));page.on('websocket',()=>errors.push('real WebSocket'));
  page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
  const ev=(fn,arg)=>page.evaluate(fn,arg),click=q=>page.locator(q).click(),key=k=>page.keyboard.press(k);
  const to=t=>ev(t=>deck.to(t),t),packet=(name,i,paused=false)=>ev(x=>deck.packet(...x),[name,i,paused]);
  const play=(name,from,last,t,stride=1)=>ev(x=>deck.run(...x),[name,from,last,t,stride]);
  const finish=windows=>ev(x=>deck.finish(x),windows);
  async function settings(mute){
    const ui=await ev(()=>({stored:localStorage.getItem('sc-muted'),labels:[...document.querySelectorAll('.sound')].map(n=>n.textContent),
      sliders:document.querySelectorAll('#menu input[type=range],#pause input[type=range]').length}));
    assert.equal(ui.stored,mute?'1':'0');assert.deepEqual(ui.labels,Array(2).fill(mute?'Sound off':'Sound on'));
    return ui;
  }
  async function load(seconds){
    await page.reload();await page.waitForSelector('#launch:enabled');
    await ev(async s=>{deck.seconds=s;deck.tapes=await (await fetch('tapes.json')).json();},seconds);
  }
  async function launch(name){
    await click('#launch');await page.waitForFunction(()=>deck.requests.at(-1)==='start');
    const count=await ev(()=>deck.plays.length);
    await packet(name,0);
    const boot=await ev(n=>({voices:deck.plays.slice(n).map(p=>p.name),master:deck.mix.master.gain.value,
      loops:Object.keys(deck.mix.bus),active:!document.querySelector('#game').hidden}),count);
    assert(boot.active);assert.deepEqual(boot.voices,['wind','engine'],'history replay on first frame');
    assert.deepEqual(boot.loops,['wind','engine']);return boot.master;
  }
  async function leave(){
    await key('Escape');await click('#leave');
    assert(await ev(()=>deck.requests.at(-1)==='stop'&&!document.querySelector('#menu').hidden));
  }
  async function checkpoint(){
    await cdp.send('HeapProfiler.collectGarbage');await cdp.send('HeapProfiler.collectGarbage');
    const row=await ev(()=>deck.gcView());
    assert.equal(row.loops+row.effects+Number(row.alert),0,'Foley retained an active voice');
    assert.equal(row.started,row.ended,'unended source after leaving');return row;
  }
  async function sweep(off){
    await load(10);const stored=await settings(off),gain=await launch('packed');
    assert(Math.abs(gain-(off?0:.67))<1e-5);
    const battle=await play('packed',1,79,1/30);
    await to(3.6);await key('KeyI');assert(await ev(()=>deck.requests.at(-1)==='tab:2'));
    // Supplemental bank coverage only — these calls aren't claimed as combat events.
    await ev(async()=>{
      let i=0;
      for(const k of Object.keys(deck.mix.buffers).sort())if(!['engine','wind'].includes(k)){
        await deck.to(4+i++*.19);if(!deck.mix.play(k,.46))throw Error('bank coverage refused '+k);
      }
    });
    await to(9);await leave();await to(9.6);
    const result=await finish({combat:[0,3.5],ui:[3.6,3.74],allBank:[4,8.95],left:[9.1,9.9]});
    assert.deepEqual(result.bank,clips.map(n=>n.slice(0,-4)));assert.deepEqual(result.played,result.bank);
    assert.equal(result.meters.left.nonzero,0);assert.equal(result.meters.whole.nonzero===0,off);
    if(!off)for(const k of ['combat','ui','allBank'])assert(result.meters[k].peakDb>-40&&result.meters[k].nonzero>0,k);
    assert.equal(result.starts,result.ended);assert.equal(result.meters.whole.clipped,0);
    if(!off)assert(result.meters.whole.approx4xDb<0&&result.meters.combat.approx4xDb<0);
    assert.deepEqual(result.unexpected,[]);return {stored,gain,battle,...result};
  }
  try{
    await page.goto(origin+'/index.html');await page.waitForSelector('#launch:enabled');
    const initial=await settings(false);
    await click('#menu .sound');await settings(true);
    const coldMuted=await sweep(true);
    await click('#menu .sound');await settings(false);
    const coldOn=await sweep(false);
    assert.deepEqual(coldOn.battle,coldMuted.battle);
    assert.equal(coldOn.maxFx,8);assert(coldOn.maxDry<=1.00001);
    await load(63);await settings(false);
    const windows={},runs={},checks=[],views={};
    // Mute mid-volley. Resume into continuing packets, then hold the same solo
    // frame through a second pause and confirm fresh events resume exactly once.
    await launch('packed');runs.preMute=await play('packed',1,15,1/30);
    await key('Escape');await click('#pause .sound');await settings(true);
    await click('#pause .quality');await settings(true);await click('#pause [data-ui=pause]');
    runs.whileMuted=await play('packed',16,60,16/30);
    await key('Escape');await click('#pause .sound');await settings(false);await click('#pause [data-ui=pause]');
    runs.afterUnmute=await play('packed',61,67,61/30);
    await key('Escape');const beforePause=await ev(()=>deck.starts);
    for(const t of [2.3,3.3,4.3,5.3]){await to(t);await packet('packed',67,true);}
    await click('#pause [data-ui=pause]');await packet('packed',67);
    assert.equal(await ev(()=>deck.starts),beforePause,'duplicate event at pause/resume');
    runs.afterResume=await play('packed',68,79,5.34);
    await to(5.78);await leave();await to(6.4);checks.push(await checkpoint());
    Object.assign(windows,{preMute:[.1,.5],fade:[.5,1],mutedUnderFire:[1,1.99],unmuted:[2.05,2.3],
      pausedBed:[3.7,5.29],resume:[5.35,5.75],left1:[5.88,6.39]});

    // Two recorded World.Act room snapshots at the very same frame and throttle.
    await click('[data-design="24"]');await launch('rooms');await to(7.9);
    const bed=()=>ev(()=>({wind:deck.mix.bus.wind.v.gain.value,engine:deck.mix.bus.engine.v.gain.value,hz:deck.mix.bus.wind.tone.frequency.value}));
    views.helm=await bed();await key('Digit2');assert(await ev(()=>deck.requests.at(-1)==='cabin'));
    await packet('rooms',1);await to(9.4);views.cabin=await bed();
    await key('Digit1');assert(await ev(()=>deck.requests.at(-1)==='helm'));await packet('rooms',0);
    await to(10.9);views.helmAgain=await bed();await key('Digit2');await packet('rooms',1);
    runs.repair=await play('repair',0,tapes.repair.length-1,11);
    await to(15);await leave();await to(15.6);checks.push(await checkpoint());
    Object.assign(windows,{helm:[6.95,7.89],cabinBed:[8.45,9.39],helmAgain:[9.95,10.89],
      lowBell:[11.6,12.25],seal:[13.57,14.07],left2:[15.1,15.59]});

    await click('[data-design="2"]');
    for(const [name,t] of [['gun',15.6],['cabin',18.4],['vacuum',21.2]]){
      await launch(name);await to(t+1);const beds=await bed();
      const cues=await ev(n=>{const i=deck.plays.length;deck.packet(n,1);return deck.plays.slice(i);},name);
      assert.deepEqual(cues.map(c=>c.name),['tear','impact']);views[name+'Hit']={beds,cues};
      await to(t+2);await leave();await to(t+2.8);
      windows[name+'Idle']=[t+.4,t+.99];windows[name+'Strike']=[t+1,t+1.62];windows['left'+name]=[t+2.1,t+2.78];
    }
    await launch('critical');runs.critical=await play('critical',1,79,24+1/30);
    await to(26.8);await leave();await to(27.4);checks.push(await checkpoint());
    windows.critical=[24,26.8];windows.leftCritical=[26.9,27.39];
    await click('[data-design="24"]');await launch('loss');runs.loss=await play('loss',1,1,27.4+1/30);
    await to(29.4);await leave();await to(30);windows.loss=[27.43,28.7];windows.lossSettled=[28.95,29.39];

    await click('[data-design="2"]');
    for(let i=0;i<8;i++){
      const t=30+i*1.55,name=i%2?'range':'packed';
      await launch(name);runs['cycle'+i]=await play(name,3,30,t+.1,3);
      assert(await ev(()=>deck.mix.effects.size>0),'leave must interrupt a live burst');
      await leave();await to(t+1.55);checks.push(await checkpoint());
      windows['cycle'+i]=[t,t+1];windows['leftCycle'+i]=[t+1.1,t+1.54];
    }
    // The real 12-hull split -> new IDs -> rescue packet sequence. On the
    // large frame gap, do not render old explosions or the backlog of docks.
    await launch('rescue');runs.split=await play('rescue',1,1,42.8);
    assert(runs.split.kinds.explosion>0);await to(42.4+164/30);
    const preRescue=await ev(()=>deck.starts);await packet('rescue',2);
    assert.equal(await ev(()=>deck.starts),preRescue);await to(48.8);
    await leave();await to(49.4);checks.push(await checkpoint());
    Object.assign(windows,{split:[42.8,44.7],wreckQuiet:[45,47.8],rescuedBed:[48.33,48.79],leftRescue:[48.9,49.39]});

    await launch('gunShot');await to(49.9);await key('Space');
    assert(await ev(()=>deck.inputs.includes('Space')&&deck.requests.at(-1)==='primary'));
    const trigger=await ev(()=>deck.plays.length);
    for(let i=1;i<tapes.gunShot.length;i++){
      if(i>1)await to(49.9+(i-1)/10);
      await packet('gunShot',i);await packet('gunShot',i);
    }
    views.gunShot=await ev(n=>deck.plays.slice(n),trigger);
    assert.deepEqual(views.gunShot.map(p=>p.name),['cannon','breach','impact']);
    await to(52);await leave();await to(52.6);checks.push(await checkpoint());
    Object.assign(windows,{battery:[49.9,50.65],sweptImpact:[51,51.65],leftBattery:[52.1,52.59]});
    await to(56);await launch('noBell');runs.noBell=await play('noBell',1,79,56+1/30);
    assert.deepEqual({...runs.noBell.kinds,alarm:1},runs.critical.kinds);assert(!runs.noBell.kinds.alarm);
    await to(58.8);await leave();await to(59.6);checks.push(await checkpoint());
    windows.noBell=[56,58.8];windows.leftControl=[58.9,59.59];
    await launch('packed');runs.close=await play('packed',1,19,59.6+1/30);
    await ev(()=>deck.socket.onclose({code:1006}));await to(62);checks.push(await checkpoint());
    windows.disconnected=[60.4,62.9];
    const main=await finish(windows),m=main.meters;
    const result={rate,initial,coldMuted,coldOn,main,runs,views,checks,errors};
    writeFileSync(join(out,`mix-${rate}.json`),JSON.stringify(result,null,2)+'\n');
    assert.deepEqual(errors,[]);assert.deepEqual(main.unexpected,[]);assert.equal(main.contexts,1);
    assert.equal(main.closes,1);assert.equal(main.starts,main.ended);assert.equal(main.created.DynamicsCompressor,1);
    assert.equal(main.created.BufferSource,main.starts);assert.equal(main.created.Gain,main.starts+1);
    assert.equal(main.created.StereoPanner,main.starts);assert.equal(main.created.BiquadFilter,main.starts);
    assert(main.maxFx<=8&&main.maxDry<=1.00001);assert.equal(m.whole.clipped,0);assert(m.whole.approx4xDb<0);
    assert.equal(m.wreckQuiet.nonzero,0);assert(m.rescuedBed.nonzero>0);
    for(const key of ['battery','sweptImpact','split'])assert(m[key].nonzero>0&&m[key].peakDb>-45,key);
    assert(runs.whileMuted.kinds.cannon>0&&runs.whileMuted.kinds.bullet>0&&runs.afterResume.kinds.bullet>0);
    assert.equal(runs.repair.kinds.seal,1);assert.equal(runs.repair.kinds.alarm,1);
    assert.equal(runs.critical.kinds.alarm,1);assert.equal(runs.loss.kinds.alarm,1);
    const {before,during}=main.warning;
    assert(before.relativeDb===null||before.relativeDb<-40,`mismatched warning control: ${JSON.stringify(main.warning)}`);
    assert(during.differenceRmsDb!=null&&during.differenceRmsDb>-65,'missing warning at the output');
    assert.equal(m.lossSettled.nonzero,0);assert.equal(m.disconnected.nonzero,0);
    assert(m.mutedUnderFire.nonzero===0||m.mutedUnderFire.peakDb<-100,'audible after 500 ms mute settle');
    for(const [k,v] of Object.entries(m))if(k.startsWith('left'))assert.equal(v.nonzero,0,k);
    for(const k of ['preMute','unmuted','resume','seal','lowBell','loss','critical'])assert(m[k].nonzero&&m[k].peakDb>-55,k);
    assert(views.helm.hz>views.cabin.hz*3&&Math.abs(views.helm.hz-views.helmAgain.hz)<2);
    assert(m.cabinBed.rmsDb<m.helm.rmsDb&&m.cabinBed.rmsDb<m.helmAgain.rmsDb);
    assert(m.vacuumIdle.rmsDb<m.cabinIdle.rmsDb-8&&m.vacuumStrike.rmsDb<m.cabinStrike.rmsDb-2);
    assert(m.gunStrike.rmsDb>m.cabinStrike.rmsDb&&m.vacuumStrike.rmsDb>m.vacuumIdle.rmsDb+10);
    assert(views.gunHit.cues[1].hz>views.cabinHit.cues[1].hz&&views.cabinHit.cues[1].hz>views.vacuumHit.cues[1].hz);
    for(const c of checks)assert.deepEqual(c.refs,{Gain:1,DynamicsCompressor:1},'per-effect nodes retained after GC');
    console.log(rate,'PASS',JSON.stringify({starts:main.starts,peak:m.whole.peakDb,combat:coldOn.meters.combat,
      warning:main.warning,muted:m.mutedUnderFire,launches:main.resumes,checks:checks.length,retained:checks.at(-1).refs}));
  }finally{await context.close();if(errors.length)console.error(errors);}
}

const tmp=mkdtempSync(join(out,'isolated-'));process.env.TMP=process.env.TEMP=process.env.TMPDIR=tmp;
let browser;
try{
  const {chromium}=createRequire(join(root,'Playtest/package.json'))('playwright-core');
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND','--disable-audio-input',
      '--disable-audio-output','--mute-audio','--disable-gpu','--disable-webgl','--disable-breakpad','--disable-crash-reporter']});
  console.log('Chrome',browser.version(),provenance);
  for(const rate of [48000,44100])await run(browser,rate);
  writeFileSync(join(out,'inputs.json'),JSON.stringify({browser:browser.version(),node:process.version,provenance,sha256:hashes},null,2)+'\n');
}finally{await browser?.close();rmSync(tmp,{recursive:true,force:true,maxRetries:4,retryDelay:100});}
