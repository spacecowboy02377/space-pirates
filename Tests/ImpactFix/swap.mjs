// Check Three.js instance counts and held transforms across viewpoint changes.
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {Group, Scene} from '../../Playtest/node_modules/three/build/three.module.js';
import {Debris} from '../../Playtest/src/ships.js';
import {Salvos} from '../../Playtest/src/salvos.js';

const scene=new Scene(),cabin=new Group(),robot=new Group(),fleet=new Map();
const fx=new Debris(scene,robot),cold=new Debris(new Scene(),robot),rounds=new Salvos(scene);
let name;
for(const line of readFileSync('tape.jsonl','utf8').trim().split(/\r?\n/)){
 const {test,type,w,gun,foe}=JSON.parse(line);
 if(type!=='view')continue;
 if(name!==test){name=test;fx.reset();rounds.reset();fleet.clear();}
 const before=JSON.stringify(w);
 for(const s of w.ships)if(!fleet.has(s.id))fleet.set(s.id,{root:new Group(),damage:{anchor:new Map()},sections:[]});
 function draw(id,dt){
  const h=w.people.find(q=>q.id===id),s=w.ships.find(q=>q.id===h.ship);
  const old=fx.particles.length;fx.sync(w,s,h,fleet,cabin);
  const emitted=fx.particles.length-old;
  fx.draw(dt);rounds.draw(w,s,h,dt);
  assert.equal(fx.sparks.count,fx.particles.length);
  assert.equal(rounds.mesh.geometry.drawRange.count,rounds.count*1.5);
  return [emitted,fx.sparks.count,rounds.count];
 }
 const first=draw(gun,0),matrix=fx.sparks.instanceMatrix.array.slice(0,16*fx.sparks.count);
 const other=draw(foe,0),again=draw(gun,0);
 assert.deepEqual(fx.sparks.instanceMatrix.array.slice(0,16*fx.sparks.count),matrix,'held transforms changed');
 const steps=[first,other,again,draw(gun,1),draw(foe,0)];
 cold.reset();const hand=w.people.find(q=>q.id===gun);
 cold.sync(w,w.ships.find(q=>q.id===hand.ship),hand,fleet,cabin);cold.draw(0);
 assert.equal(before,JSON.stringify(w),'view switch changed world');
 console.log(JSON.stringify({test,frame:w.frame,steps,cold:cold.sparks.count}));
}
for(const line of readFileSync('air.jsonl','utf8').trim().split(/\r?\n/)){
 const {stage,w,emitted}=JSON.parse(line);
 if(stage==='unpaired'){fx.reset();fleet.clear();}
 for(const s of w.ships)if(!fleet.has(s.id))fleet.set(s.id,{root:new Group(),damage:{anchor:new Map()},sections:[]});
 const h=w.people.find(q=>q.id===7),s=w.ships.find(q=>q.id===h.ship);
 fx.sync(w,s,h,fleet,cabin);fx.draw(0);
 assert.equal(fx.sparks.count,stage==='unpaired'?54:0,stage);
 assert.equal(fx.sparks.count,2*emitted,stage+' parity');
 fx.draw(1);fx.sync(w,s,h,fleet,cabin);fx.draw(0);
 assert.equal(fx.sparks.count,0,stage+' held replay');
}
rounds.dispose();fx.reset();cold.reset();
