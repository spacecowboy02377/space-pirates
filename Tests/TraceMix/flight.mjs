// Run unmodified Foley.update, reserve and play. The staged Soundings web sink
// terminates the graph at master and reads only the local PCM bank.
import {readFileSync} from 'node:fs';
import {resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';
import {Foley} from '../../Playtest/src/audio.js';
await import(pathToFileURL(resolve('device.mjs')));

class Ear extends Foley {
  calls=[]; starts=[]; fresh=[];
  play(...args){
    const voice=super.play(...args);
    if(!args[3]){
      this.calls.push(args[0]);
      if(voice){
        this.starts.push(voice.a.trace(this.master));
        this.fresh.push(voice.a);
      }
    }
    return voice;
  }
  packet(w,ui){
    const h=w.people.find(p=>p.id===ui.id),s=w.ships.find(s=>s.id===h.ship);
    this.ctx.currentTime=w.frame/30;this.ctx.sweep();
    this.update(w,s,h,ui);this.ctx.sweep();
    const retained=this.fresh.filter(a=>this.ctx.sources.has(a)).map(a=>a.trace(this.master));
    const row={calls:this.calls,starts:this.starts,retained};
    this.calls=[];this.starts=[];this.fresh=[];
    this.update(w,s,h,ui);
    assert.equal(this.calls.length+this.starts.length,0,'repeat dispatch');
    return row;
  }
}
let previous,bank;
for(const line of readFileSync('tape.jsonl','utf8').trim().split('\n')){
  const {test,w,ears:views}=JSON.parse(line);
  if(!w)continue;
  if(test!==previous){
    previous=test;bank={};
    for(const key of Object.keys(views)){
      const bus=bank[key]=new Ear(assert.fail,assert.fail);
      await bus.begin();bus.start();
    }
  }
  const before=JSON.stringify(w),ears={};
  for(const [key,{id,speed,leaks}] of Object.entries(views))ears[key]=bank[key].packet(w,{id,speed,leaks});
  assert.equal(before,JSON.stringify(w),'mutated world');
  console.log(JSON.stringify({test,frame:w.frame,ears}));
}
