import {Sampler} from './sampler.js';
class RadioSampler extends AudioWorkletProcessor {
 constructor(){super();this.bus=new Sampler(frame=>this.port.postMessage(frame));}
 process(inputs){
  const input=inputs[0]?.[0];
  // Disconnected on key-up. No tail: don't keep running a processor per old press.
  if(!input)return false;
  this.bus.append(input,sampleRate);return true;
 }
}
registerProcessor('radio-sampler',RadioSampler);
