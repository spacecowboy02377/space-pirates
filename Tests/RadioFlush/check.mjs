// node --test Tests/RadioFlush/check.mjs — real Chromium DSP, no audio device or server.
import assert from 'node:assert/strict';
import {after,before,test} from 'node:test';
import {mkdirSync,mkdtempSync,rmSync} from 'node:fs';
import {createRequire} from 'node:module';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

const root=fileURLToPath(new URL('../../',import.meta.url));
const src=join(root,'Playtest/src'),out=join(root,'Evidence/RadioFlush');
const require=createRequire(join(root,'Playtest/package.json'));
let browser,script,temp;
before(async()=>{
  mkdirSync(out,{recursive:true});temp=mkdtempSync(join(out,'browser-'));
  process.env.TMP=process.env.TEMP=process.env.TMPDIR=temp;
  const {chromium}=require('playwright-core'),{build}=require('esbuild');
  const bundle=await build({absWorkingDir:src,entryPoints:['flight.js'],write:false,bundle:true,format:'esm',
    plugins:[{name:'no-gpu',setup(b){
      b.onLoad({filter:/[/\\]stage\.js$/},()=>({contents:'export class Ocean {prepare(){} reset(){} snapshot(){} quality(){}}'}));
    }}]});
  script=Buffer.from(bundle.outputFiles[0].contents);
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio','--use-fake-device-for-media-stream']});
  console.log('Chromium',browser.version(),'· synthetic bridge · OfflineAudioContext, 16 kHz stereo');
});
after(async()=>{await browser?.close();if(temp)rmSync(temp,{recursive:true,force:true});});

async function deck(t){
  const page=await browser.newPage({offline:true,serviceWorkers:'block'}),errors=[];
  t.after(async()=>{await page.context().close();assert.deepEqual(errors,[]);});
  page.on('pageerror',e=>errors.push(e.message));
  await page.route('**/*',route=>{
    const url=new URL(route.request().url());assert.equal(url.origin,'http://flight.invalid');
    if(url.pathname==='/')return route.fulfill({path:join(src,'index.html')});
    if(url.pathname==='/flight.js')return route.fulfill({body:script,contentType:'application/javascript'});
    return route.fulfill({status:204});
  });
  await page.addInitScript(()=>{
    window.requestAnimationFrame=()=>1;
    window.fetch=async()=>({ok:true,arrayBuffer:()=>new ArrayBuffer(0)});
    window.WebSocket=class {
      constructor(){window.link=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
      send(){}
      close(code){this.readyState=3;this.onclose({code});}
      frame(packet){this.onmessage({data:packet instanceof ArrayBuffer?packet:JSON.stringify(packet)});}
    };
    // Keep the real radio, gain and panning graph. Silence FX and tap before compressor
    // lookahead so the exact sample where speech stops is observable, even on close.
    window.AudioContext=class extends OfflineAudioContext {
      constructor(){super(2,16000,16000);window.clock=this;}
      sources=0;
      createBufferSource(){this.sources++;return super.createBufferSource();}
      async decodeAudioData(){return this.createBuffer(1,128,16000);}
      createDynamicsCompressor(){return this.createGain();}
      async resume(){} // Launch must not advance the test clock.
      async close(){this.closed=true;}
      async advance(time){
        const paused=this.suspend(time);
        if(!this.result)this.result=this.startRendering();else await super.resume();
        await paused;
      }
      async finish(){await super.resume();return this.result;}
    };
    window.packet=(id=7,value=8192,pan=0)=>{
      const data=new ArrayBuffer(652),d=new DataView(data);
      d.setInt32(0,id,true);d.setFloat32(4,1,true);d.setFloat32(8,pan,true);
      new Int16Array(data,12).fill(value);return data;
    };
    window.enter=async()=>{
      document.querySelector('[data-mode="join"]').click();
      await document.getElementById('commission').onsubmit({preventDefault(){}});
      link.frame(packet()); // Not admitted yet.
      const hand={id:1,ship:1,room:1,hp:240,rank:2};
      const ship={id:1,mode:0,pressure:100,air:100,throttle:0};
      window.view={id:1,version:1,online:true,ui:{room:1,speed:0},world:{people:[hand],ships:[ship],frame:1,events:[],holes:[]}};
      link.frame(view);
      if(document.getElementById('game').hidden)throw Error('not admitted');
    };
  });
  await page.goto('http://flight.invalid/');
  await page.evaluate(async()=>{await enter();await clock.advance(.008);});
  return page;
}

test('admission omits the fixed controls tip but keeps live status messages',async t=>{
  const page=await deck(t);
  const messages=await page.evaluate(async()=>{
    const toast=document.getElementById('toast'),startup=toast.textContent;
    link.frame({...view,version:2,status:'No open berth'});
    await clock.finish();return [startup,toast.textContent];
  });
  assert.deepEqual(messages,['','No open berth']);
});

for(const gate of ['mute/unmute','leave/rejoin','host loss/rejoin','bridge error + close']){
  test(gate+' stops active and future PCM at the gate',async t=>{
    const page=await deck(t);
    const result=await page.evaluate(async gate=>{
      for(let i=0;i<4;i++){link.frame(packet(7,8192,-1));link.frame(packet(8,4096,1));}
      await clock.advance(.064); // Both first blocks playing; six still scheduled.
      const cut=Math.round(clock.currentTime*clock.sampleRate),click=s=>document.querySelector(s).click();
      if(gate==='mute/unmute'){
        click('#pauseToggle');click('#pause .sound');link.frame(packet());click('#pause .sound');click('#pause [data-ui="pause"]');
      }else if(gate==='bridge error + close'){
        link.readyState=3;link.onerror();link.onclose({code:1006});link.frame(packet());
      }else{
        if(gate==='leave/rejoin'){click('#pauseToggle');click('#leave');}
        else link.frame({online:true,version:2,world:null,notice:'Disconnected from captain'});
        link.frame(packet());await enter();
      }
      link.frame(packet(7,-8192,-1)); // Same identity, opposite sign. Dead bridge must ignore it.
      const buffer=await clock.finish(),sides=[0,1].map(i=>buffer.getChannelData(i));
      const prior=sides.map(a=>a.slice(0,cut).filter(x=>x>0).length);
      const stale=sides.map(a=>a.slice(cut).filter(x=>x>0).length);
      const fresh=sides.map(a=>a.slice(cut).filter(x=>x<0).length);
      const onset=sides[0].slice(cut).findIndex(x=>x<0);
      return {prior,stale,fresh,onset,closed:!!clock.closed};
    },gate);
    console.log(gate,JSON.stringify(result));
    assert(result.prior.every(n=>n>0),'need live speech in both channels before cancellation');
    assert.deepEqual(result.stale,[0,0],'old positive PCM crossed the boundary');
    const closed=gate==='bridge error + close';
    assert.equal(result.closed,closed);
    assert.deepEqual(result.fresh,closed?[0,0]:[320,0]);
    assert.equal(result.onset,closed?-1:720,'expected a fresh 45 ms lead, not the old speaker deadline');
  });
}

test('only fixed-duration Bridge frames can occupy playout slots',async t=>{
  const page=await deck(t);
  const counts=await page.evaluate(async()=>{
    const initial=clock.sources;
    for(const size of [14,650,654,32012])link.frame(new ArrayBuffer(size));
    const invalid=clock.sources-initial;
    link.frame(packet());await clock.finish();
    return [invalid,clock.sources-initial];
  });
  assert.deepEqual(counts,[0,1]);
});

test('a burst cannot lap the same talker or steal any of the other 30 voices',async t=>{
  const page=await deck(t);
  const mix=await page.evaluate(async()=>{
    const initial=clock.sources;
    // Left is a single over-producing sender. Right is all other legal peers.
    for(let n=0;n<512;n++)link.frame(packet(2,4096,-1));
    const solo=clock.sources-initial;
    for(let id=3;id<=32;id++)for(let n=0;n<4;n++)link.frame(packet(id,512,1));
    const legitimate=clock.sources-initial;
    for(let id=33;id<=512;id++)link.frame(packet(id,512,1));
    const total=clock.sources-initial;
    dispatchEvent(new KeyboardEvent('keyup',{code:'KeyV'}));
    document.getElementById('pauseToggle').click();
    document.querySelector('#pause .quality').click();
    await clock.advance(.36);
    link.frame(packet(600,-4096,-1)); // All 31 prior identities have drained.
    const buffer=await clock.finish(),left=buffer.getChannelData(0),right=buffer.getChannelData(1);
    const samples=(a,count,level)=>{
      const signal=a.slice(848,848+count*320); // .008 + .045 s at 16 kHz.
      return signal.filter(x=>Math.abs(x-level)<1e-5).length;
    };
    return {solo,legitimate,total,left:samples(left,12,.67*4096/32768),right:samples(right,4,.67*30*512/32768),
      recovered:left.filter(x=>x<0).length,extra:left.slice(848+12*320).some(x=>x>0)||right.slice(848+4*320).some(x=>x>0)};
  });
  console.log('burst',JSON.stringify(mix));
  assert.deepEqual(mix,{solo:12,legitimate:132,total:132,left:3840,right:1280,recovered:320,extra:false});
});

test('delayed ended events neither reserve expired seats nor erase a new queue',async t=>{
  const page=await deck(t);
  const result=await page.evaluate(async()=>{
    const make=clock.createBufferSource.bind(clock),pending=[];
    clock.createBufferSource=()=>{
      const src=make();pending.push(src);
      src.addEventListener('ended',e=>{if(e.isTrusted)e.stopImmediatePropagation();});
      return src;
    };
    for(let id=2;id<=32;id++)link.frame(packet(id,128,1));
    clock.createBufferSource=make;
    await clock.advance(.104);
    const before=clock.sources;
    link.frame(packet(33,128,1));
    const admitted=clock.sources-before;
    document.getElementById('pauseToggle').click();
    const toggle=document.querySelector('#pause .sound');toggle.click();toggle.click();
    link.frame(packet(2,-4096,-1));
    for(const src of pending)src.dispatchEvent(new Event('ended'));
    await clock.advance(.112);link.frame(packet(2,-4096,-1));
    const left=(await clock.finish()).getChannelData(0);
    return {admitted,fresh:left.filter(x=>x<0).length};
  });
  assert.deepEqual(result,{admitted:1,fresh:640});
});
