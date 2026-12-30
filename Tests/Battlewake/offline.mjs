// Chrome offline stereo destination. No server, real AudioContext, input device or live connection.
import assert from 'node:assert/strict';
import {readFileSync,readdirSync,writeFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import {install} from '../SoundDeck/offline.mjs';
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');
const payload=JSON.parse(readFileSync('scene.json','utf8'));
const root='https://battlewake.invalid',files=new Map([['/',{body:'<!doctype html><title>Offline</title>',contentType:'text/html'}]]);
const bank='Unity/Assets/Resources/Foley';
for(const key of ['audio.js','sampler.js'])files.set('/'+key,{body:readFileSync(key),contentType:'text/javascript'});
for(const key of readdirSync(bank).filter(s=>s.endsWith('.wav')))files.set('/fx/'+key,{body:readFileSync(bank+'/'+key),contentType:'audio/wav'});

async function render({scene,packets}){
  const {Foley}=await import('./audio.js');
  const d=window.deck;d.observe(Foley);d.seconds=7.5;
  const check=(v,reason)=>{if(!v)throw Error(reason);};
  const links=new WeakMap(),connect=AudioNode.prototype.connect;
  AudioNode.prototype.connect=function(...args){links.set(this,args[0]);return connect.apply(this,args);};
  const clock=new Map();
  function at(ms,ev){if(!clock.has(ms))clock.set(ms,[]);clock.get(ms).push(ev);}
  for(const row of scene)at(Math.round((row.world.frame-660)*1000/30),row);
  const probes=packets.map(p=>Uint8Array.from(atob(p.body),x=>x.charCodeAt(0)).buffer);
  for(const ms of [1000,5000])for(const [i,probe] of probes.entries())at(ms-40+Math.floor(i/2)*20,probe);
  const sequence=[...clock.entries()].sort(([a],[b])=>a-b);
  async function pass(omit){
    const mix=new Foley(()=>{throw Error('transmit');},()=>{throw Error('toast');});
    d.render=null;await mix.begin();mix.start();
    const master=mix.master.gain.value,positions=[],trace=[],routing=[];
    check(Math.abs(master-.67)<1e-6 && links.get(mix.master) instanceof DynamicsCompressorNode &&
          links.get(links.get(mix.master))===mix.ctx.destination,'wrong master or bypass');
    for(const [ms,events] of sequence){
      if(ms)await d.to(ms/1000);
      for(const row of events){
        if(row instanceof ArrayBuffer){
          if(omit==='radio')continue;
          const view=new DataView(row),id=view.getInt32(0,true),prior=mix.radio.get(id)?.end;
          mix.hear(row);
          const talker=mix.radio.get(id),src=[...talker.blocks.keys()].at(-1),gain=links.get(src),panner=links.get(gain);
          check(links.get(panner)===mix.master && gain.gain.value===view.getFloat32(4,true) &&
                panner.pan.value===view.getFloat32(8,true),'radio gain or pan');
          const pcm=new Int16Array(row,12);
          check(src.buffer.getChannelData(0).every((x,i)=>x===pcm[i]/32768),'altered PCM');
          check(Math.abs(talker.end-(prior??mix.ctx.currentTime+.045)-.02)<1e-6,'radio clock');
          routing.push([id,gain.gain.value,panner.pan.value]);
          continue;
        }
        const w=row.world,h=w.people.find(p=>p.id===row.listener),s=w.ships.find(b=>b.id===h.ship);
        const update=()=>mix.update(w,s,h,{speed:Math.hypot(s.v.x,s.v.y,s.v.z),leaks:w.holes.filter(b=>b.ship===s.id&&b.open).length});
        update();const starts=d.starts;update();check(starts===d.starts,'duplicate packet');
        if(w.frame!==690&&w.frame!==810)continue;
        positions.push(Math.round(mix.ctx.currentTime*d.rate));
        const here=[];
        for(const v of mix.effects){
          const kind=['patch','click'].includes(v.name)?'robot':v.name==='impact'?(v.pan>0?'impactR':'impactL'):v.name;
          here.push([kind,v.v.gain.value,v.pan,v.a.playbackRate.value]);
          // Silence one contribution only after dispatch and trimming. No reservation changes.
          if(omit===kind)v.v.disconnect();
        }
        check(!!mix.alert,'no alarm');
        here.push(['alarm',mix.alert.playbackRate.value]);
        if(omit==='alarm')mix.alert.disconnect();
        trace.push(here);
      }
    }
    check(routing.length===(omit==='radio'?0:packets.length*2),'voice count');
    await d.to(6.1);mix.hear(probes[0]);check(mix.radio.size>0,'expected queued probe');
    mix.setMute(true);mix.hear(probes[0]);check(!mix.radio.size,'mute did not flush');
    await d.to(6.65);const muted=mix.master.gain.value;mix.setMute(false);
    await d.to(7.2);const resumed=mix.master.gain.value;
    check(muted<1e-5&&Math.abs(master-resumed)<1e-5&&!mix.radio.size,'gain recovery or old radio');mix.end();
    let meter;
    if(omit==='none'||omit==='radio'){
      const result=await d.finish({left:[7.3,7.49],muted:[6.55,6.64]});
      meter=result.meters;
      check(!meter.whole.clipped && meter.whole.approx4xDb<0 && !meter.left.nonzero &&
            (meter.muted.peakDb===null||meter.muted.peakDb< -80)&&!d.unexpected.length && d.maxDry<=1.00001 && d.maxFx<=8,'headroom, mute or exit');
    }else await OfflineAudioContext.prototype.resume.call(mix.ctx);
    return {audio:await d.render,meter,master,muted,resumed,trace,positions,routing};
  }
  const full=await pass('none'),delta={};let effectsOnly,quiet;
  // Peak of the difference, not the loudest bass transient in the full mix.
  function alarmPeak(ctrl,at){
    const a=full.audio.getChannelData(0),b=ctrl.audio.getChannelData(0),n=d.rate/2;
    let peak=0,hz;
    for(let f=300;f<=700;f+=2){
      const step=2*Math.PI*f/d.rate,coef=2*Math.cos(step);
      let u=0,v=0;
      for(let i=at;i<at+n;i++){
        const next=a[i]-b[i]+coef*u-v;v=u;u=next;
      }
      const power=u*u+v*v-coef*u*v;
      if(power>peak){peak=power;hz=f;}
    }
    return hz;
  }
  function b64(bytes){let s='';for(let i=0;i<bytes.length;i+=16384)s+=String.fromCharCode(...bytes.subarray(i,i+16384));return btoa(s);}
  for(const key of ['robot','alarm','breach','tear','impactL','impactR','radio']){
    const ctrl=await pass(key);
    check(JSON.stringify(full.trace)===JSON.stringify(ctrl.trace)&&JSON.stringify(full.positions)===JSON.stringify(ctrl.positions),'unaligned '+key);
    const entries=[];
    for(const [j,at] of full.positions.entries()){
      if(!full.trace[j].some(t=>t[0]===key)&&key!=='radio'){entries.push(null);continue;}
      let diff=0,bg=0,n=0,pre=0;
      for(let c=0;c<2;c++){
        const x=full.audio.getChannelData(c),y=ctrl.audio.getChannelData(c);
        if(!j)for(let i=0;i<at;i++)pre=Math.max(pre,Math.abs(x[i]-y[i]));
        for(let i=at+Math.round(.008*d.rate);i<at+Math.round(.508*d.rate);i++){
          diff+=(x[i]-y[i])**2;bg+=y[i]**2;n++;
        }
      }
      check(pre<1e-6&&diff>0&&bg>0,'missing contribution '+key+': '+pre);
      entries.push({rmsDb:+(10*Math.log10(diff/n)).toFixed(2),vsRestDb:+(10*Math.log10(diff/bg)).toFixed(2),
        ...(key==='alarm'?{peakHz:alarmPeak(ctrl,at+Math.round(.008*d.rate))}:{})});
    }
    delta[key]=entries;
    if(key==='radio'){
      quiet=ctrl.meter;
      if(d.rate===48000){
        const n=6*d.rate,stereo=new Int16Array(n*2);
        for(let c=0;c<2;c++){const x=ctrl.audio.getChannelData(c);for(let i=0;i<n;i++)stereo[2*i+c]=Math.round(x[i]*32767);}
        effectsOnly=b64(new Uint8Array(stereo.buffer));
      }
    }
  }
  return {delta,trace:full.trace,meter:full.meter,effectsMeter:quiet,master:full.master,muted:full.muted,resumed:full.resumed,
          routes:full.routing.slice(0,2),packets:full.routing.length,maxFX:d.maxFx,maxDry:d.maxDry,effectsOnly};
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
      if(url.origin!==root||!file){errors.push(url.pathname);return route.abort();}
      await route.fulfill({...file,headers:{'Permissions-Policy':'microphone=(), camera=()','Content-Security-Policy':"default-src 'self'; media-src 'none'; worker-src 'none'"}});
    });
    const p=await ctx.newPage();p.on('pageerror',e=>errors.push(String(e)));p.on('websocket',()=>errors.push('socket'));
    await p.goto(root+'/');const result=await p.evaluate(render,payload);
    if(result.effectsOnly){writeFileSync('flight.pcm',Buffer.from(result.effectsOnly,'base64'));delete result.effectsOnly;}
    report[rate]=result;await ctx.close();
  }
  assert.deepEqual(errors,[]);console.log(JSON.stringify(report));
}finally{await browser.close();}
