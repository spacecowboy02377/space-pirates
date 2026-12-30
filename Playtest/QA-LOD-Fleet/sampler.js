// Fixed 16 kHz/20 ms mono frames for the shared radio. Keep fractional phase across callbacks.
export class Sampler {
 constructor(emit){this.emit=emit;this.frame=new Int16Array(320);this.phase=this.n=this.sum=this.count=0;}
 append(source,rate){
  for(const x of source){
   this.sum+=x;this.count++;this.phase+=16000;
   if(this.phase<rate)continue;
   this.phase-=rate;this.frame[this.n++]=Math.round(Math.max(-1,Math.min(1,this.sum/this.count))*32767);this.sum=this.count=0;
   if(this.n===this.frame.length){this.emit(this.frame);this.n=0;}
  }
 }
}
