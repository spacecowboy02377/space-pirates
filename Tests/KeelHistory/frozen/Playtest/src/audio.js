import {Sampler} from './sampler.js';
// Match VoicePacket's 20 ms PCM blocks and GameSession's remote seat limit.
const hz=16000,radioSamples=320,maxTalkers=31;
const spatialCues=new Set(['cannon','missile','laser','bullet','impact','tear','explosion','breach','cutlass','flare']);
const localCues=new Set(['click','buy','ore','patch','seal','dock','hurt','alarm']);
const names=[...spatialCues,...localCues,'wind','engine'];
// Simulation Room order: sail exposure, drive coupling, transient gain, open-air cutoff.
const rooms=[
 [.30,.54,.74,1850],  // Cabin
 [.82,.88,.96,7200],  // Helm
 [.50,.42,.80,3800],  // Deck
 [.50,.58,1,9600],    // Gun
 [.95,.65,.95,10500], // Lookout
 [0,0,.48,1400],      // Market
 [.38,.38,.76,3400],  // Boarding
 [.18,.50,.64,2250]   // Underbelly
];
const clamp=x=>Math.max(0,Math.min(1,x));
function danger(h,hull,outside,leaks){
 if(h.hp<=0||hull.docked||hull.mode===3||hull.mode===4)return 0;
 if(outside)return h.tank<=3?3:h.tank<=7?2:0;
 if(hull.pressure<=12||hull.air<=10)return 3;
 if(hull.pressure<=28||hull.air<=20)return 2;
 return leaks?1:0;
}

// Use the simulation basis, not the WebGL view's reflected X. Match World.Position.
function listener(s,h){
 const {p,f}=s,r={x:p.y*f.z-p.z*f.y,y:p.z*f.x-p.x*f.z,z:p.x*f.y-p.y*f.x};
 const length=Math.hypot(r.x,r.y,r.z)||1,up=Math.hypot(p.x,p.y,p.z)||1;
 const height=h.room===7?-5:h.room===0||h.room===3?0:2.1;
 const ear={};
 for(const axis of ['x','y','z']){
  r[axis]/=length;
  ear[axis]=p[axis]+(h.room===5?0:r[axis]*h.x+p[axis]*height/up+f[axis]*h.z);
 }
 return {ear,r};
}

export class Foley {
 constructor(send,toast){this.toast=toast;this.send=send;this.buffers={};this.bus={};this.status='Hold to talk';this.radio=new Map();this.effects=new Set();this.mute=false;this.talking=false;}
 async begin(){
  if(!this.ctx){
   const ctx=this.ctx=new AudioContext({latencyHint:'interactive'});this.master=ctx.createGain();this.master.gain.value=this.mute?0:.67;
   const limit=ctx.createDynamicsCompressor();this.master.connect(limit).connect(ctx.destination);
  }
  await this.ctx.resume();
  // Publish a complete bank only. Cancelled launches can share it; failed decodes can retry.
  if(!this.ready)this.ready=Promise.all(names.map(async name=>{
   try{
    const res=await fetch(`fx/${name}.wav`);if(!res.ok)throw new Error(`HTTP ${res.status}`);
    return [name,await this.ctx.decodeAudioData(await res.arrayBuffer())];
   }catch(cause){throw new Error('Missing Foley: '+name,{cause});}
  })).then(bank=>{this.buffers=Object.fromEntries(bank);},error=>{this.ready=null;throw error;});
  return this.ready;
 }
 setMute(mute){this.mute=mute;if(this.master)this.master.gain.setTargetAtTime(mute?0:.67,this.ctx.currentTime,.035);if(mute){this.release();this.stopRadio();}}
 // Cap dry one-shot gains at unity: the bank peaks below .67, leaving space
 // for two beds and a protected warning, even before panning or compression.
 reserve(name,pan,volume,now){
  const clusterTime=.075;
  let weakest,cluster,weight=volume,total=volume;
  for(const t of this.effects){
   const age=now-t.start;
   if(age<clusterTime&&t.name===name&&Math.sign(t.pan)===Math.sign(pan)){
    if(t.volume*1.2>=volume)return 0;
    if(!cluster||cluster.volume>t.volume)cluster=t;
   }
   // Let a new strike displace an old decay, never boost a fading tail.
   t.weight=t.volume*Math.max(.2,Math.min(1,1.3-4*age));
   if(!weakest||weakest.weight>t.weight)weakest=t;
   weight+=t.weight;total+=t.v.gain.value;
  }
  if(this.effects.size>=8){
   // Spend a nearly finished tail first. Otherwise upgrade the same-side
   // cluster instead of cutting an unrelated sound mid-strike.
   const end=weakest.start+weakest.a.buffer.duration/weakest.a.playbackRate.value;
   const victim=cluster&&end-now>clusterTime?cluster:weakest;
   if(victim.weight>=volume)return 0;
   weight-=victim.weight;total-=victim.v.gain.value;
   victim.a.stop();this.effects.delete(victim);
  }
  if(total<=1)return volume;
  const trim=Math.min(1,1/weight);
  for(const t of this.effects)t.v.gain.value=Math.min(t.v.gain.value,t.weight*trim);
  return volume*trim;
 }
 play(name,volume=.5,pan=0,loop=false,pitch=1,cutoff=18000){
  if(!this.ctx||!this.buffers[name])return;
  const start=this.ctx.currentTime,alarm=name==='alarm';
  const gain=loop||alarm?volume:this.reserve(name,pan,volume,start);
  if(!loop&&!gain)return;
  const a=this.ctx.createBufferSource(),v=this.ctx.createGain(),p=this.ctx.createStereoPanner();a.buffer=this.buffers[name];a.loop=loop;a.playbackRate.value=pitch;v.gain.value=gain;p.pan.value=pan;
  const tone=this.ctx.createBiquadFilter();tone.type='lowpass';tone.frequency.value=cutoff;tone.Q.value=-3;
  const voice={a,v,tone,name,volume,pan,start};
  if(alarm){this.alert?.stop();this.alert=a;}
  else if(!loop){this.effects.add(voice);a.onended=()=>this.effects.delete(voice);}
  a.connect(tone).connect(v).connect(p).connect(this.master);a.start();return voice;
 }
 stopEffects(){this.alert?.stop();this.alert=null;for(const t of this.effects)t.a.stop();this.effects.clear();}
 stopMix(){this.stopRadio();this.stopEffects();for(const t of Object.values(this.bus))t?.a.stop();this.bus={};this.frame=-1;}
 start(){this.stopMix();for(const id of ['wind','engine'])this.bus[id]=this.play(id,0,0,true);}
 end(){this.stopMix();this.release();}
 bell(level){
  // The bank already contains two shutters; use simulation time so pausing is silent.
  if(this.frame-this.lastBell<36)return;
  this.play('alarm',.05+level*.035,0,false,.8+level*.1);
  this.lastBell=this.frame;this.due=this.frame+(level===3?72:level===2?126:210);
 }
 update(w,s,h,u){
  if(!this.ctx||!this.bus.wind)return;
  const hull=(h.aboard&&w.ships.find(b=>b.id===h.aboard))||s;
  const outside=h.room===2||h.room===6||h.room===7;
  const [sail,drive,level,open]=rooms[h.room];
  const air=outside?1:clamp(hull.pressure/50),cutoff=620+(open-620)*air;
  const speed=clamp((hull===s?u.speed:Math.hypot(hull.v.x,hull.v.y,hull.v.z))/54);
  const thrust=clamp(Math.abs(hull.throttle)),now=this.ctx.currentTime;
  const quiet=hull.docked||hull.mode===3||hull.mode===4;
  const bed=(id,gain,pitch)=>{
   const t=this.bus[id];
   t.v.gain.setTargetAtTime(quiet?0:gain*(.18+.82*air),now,.055);
   t.tone.frequency.setTargetAtTime(cutoff,now,.07);
   t.a.playbackRate.setTargetAtTime(pitch,now,.10);
  };
  bed('wind',sail*(.02+.115*speed),.9+.22*speed);
  bed('engine',hull.mode===0?drive*(.028+.12*thrust):0,.76+.32*thrust+.17*speed);
  // The first snapshot is history, not a volley. IDs also restart on a new world.
  const newest=w.events.at(-1)?.id??0;
  const reset=this.frame<0||w.frame<this.frame||w.frame-this.frame>30||newest<this.last;
  this.frame=w.frame;
  const leaks=hull===s?u.leaks:w.holes.some(b=>b.ship===hull.id&&b.open);
  const levelNow=danger(h,hull,outside,leaks);
  if(reset){
   this.stopEffects();this.last=newest;this.danger=levelNow;
   this.due=w.frame+18;this.lastBell=-36;return;
  }
  if(levelNow>this.danger)this.due=w.frame;
  this.danger=levelNow;
  if(levelNow&&w.frame>=this.due)this.bell(levelNow);
  if(newest===this.last)return;
  const {ear,r}=listener(hull,h);
  for(const e of w.events){
   if(e.id<=this.last)continue;
   this.last=e.id;if(w.frame-e.frame>12)continue;
   if(localCues.has(e.kind)){
    if(e.ship!==hull.id&&e.ship!==s.id)continue;
    if(e.kind==='alarm')this.bell(2);else this.play(e.kind,.46);
    continue;
   }
   if(!spatialCues.has(e.kind))continue;
   const dx=e.at.x-ear.x,dy=e.at.y-ear.y,dz=e.at.z-ear.z,dist=Math.hypot(dx,dy,dz);
   if(dist>=550)continue;
   const side=(dx*r.x+dy*r.y+dz*r.z)/Math.max(2,dist*.8);
   const range=1/(1+dist/95),strength=e.kind==='impact'?.64:.54;
   const gain=strength*level*(.46+.54*air)*range*clamp((550-dist)/140);
   this.play(e.kind,gain,.8*Math.max(-1,Math.min(1,side)),false,.96+(e.id%9)/100,620+(cutoff-620)*range*range);
  }
 }
 async push(){
  if(!this.ctx||this.talking||this.mute)return;this.talking=true;this.status='Permission…';const seq=this.seq=(this.seq||0)+1;
  try{
   const stream=await navigator.mediaDevices.getUserMedia({audio:{echoCancellation:true,noiseSuppression:true,channelCount:1},video:false});
   if(!this.talking||this.seq!==seq){stream.getTracks().forEach(t=>t.stop());return;}
   this.stream=stream;
   const send=data=>{if(!this.talking||this.seq!==seq)return;let buf=new Uint8Array(data.byteLength+1);buf[0]=250;buf.set(new Uint8Array(data.buffer),1);this.send(buf);};
   const track=stream.getAudioTracks()[0];
   track.onended=()=>{if(this.seq===seq)this.release();};
   // WebCodecs reads the actual device rate and does not depend on a playing audio graph.
   if(typeof MediaStreamTrackProcessor==='function'){
    try{this.reader=new MediaStreamTrackProcessor({track,maxBufferSize:4}).readable.getReader();}
    catch{this.reader=null;} // Some Chromium derivatives expose video tracks only.
   }
   if(this.reader){
    const reader=this.reader,bus=new Sampler(send);let tmp;
    this.status='Transmitting';
    while(this.talking&&seq===this.seq){
     const {value,done}=await reader.read();if(done)break;
     try{
      if(tmp?.length!==value.numberOfFrames)tmp=new Float32Array(value.numberOfFrames);
      value.copyTo(tmp,{planeIndex:0,format:'f32-planar'});bus.append(tmp,value.sampleRate);
     }finally{value.close();}
    }
    if(seq===this.seq)this.release();return;
   }
   this.processor??=this.ctx.audioWorklet.addModule('pcm.js');
   await Promise.race([this.processor,new Promise((_,reject)=>setTimeout(()=>reject(Error('Voice processor unavailable')),2200))]);
   if(!this.talking||this.seq!==seq)return;
   this.mic=this.ctx.createMediaStreamSource(stream);this.node=new AudioWorkletNode(this.ctx,'radio-sampler',{numberOfOutputs:0});
   this.node.port.onmessage=e=>send(e.data);this.mic.connect(this.node);this.status='Transmitting';
  }catch(e){if(seq===this.seq&&this.talking){this.release();this.toast(e.name==='NotAllowedError'?'Voice requires microphone permission':'Voice unavailable • check input device or use Edge / Chrome');}}
 }
 release(){this.talking=false;this.reader?.cancel().catch(()=>{});this.reader=null;this.mic?.disconnect();this.node?.disconnect();this.stream?.getTracks().forEach(t=>t.stop());this.status='Hold to talk';this.mic=this.node=this.stream=null;}
 // V release ends capture only. Mute and voyage boundaries also cancel future playout.
 stopRadio(){
  for(const talker of this.radio.values())for(const src of talker.blocks.keys())src.stop();
  this.radio.clear();
 }
 hear(packet){
  if(!this.ctx||this.mute||packet.byteLength!==12+radioSamples*2)return;
  const d=new DataView(packet),id=d.getInt32(0,true),gain=d.getFloat32(4,true),pan=d.getFloat32(8,true);
  const now=this.ctx.currentTime;
  let talker=this.radio.get(id);
  if(!talker){
   // The audio clock can advance ahead of the main thread's ended events.
   for(const [peer,t] of this.radio)if(t.end<=now)this.radio.delete(peer);
   if(this.radio.size>=maxTalkers)return;
   talker={end:0,blocks:new Map()};this.radio.set(id,talker);
  }
  // Never wrap a full queue back over itself or steal another talker's slot.
  if(talker.end>now+.28)return;
  for(const [source,end] of talker.blocks){
   if(end>now)break;
   talker.blocks.delete(source);
  }
  const at=talker.end>now?talker.end:now+.045;
  const raw=new Int16Array(packet,12);
  const b=this.ctx.createBuffer(1,raw.length,hz),a=b.getChannelData(0);for(let i=0;i<a.length;i++)a[i]=raw[i]/32768;
  const src=this.ctx.createBufferSource(),v=this.ctx.createGain(),p=this.ctx.createStereoPanner();src.buffer=b;v.gain.value=gain;p.pan.value=pan;src.connect(v).connect(p).connect(this.master);
  talker.end=at+b.duration;talker.blocks.set(src,talker.end);
  src.onended=()=>{
   src.disconnect();talker.blocks.delete(src);
   if(!talker.blocks.size&&this.radio.get(id)===talker)this.radio.delete(id);
  };
  src.start(at);
 }
}
