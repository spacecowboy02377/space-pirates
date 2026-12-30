// Reuse SoundDeck's native OfflineAudioContext and meter. All traffic is fulfilled
// from RAM, and the browser has no microphone permission or hardware audio graph.
import assert from 'node:assert/strict';
import {readFileSync,readdirSync} from 'node:fs';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {install} from '../SoundDeck/offline.mjs';

const {rows,quiet,blocks}=JSON.parse(readFileSync(0,'utf8'));
const root=fileURLToPath(new URL('../../',import.meta.url)),bank=join(root,'Unity/Assets/Resources/Foley');
const {chromium}=createRequire(join(root,'Playtest/package.json'))('playwright-core');
const origin='https://mixfix.invalid',files=new Map([['/',{body:'<!doctype html><title>MixFix</title>',contentType:'text/html'}]]);
for(const name of ['audio.js','sampler.js'])files.set('/'+name,{body:readFileSync(join(root,'Playtest/src',name)),contentType:'text/javascript'});
for(const name of readdirSync(bank).filter(n=>n.endsWith('.wav')))files.set('/fx/'+name,{body:readFileSync(join(bank,name)),contentType:'audio/wav'});

async function measure({scene,quiet,blocks}){
  const {Foley}=await import('./audio.js');
  const check=(v,why)=>{if(!v)throw Error(why);};
  const d=window.deck;d.observe(Foley);d.seconds=1.8;
  const impact=Math.round(scene.at(-1).time*1000),events=new Map();
  const at=t=>{if(!events.has(t))events.set(t,[]);return events.get(t);};
  for(const row of scene)at(Math.round(row.time*1000)).push(row);
  for(const [i,b] of blocks.entries())at(impact-40+Math.floor(i/2)*20).push(Uint8Array.from(atob(b.body),s=>s.charCodeAt(0)).buffer);
  const clock=[...events.keys()].sort((a,b)=>a-b);
  async function render(exclude){
    const mix=new Foley(()=>{throw Error('transmit');},()=>{throw Error('toast');});
    const count=d.starts-d.plays.length;d.render=null;
    await mix.begin();mix.start();
    const dispatch=({world:w,listener})=>{
      const h=w.people.find(p=>p.id===listener),s=w.ships.find(b=>b.id===h.ship);
      const update=()=>mix.update(w,s,h,{speed:Math.hypot(s.v.x,s.v.y,s.v.z),leaks:w.holes.filter(b=>b.ship===s.id&&b.open).length});
      update();const calls=d.starts;update();check(calls===d.starts,'duplicate packet replay');
    };
    let cut,alarm;
    for(const t of clock){
      if(t)await d.to(t/1000);
      for(const e of events.get(t)){
        if(e instanceof ArrayBuffer){
          if(exclude==='radio')continue;
          const id=new DataView(e).getInt32(0,true),prior=mix.radio.get(id)?.end;
          mix.hear(e);
          const talker=mix.radio.get(id),src=[...talker.blocks.keys()].at(-1);
          const raw=new Int16Array(e,12),data=src.buffer.getChannelData(0);
          check(data.length===320&&data.every((x,i)=>x===raw[i]/32768),'PCM mismatch');
          check(Math.abs(talker.end-(prior??mix.ctx.currentTime+.045)-.02)<1e-6,'radio clock');
        }
        else dispatch(e);
      }
      if(t===impact){
        cut=Math.round(mix.ctx.currentTime*d.rate);
        alarm=!!mix.alert;
        const port=[...mix.effects].filter(a=>a.pan<0);
        const missile=port.find(a=>a.name==='missile'),breach=port.find(a=>a.name==='breach');
        check(missile&&breach,'missing port cue in Web Audio');
        // After admission: silence just the selected source. Do not free a slot or
        // change reservations, pressure or any packet in the output comparison.
        if(exclude==='missile')missile.v.gain.value=0;
        if(exclude==='breach')breach.v.gain.value=0;
        if(exclude==='alarm')mix.alert.stop();
      }
    }
    const voiceStarts=d.starts-d.plays.length-count;
    check(voiceStarts===(exclude==='radio'?0:blocks.length),'radio admission changed');
    const t=impact/1000;
    await d.to(t+.26);
    // Close over scheduled speech, live effects and (where present) a warning.
    check(mix.effects.size>0,'quiet before reset');
    mix.hear(events.get(impact-40).at(-1));check(mix.radio.size>0,'no pending speech');
    mix.start();const n=d.starts;dispatch(quiet);
    check(d.starts===n&&!mix.effects.size&&!mix.alert&&!mix.radio.size,'new voyage replay');
    await d.to(t+.5);mix.end();
    const {meters,maxDry,maxFx,unexpected}=await d.finish({newVoyage:[t+.32,t+.49],left:[t+.55,1.79]});
    check(meters.newVoyage.nonzero===0&&meters.left.nonzero===0,'voyage bleed');
    check(!meters.whole.clipped&&meters.whole.approx4xDb<0&&maxDry<=1.00001&&maxFx<=8&&!unexpected.length,'peak or device');
    const out=await d.render;
    return {out,cut,alarm,meters,voiceStarts};
  }
  const full=await render('none'),ab={};
  for(const key of ['missile','radio',...(full.alarm?['alarm','breach']:[])]){
    const ctrl=await render(key);check(ctrl.cut===full.cut,'misaligned A/B');
    let diff=0,bg=0,n=0,pre=0;
    for(let c=0;c<2;c++){
      const x=full.out.getChannelData(c),y=ctrl.out.getChannelData(c);
      for(let i=0;i<full.cut;i++)pre=Math.max(pre,Math.abs(x[i]-y[i]));
      for(let i=full.cut+Math.round(.008*d.rate);i<full.cut+Math.round(.208*d.rate);i++){
        diff+=(x[i]-y[i])**2;bg+=y[i]**2;n++;
      }
    }
    check(pre<1e-6&&diff>0&&bg>0,'bad '+key+' A/B: '+pre);
    ab[key]={deltaRmsDb:+(10*Math.log10(diff/n)).toFixed(2),relativeDb:+(10*Math.log10(diff/bg)).toFixed(2)};
  }
  return {meter:full.meters.whole,voiceStarts:full.voiceStarts,newSessionNonzero:full.meters.newVoyage.nonzero,ab};
}

const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND','--disable-audio-input',
    '--disable-audio-output','--mute-audio','--disable-gpu','--disable-webgl','--disable-breakpad','--disable-crash-reporter']});
const report={chrome:browser.version()},errors=[];
try{
  for(const rate of [48000,44100]){
    const ctx=await browser.newContext({offline:true,serviceWorkers:'block',permissions:[]});
    await ctx.addInitScript(install,{rate});
    await ctx.route('**/*',async route=>{
      const url=new URL(route.request().url()),file=files.get(url.pathname);
      if(url.origin!==origin||!file){errors.push(url.pathname);return route.abort();}
      await route.fulfill({...file,headers:{'Permissions-Policy':'microphone=(), camera=()','Content-Security-Policy':"default-src 'self'; media-src 'none'; worker-src 'none'"}});
    });
    report[rate]={};
    for(const [key,scene] of Object.entries(rows)){
      const p=await ctx.newPage();p.on('pageerror',e=>errors.push(String(e)));
      await p.goto(origin+'/');
      let timer;
      try{
        const guard=new Promise((_,reject)=>{timer=setTimeout(()=>reject(Error(`offline clock stalled: ${rate} ${key}`)),30000);});
        report[rate][key]=await Promise.race([p.evaluate(measure,{scene,quiet,blocks}),guard]);
      }finally{clearTimeout(timer);await p.close();}
    }
    await ctx.close();
  }
  assert.deepEqual(errors,[]);console.log(JSON.stringify(report));
}finally{await browser.close();}
