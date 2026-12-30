// Offline replay of actual command-driven snapshots against both geometry builders.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {Scene} from '../../Playtest/node_modules/three/build/three.module.js';
import {Grapnels} from '../../Playtest/src/grapnels.js';

const dll=fileURLToPath(new URL('./bin/Release/net8.0/Check.dll',import.meta.url));
const frames=execFileSync('dotnet',[dll,'--parity'],{encoding:'utf8',maxBuffer:24*1024*1024});
const scene=new Scene(),fx=new Grapnels(scene),released=new Set();
let samples=0,rods=0,worst=0;
for(const text of frames.trim().split(/\r?\n/)){
  const {key,stage,ticks,viewer,world:w,line}=JSON.parse(text),where=`${key} ${stage} ${ticks}`;
  if(!ticks)fx.reset();
  const h=w.people.find(p=>p.id===viewer),s=w.ships.find(v=>v.id===(h.aboard||h.ship));
  fx.draw(w,s,h,1/30);samples++;
  const [mesh]=scene.children,g=mesh?.geometry;
  assert.equal(!!mesh?.visible,stage==='active',where);
  assert.equal(g?.drawRange.count??0,line.length*24,where);
  if(stage==='released')released.add(key);
  for(const [k,want] of line.entries()){
    const p=g.attributes.position;
    for(const [offset,j] of [[0,0],[5,3]]){
      // Opposite corners of the first and third faces recover a rod's ring centre.
      const i=k*24+offset;
      const error=Math.hypot((p.getX(i)+p.getX(i+12))*.5+want[j],
        (p.getY(i)+p.getY(i+12))*.5-want[j+1],(p.getZ(i)+p.getZ(i+12))*.5-want[j+2]);
      assert(error<.002,`${where} rod ${k}: ${error} m`);worst=Math.max(worst,error);
    }
    rods++;
  }
}
fx.reset();assert.equal(scene.children.length,0);
assert.deepEqual([...released],['broadside','bow','return','accept','execute','expire']);
console.log(`${samples} real snapshots, ${rods} rods, max error ${(worst*1000).toFixed(3)} mm; released: ${[...released].join(', ')}`);
