// A real worklet process() return value of true requests continued processing
// even with no active input. A detached push-to-talk node has no tail to play.
import assert from 'node:assert/strict';
let Processor;
const emitted=[];
globalThis.AudioWorkletProcessor=class {port={postMessage:data=>emitted.push(data.slice())}};
globalThis.registerProcessor=(name,cls)=>{assert.equal(name,'radio-sampler');Processor=cls;};
globalThis.sampleRate=48000;
await import('../../Playtest/src/pcm.js');
let orphaned=0;
for(let press=0;press<32;press++){
 const value=press%2===0 ? .25 : -.5;
 globalThis.sampleRate=[48000,44100,16000,96000][press%4];
 const processor=new Processor(),chunk=new Float32Array(128).fill(value);
 // Supply one whole packet and a partial next one. Alternate polarity between presses.
 const quanta=Math.ceil(sampleRate*.03/chunk.length);
 for(let q=0;q<quanta;q++)assert.equal(processor.process([[chunk]]),true);
 assert.equal(emitted.length,press+1,'partial block from previous press escaped');
 assert.equal(emitted.at(-1).length,320);
 assert(emitted.at(-1).every(x=>x===Math.round(32767*value)),'old samples mixed into a new press');
 if(processor.process([[]]))orphaned++;
 assert.equal(emitted.length,press+1,'disconnect emitted audio');
}
assert.equal(orphaned,0,`detached worklets requesting continued processing: ${orphaned}`);
console.log('PASS 32 worklet detachments; no orphan keep-alives');
