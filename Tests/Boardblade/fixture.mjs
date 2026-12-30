import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Fencing} from '../../Playtest/src/fencing.js';
import {fitLivery} from '../../Playtest/src/livery.js';
export {T};
export const out=new URL('../../Evidence/Boardblade/',import.meta.url);
export const tag=process.env.BLADE||'live';
export const takes={},axis=process.env.BOARD_AXIS==='1';
for(const line of readFileSync(new URL(axis?'axis.jsonl':'takes.jsonl',out),'utf8').trim().split(/\r?\n/)){
 const r=JSON.parse(line);(takes[r.key]??={})[r.t]=r;
}
export const models=await Promise.all(['Crew','Officer','Captain'].map(async key=>{
 const bytes=readFileSync(new URL(`../../Art/Harbor/Web/${key}.glb`,import.meta.url));
 return (await new GLTFLoader().parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'')).scene;
}));
export const V=(...xyz)=>new T.Vector3(...xyz);
export function scene(key,reflect=true){
 const frames=takes[key],{packet,who,target,idle,rank,action}=frames[24];
 const fence=new Fencing(),parent=new T.Group(),people=new Map();
 const me=packet.world.people.find(p=>p.id===packet.id),hull=me.aboard||me.ship;
 for(const p of packet.world.people){
  if((p.aboard||p.ship)!==hull || ![1,2,4,6].includes(p.room) || p.hp<=0)continue;
  const o=models[p.rank].clone(true);fitLivery(o,p,packet.world.ships.find(s=>s.id===p.ship));
  o.position.set((reflect?-1:1)*p.x,2.1,p.z);o.rotation.y=p.aboard?Math.PI:0;
  people.set(p.id,o);parent.add(o);
 }
 assert.ok(people.has(who)&&people.has(target)&&people.has(idle));
 let previous;
 function draw(i,dt=1/60){
  const t=24+3*Math.floor(i/6),{packet}=frames[t],w=packet.world;
  if(t!==previous)for(const p of w.people){const item=people.get(p.id);if(item)item.rotation.set(0,p.aboard?Math.PI:0,0);}
  previous=t;
  fence.draw(w,w.ships.find(s=>s.id===hull),w.people.find(p=>p.id===me.id),people,dt);parent.updateMatrixWorld(true);
  const trail=parent.children.find(o=>o.isMesh&&o.visible);
  return {trail,world:w};
 }
 for(let n=-24;n<0;n++) draw(n);
 return {key,frames,me,who,target,idle,rank,action,people,fence,parent,draw,attacker:people.get(who),victim:people.get(target),other:people.get(idle)};
}
