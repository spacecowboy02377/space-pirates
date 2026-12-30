import assert from 'node:assert/strict';
import {Sampler} from '../src/sampler.js';
for(const rate of [16000,32000,44100,48000,96000]){
 const sample=new Float32Array(rate*3);for(let i=0;i<sample.length;i++)sample[i]=.7*Math.sin(i*2*Math.PI*317/rate);
 let count=0,peak=0;const recorder=new Sampler(buf=>{assert.equal(buf.length,320);count++;for(let t of buf)peak=Math.max(peak,Math.abs(t));});
 for(let i=0;i<sample.length;i+=483)recorder.append(sample.subarray(i,i+483),rate);
 assert.equal(count,150);assert(peak>22000&&peak<23000);console.log('PASS',rate,'Hz →',count,'radio packets, peak',peak);
}
