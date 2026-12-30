// Injected before any Flight module loads. Real offline DSP, no output or input device.
export function install({rate}){
  const d=window.deck={rate,seconds:12,requests:[],plays:[],inputs:[],refs:[],created:{},
    starts:0,ended:0,contexts:0,resumes:0,closes:0,maxFx:0,maxDry:0,unexpected:[]};
  const block=what=>{d.unexpected.push(what);throw Error(what);};
  Object.defineProperty(navigator,'mediaDevices',{value:{getUserMedia:()=>block('media input'),enumerateDevices:()=>block('device query')}});
  for(const event of ['click','keydown','submit'])addEventListener(event,e=>{
    if(!e.isTrusted)return;
    const b=e.target.closest?.('button');
    const key=e.code||b?.dataset.ui||b?.id||b?.dataset.key||e.type;
    d.inputs.push(key);
  },true);
  window.WebSocket=class {
    constructor(){d.socket=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
    send(text){if(typeof text!=='string')return block('binary data');const {op,key}=JSON.parse(text);d.requests.push(key||op);}
    close(){this.readyState=3;}
  };
  class Offline extends OfflineAudioContext {
    constructor(){
      super(2,Math.ceil(d.seconds*rate),rate);d.ctx=this;d.contexts++;
      for(const k of ['BufferSource','BiquadFilter','Gain','StereoPanner','DynamicsCompressor']){
        const make=this['create'+k].bind(this);
        this['create'+k]=()=>{
          const node=make();d.created[k]=(d.created[k]||0)+1;d.refs.push([k,new WeakRef(node)]);
          if(k==='BufferSource'){
            const start=node.start.bind(node);
            node.start=(...args)=>{d.starts++;return start(...args);};
            node.addEventListener('ended',()=>d.ended++,{once:true});
          }
          return node;
        };
      }
    }
    // Flight calls these realtime-only APIs on launch/bridge close. The probe
    // advances the native offline renderer independently, by whole quanta.
    async resume(){d.resumes++;}
    async close(){d.closes++;}
  }
  window.AudioContext=window.webkitAudioContext=Offline;
  d.observe=Foley=>{
    const {begin,play}=Foley.prototype;
    Foley.prototype.begin=function(...args){d.mix=this;return begin.apply(this,args);};
    Foley.prototype.play=function(...args){
      const v=play.apply(this,args);
      if(v)d.plays.push({at:this.ctx.currentTime,name:v.name,gain:v.v.gain.value,hz:v.tone.frequency.value,pan:v.pan,loop:v.a.loop});
      d.maxFx=Math.max(d.maxFx,this.effects.size);
      d.maxDry=Math.max(d.maxDry,[...this.effects].reduce((s,e)=>s+e.v.gain.value,0));
      return v;
    };
  };
  d.gcView=()=>{
    const refs={};for(const [k,r] of d.refs)if(r.deref())refs[k]=(refs[k]||0)+1;
    return {started:d.starts,ended:d.ended,loops:Object.keys(d.mix.bus).length,effects:d.mix.effects.size,alert:!!d.mix.alert,refs};
  };
  const advance=()=>OfflineAudioContext.prototype.resume.call(d.ctx);
  d.to=async t=>{
    // At 48 kHz odd ticks land on a half-quantum. Remove floating point
    // error before rounding ties so identical runs don't shift by 128 samples.
    const frame=Math.round(Math.round(t*rate)/128)*128,ctx=d.ctx;
    if(frame<=Math.round(ctx.currentTime*rate))throw Error(`Non-monotone render ${ctx.currentTime} -> ${t}`);
    const wait=ctx.suspend(frame/rate);
    if(!d.render)d.render=ctx.startRendering();else await advance();
    await wait;
    if(Math.abs(ctx.currentTime-t)>256/rate)throw Error(`Clock drift ${ctx.currentTime} vs ${t}`);
    return ctx.currentTime;
  };
  d.packet=(name,index,paused=false)=>{
    let data=d.tapes[name][index];
    if(paused)data=JSON.stringify({...JSON.parse(data),paused:true});
    d.socket.onmessage({data});
  };
  d.run=async(name,from,to,t0,stride=1)=>{
    const begin=d.plays.length,origin=Math.round(d.ctx.currentTime*rate),clock=[];
    for(let i=from;i<=to;i+=stride){
      await d.to(t0+(i-from)/30);d.packet(name,i);
      clock.push(Math.round(d.ctx.currentTime*rate)-origin);
    }
    const kinds={};for(const p of d.plays.slice(begin))kinds[p.name]=(kinds[p.name]||0)+1;
    if(name==='critical')d.warningClock=clock;
    if(name==='noBell'){
      const index=clock.findIndex((t,i)=>t!==d.warningClock[i]);
      if(index!==-1)throw Error(`Unaligned control at tick ${index+1}: ${clock[index]} vs ${d.warningClock[index]} samples`);
    }
    return {kinds};
  };
  const db=x=>x?+((20*Math.log10(x)).toFixed(3)):null;
  // Three intersample phases, 32-tap Blackman-windowed sinc. This is a
  // headroom estimate on the native destination buffer, not certified dBTP.
  const phases=[.25,.5,.75].map(phase=>{
    const kernel=Float64Array.from({length:32},(_,i)=>{
      const x=Math.PI*(i-15-phase);
      return Math.sin(x)/x*(.42+.5*Math.cos(x/16)+.08*Math.cos(x/8));
    });
    const sum=kernel.reduce((s,k)=>s+k,0);return kernel.map(k=>k/sum);
  });
  function intersample(L,R,count){
    let peak=0;
    for(const x of [L,R])for(let i=0;i<count;i++)peak=Math.max(peak,Math.abs(x[i]));
    if(peak===0)return null;
    for(const x of [L,R])for(const h of phases)for(let i=15;i<count-16;i++){
      let v=0;for(let k=0;k<32;k++)v+=x[i+k-15]*h[k];
      peak=Math.max(peak,Math.abs(v));
    }
    return db(peak);
  }
  function measure(L,R,a,b){
    const lo=Math.round(a*rate),hi=Math.round(b*rate);
    if(lo<0||hi>L.length||hi<=lo)throw Error(`Bad window: ${a}..${b} (${L.length/rate})`);
    let p=0,s=0,clips=0,diff=0,n=0,peak50=0,cum=0;
    const len=Math.round(rate*.05);
    for(let i=lo;i<hi;i++){
      const l=L[i],r=R[i],v=l*l+r*r;
      if(!Number.isFinite(v))throw Error(`Non-finite sample ${i}`);
      s+=v;diff+=(l-r)**2;p=Math.max(p,Math.abs(l),Math.abs(r));
      clips+=Number(Math.abs(l)>=1)+Number(Math.abs(r)>=1);n+=Number(l!==0)+Number(r!==0);
      cum+=v;if(i>=lo+len)cum-=L[i-len]**2+R[i-len]**2;
      peak50=Math.max(peak50,cum);
    }
    return {peakDb:db(p),rmsDb:db(Math.sqrt(s/(2*(hi-lo)))),loudest50Db:db(Math.sqrt(peak50/(2*len))),
      stereoDeltaDb:db(Math.sqrt(diff/(hi-lo))),clipped:clips,nonzero:n};
  }
  d.finish=async windows=>{
    await advance();const audio=await d.render;
    if(audio.numberOfChannels!==2||audio.sampleRate!==rate||d.ctx.state!=='closed')throw Error('Not stereo offline output');
    const l=audio.getChannelData(0),r=audio.getChannelData(1),meters={};
    for(const [key,[a,b]] of Object.entries({whole:[0,audio.duration],...windows}))meters[key]=measure(l,r,a,b);
    meters.whole.approx4xDb=intersample(l,r,l.length);
    if(windows.combat)meters.combat.approx4xDb=intersample(l,r,Math.round(windows.combat[1]*rate));
    if(windows.fade){
      const start=windows.fade[0];
      for(const [key,threshold] of [['lastAboveMinus60Ms',.001],['lastNonzeroMs',0]]){
        let i=Math.floor(windows.fade[1]*rate)-1;
        while(i>start*rate&&Math.max(Math.abs(l[i]),Math.abs(r[i]))<=threshold)i--;
        meters.fade[key]=+((i/rate-start)*1000).toFixed(2);
      }
    }
    // The control is offset by 32 seconds, an integer number of rendering
    // quanta at both rates. Compare destination buffers, not source-node gains.
    let warning;
    if(windows.noBell){
      const shift=Math.round((windows.noBell[0]-windows.critical[0])*rate);
      const delta=(start,end)=>{
        let diff=0,control=0,n=0;
        for(let i=Math.round((windows.critical[0]+start)*rate);i<Math.round((windows.critical[0]+end)*rate);i++){
          for(const x of [l,r]){diff+=(x[i]-x[i+shift])**2;control+=x[i+shift]**2;n++;}
        }
        return {differenceRmsDb:db(Math.sqrt(diff/n)),controlRmsDb:db(Math.sqrt(control/n)),relativeDb:db(Math.sqrt(diff/control))};
      };
      warning={before:delta(.04,.58),during:delta(.61,1.13)};
    }
    return {meters,warning,samplesPerChannel:audio.length,contexts:d.contexts,created:d.created,starts:d.starts,ended:d.ended,
      maxFx:d.maxFx,maxDry:+d.maxDry.toFixed(6),resumes:d.resumes,closes:d.closes,inputs:d.inputs,requests:d.requests,
      unexpected:d.unexpected,bank:Object.keys(d.mix.buffers).sort(),played:[...new Set(d.plays.map(x=>x.name))].sort()};
  };
}

// The real entry point imports this instead of the GPU renderer. Observe, don't
// replace, Foley methods. No source transform on the entry point or audio graph.
export const stage=`import {Foley} from './audio.js';
window.deck.observe(Foley);
export class Ocean {prepare(){} reset(){} snapshot(){} quality(){} draw(){} resize(){}}`;
