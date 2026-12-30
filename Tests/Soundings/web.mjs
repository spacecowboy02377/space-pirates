// Trace the actual Web Audio connections into a device-free sink, including automation targets.
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {Foley} from '../../Playtest/src/audio.js';

class Param {
 constructor(value=0){this.value=value;}
 setTargetAtTime(value,at,tau){assert(tau>0);this.value=value;}
 setValueAtTime(value){this.value=value;}
}
class Node {
 connect(to){this.next=to;return to;}
 disconnect(){this.next=null;}
}
class Source extends Node {
 playbackRate=new Param(1);loop=false;
 constructor(ctx){super();this.ctx=ctx;}
 start(at=this.ctx.currentTime){
  this.at=at;this.end=this.loop?Infinity:at+this.buffer.duration/this.playbackRate.value;
  this.ctx.sources.add(this);
 }
 stop(){this.end=0;}
 trace(master){
  let gain=1,pan=0,hz=22000,q=0,n=this.next;
  for(;n!==master;n=n.next){
   assert(n,'disconnected audio source');
   if(n.gain)gain*=n.gain.value;
   if(n.pan)pan=n.pan.value;
   if(n.frequency){assert.equal(n.type,'lowpass');hz=n.frequency.value;q=10**(n.Q.value/20);}
  }
  return {name:this.buffer.name,loop:this.loop,gain,pitch:this.playbackRate.value,pan,hz,q,start:this.at};
 }
}
globalThis.AudioContext=class {
 currentTime=0;destination=new Node();sources=new Set();
 resume(){}
 createBufferSource(){return new Source(this);}
 createBuffer(channels,length,rate){
  assert.equal(channels,1);assert.equal(rate,16000);
  const pcm=new Float32Array(length);
  return {name:'radio',duration:length/rate,getChannelData:()=>pcm};
 }
 createGain(){return Object.assign(new Node(),{gain:new Param(1)});}
 createStereoPanner(){return Object.assign(new Node(),{pan:new Param()});}
 createBiquadFilter(){return Object.assign(new Node(),{frequency:new Param(350),Q:new Param(1)});}
 createDynamicsCompressor(){return new Node();}
 decodeAudioData(data){return {name:data.name,duration:data.readUInt32LE(40)/96000};}
 sweep(){for(const a of this.sources)if(a.end<=this.currentTime){this.sources.delete(a);a.onended?.();}}
};
globalThis.fetch=async path=>{
 const name=path.match(/^fx\/(\w+)\.wav$/)[1];
 const data=readFileSync('Unity/Assets/Resources/Foley/'+name+'.wav');data.name=name;
 return {ok:true,arrayBuffer:()=>data};
};

// Packet playback must bypass room filtering, clustering and voice stealing.
const radio=new Foley(assert.fail,assert.fail);await radio.begin();radio.start();
radio.ctx.currentTime=2;
const packet=new ArrayBuffer(12+320*2),d=new DataView(packet);
d.setInt32(0,37,true);d.setFloat32(4,.375,true);d.setFloat32(8,-.625,true);d.setInt16(12,-16384,true);
radio.hear(packet);
for(const name of Object.keys(radio.buffers))if(!['wind','engine'].includes(name))radio.play(name);
radio.hear(packet);radio.setMute(true);radio.hear(packet);
const rx=[...radio.ctx.sources].filter(s=>s.buffer.name==='radio');
assert.equal(rx.length,2);assert.equal(radio.master.gain.value,0);
assert.equal(rx[0].buffer.getChannelData(0)[0],-.5);
for(const [i,s] of rx.entries()){
 const {pan,gain,start,q}=s.trace(radio.master);
 assert.deepEqual([pan,gain,q],[-.625,.375,0]);
 assert(Math.abs(start-2.045-.02*i)<1e-6);
}
radio.end();
for(const test of JSON.parse(readFileSync(0,'utf8'))){
 const mix=new Foley(assert.fail,assert.fail);await mix.begin();
 for(const {time,start,world:w,click,stop} of test){
  mix.ctx.currentTime=time;mix.ctx.sweep();
  if(start)mix.start();
  if(w){const h=w.people[0],s=w.ships.find(s=>s.id===h.ship);
   mix.update(w,s,h,{speed:Math.hypot(s.v.x,s.v.y,s.v.z),leaks:w.holes.filter(b=>b.ship===s.id&&b.open).length});}
  if(click)mix.play('click',.28);
  if(stop)mix.end();
  mix.ctx.sweep();console.log(JSON.stringify([...mix.ctx.sources].map(a=>a.trace(mix.master))));
 }
}
