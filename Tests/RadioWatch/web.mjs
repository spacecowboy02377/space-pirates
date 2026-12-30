// Pipe RadioWatch.dll --bridge into this script. Device-free: only local ES modules and a CPU clock.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const {states,tx,rx,dense,lost}=JSON.parse(readFileSync(0,'utf8'));
const wire=Uint8Array.from(Buffer.from(rx,'base64')).buffer;
const expected=Buffer.from(tx,'base64');
const next=()=>new Promise(resolve=>setImmediate(resolve));
let audio,wireUI,Processor,defer,reader;
const events={},nodes=[],tracks=[],sent=[],dom=new Map(),open=[];
const elem=()=>({value:'',style:{setProperty(){}},dataset:{},classList:{add(){},remove(){},toggle(){}},
 focus(){},blur(){},append(){},replaceChildren(){},getContext:()=>({fillRect(){}})});
const $=id=>{if(!dom.has(id))dom.set(id,elem());return dom.get(id);};
$('join').value='-1'; // First option in the real Berth select: join the host.
const param=()=>({value:1,setTargetAtTime(n){this.value=n;}});
class Edge {
 connect(to){this.next=to;return to;}
 disconnect(){this.next=null;}
}
class Clock {
 currentTime=1;destination=new Edge();radio=[];audioWorklet={addModule:async name=>assert.equal(name,'pcm.js')};
 constructor(){audio=this;}
 resume(){} close(){this.closed=true;}
 createGain(){return Object.assign(new Edge(),{gain:param()});}
 createStereoPanner(){return Object.assign(new Edge(),{pan:param()});}
 createBiquadFilter(){return Object.assign(new Edge(),{frequency:param(),Q:param()});}
 createDynamicsCompressor(){return new Edge();}
 createMediaStreamSource(stream){return stream.source;}
 decodeAudioData(){return {duration:.1};} // no asset data or sound output
 createBuffer(channels,length,rate){
  const pcm=new Float32Array(length);return {getChannelData:()=>pcm,duration:length/rate,pcm};
 }
 createBufferSource(){
  const ctx=this;
  return Object.assign(new Edge(),{playbackRate:param(),start(at=ctx.currentTime){
   if(!this.buffer.pcm)return;
   this.at=at;this.end=at+this.buffer.duration;ctx.radio.push(this);
  },stop(){this.end=0;}});
 }
 // Count non-silent remote sources still connected to the output, not just timestamps or references.
 connected(){return this.radio.filter(source=>{
  if(this.closed||source.end<=this.currentTime||!source.buffer.pcm[0])return false;
  for(let n=source;n;n=n.next){if(n.gain?.value===0)return false;if(n===this.destination)return true;}
  return false;
 });}
 playing(){return this.connected().filter(source=>source.at<=this.currentTime);}
 live(){return this.playing().length;}
}
const streams=()=>{
 const t={stop(){this.stopped=true;}};tracks.push(t);
 const stream={getAudioTracks:()=>[t],getTracks:()=>[t],source:new Edge()};
 if(defer)return new Promise(resolve=>{defer=()=>resolve(stream);});
 return Promise.resolve(stream);
};
const context=vm.createContext({ArrayBuffer,Uint8Array,Float32Array,Int16Array,
 console,performance:{now:()=>0},innerWidth:1,innerHeight:1,requestAnimationFrame(){},setTimeout(){},
 document:{createElement:elem,getElementById:$,createTextNode:s=>s,querySelectorAll:()=>[],documentElement:elem(),
  addEventListener:(name,fn)=>{events[name]=fn;}},
 window:{addEventListener:(name,fn)=>{events[name]=fn;}},location:{host:'lab'},localStorage:{getItem:()=>null,setItem(){}},
 navigator:{mediaDevices:{getUserMedia:streams}},fetch:async()=>({ok:true,arrayBuffer:()=>new ArrayBuffer(0)}),
 WebSocket:class {constructor(){wireUI=this;this.readyState=1;}send(data){if(typeof data!=='string')sent.push(Buffer.from(data));}},
 AudioContext:Clock,sampleRate:48000,registerProcessor:(name,cls)=>{Processor=cls;},
 AudioWorkletProcessor:class {port={};},AudioWorkletNode:class extends Edge {
  constructor(){super();this.processor=new Processor();this.port={};nodes.push(this);
   this.processor.port.postMessage=data=>this.port.onmessage({data:data.slice()});}
 }});
const modules=new Map();
function load(name){
 if(!modules.has(name)){
  const body=name==='./stage.js'?'export class Ocean {prepare(){} reset(){} snapshot(){}}':
   readFileSync(new URL('../../Playtest/src/'+name,import.meta.url),'utf8');
  modules.set(name,new vm.SourceTextModule(body,{context,identifier:name}));
 }
 return modules.get(name);
}
for(const name of ['./pcm.js','./flight.js']){const mod=load(name);await mod.link(load);await mod.evaluate();}
wireUI.onopen();
const click=dataset=>events.click({target:{closest:()=>({dataset,blur(){}})}});
const key=(code='KeyV',repeat=false)=>events.keydown({code,repeat,preventDefault(){}});
const up=()=>events.keyup({code:'KeyV'});
const frame=data=>wireUI.onmessage({data});
async function enter(){$('pause').hidden=true;click({mode:'join'});await $('commission').onsubmit({preventDefault(){}});frame(states[0]);assert.equal($('game').hidden,false);}
const chunk=new Float32Array(128).fill(.25);
function speak(node=nodes.at(-1)){
 for(let i=0;i<8;i++)node.processor.process([[chunk]]);
}
await enter();
for(let round=0;round<3;round++)for(const state of states){
 frame(state);const before=sent.length;
 key();await next();const node=nodes.at(-1),track=tracks.at(-1);speak();up();
 assert.equal(track.stopped,true);assert.equal(node.processor.process([[]]),false);
 node.port.onmessage({data:new Int16Array(320)}); // already queued before key-up
 assert.equal(sent.length,before+1);assert.deepEqual(sent.at(-1),expected);
}
// An old permission grant and a posted block must not hijack a new press.
defer=true;key();const late=defer,old=tracks.at(-1),prior=nodes.at(-1);up();defer=null;
key();await next();late();await next();assert(old.stopped&&!tracks.at(-1).stopped);
const before=sent.length;prior.port.onmessage({data:new Int16Array(320)});speak();assert.equal(sent.length,before+1);
click({ui:'sound'});assert(tracks.at(-1).stopped);const n=tracks.length;up();key();await next();
assert.equal(tracks.length,n);click({ui:'sound'});key('KeyV',true);assert.equal(tracks.length,n);up();
for(const [stop,resume] of [
 [()=>events.blur({target:context.window}),()=>events.focus()],
 [()=>{context.document.hidden=true;events.visibilitychange();},()=>{context.document.hidden=false;events.visibilitychange();}],
 [()=>key('Escape'),()=>key('Escape')],
 [()=>tracks.at(-1).onended(),null]
]){
 key();await next();const t=tracks.at(-1),count=tracks.length;assert(!t.stopped);stop();assert(t.stopped);
 if(resume){key();await next();assert.equal(tracks.length,count,'capture reopened behind a gate');resume();}
 key('KeyV',true);await next();assert.equal(tracks.length,count,'held V restarted capture');up();
}
// Muting while permission is pending must invalidate the grant, even after a rapid unmute.
defer=true;key();const pending=defer,denied=tracks.at(-1),numNodes=nodes.length;
click({ui:'sound'});click({ui:'sound'});defer=null;pending();await next();
assert(denied.stopped);assert.equal(nodes.length,numNodes);up();
// WebCodecs: a read can complete after cancellation. Its data must be closed, never sent.
context.MediaStreamTrackProcessor=class {
 readable={getReader:()=>reader={read(){return new Promise(resolve=>this.deliver=resolve);},cancel:async()=>{}}};
};
function deliver(r){let closed=false;r.deliver({value:{numberOfFrames:960,sampleRate:48000,copyTo:a=>a.fill(.25),close(){closed=true;}}});return ()=>closed;}
key();await next();const sentAt=sent.length;const closed=deliver(reader);await next();
assert(closed());assert.equal(sent.length,sentAt+1);assert.deepEqual(sent.at(-1),expected);
const stale=reader;up();key();await next();const staleClosed=deliver(stale);await next();
assert(staleClosed());assert.equal(sent.length,sentAt+1);assert(!tracks.at(-1).stopped);up();
key();await next();const afterMute=reader;click({ui:'sound'});click({ui:'sound'});
const muteClosed=deliver(afterMute);await next();assert(muteClosed());assert.equal(sent.length,sentAt+1);up();
console.log('PASS Flight JS: real Bridge snapshots, worklet + WebCodecs, key-up, delayed grant, mute, focus, pause');
const burst=dense.map(b=>Uint8Array.from(Buffer.from(b,'base64')).buffer);
for(let slot=0;slot<32;slot++){
 burst.forEach(frame);audio.currentTime+=.02;
 if(slot>=2){
  assert.equal(audio.live(),11,'missing or overlapping remote voice');
  assert.equal(new Set(audio.playing().map(s=>s.buffer.pcm[0])).size,11,'repeated remote PCM');
 }
}
audio.currentTime+=.31;assert.equal(audio.live(),0,'12-seat radio did not expire');
assert(!audio.radio.some(s=>s.end>audio.currentTime));
console.log('PASS Flight JS: 11 simultaneous remote voices; all expired');
function remote(){for(let i=0;i<4;i++)frame(wire);audio.currentTime+=.05;assert.equal(audio.live(),1,'expected live remote PCM');}
function checkTail(label){
 const tail=Math.max(0,...audio.connected().map(source=>source.end-audio.currentTime));
 if(tail>0)open.push(`${label} (${Math.round(tail*1000)} ms)`);
 audio.currentTime+=.02;
 audio.currentTime+=.29;assert.equal(audio.live(),0,'past remote expiry');
 assert(!audio.radio.some(s=>s.end>audio.currentTime),'remote source remains scheduled');
}
remote();click({ui:'sound'});const mutedCount=audio.radio.length;frame(wire);assert.equal(audio.radio.length,mutedCount);
audio.currentTime+=.005;click({ui:'sound'});checkTail('rapid mute/unmute');
for(const [label,stop] of [['leave',()=>click({ui:'leave'})],['host loss',()=>frame(lost)]]){
 key();await next();remote();stop();assert(tracks.at(-1).stopped);up();
 const count=audio.radio.length;frame(wire);assert.equal(audio.radio.length,count,'late packet reopened radio in menu');
 checkTail(label);await enter();
}
key();await next();remote();wireUI.onclose({code:1006});assert(tracks.at(-1).stopped);checkTail('UI socket close');
assert(tracks.every(t=>t.stopped));
console.log('PASS no capture or scheduled remote speech past 310 ms');
if(open.length){console.log('OPEN connected prior voice after: '+open.join(', '));if(process.argv.includes('--strict'))process.exitCode=1;}
