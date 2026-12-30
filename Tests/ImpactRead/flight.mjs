import {readFileSync} from 'node:fs';
import {strict as assert} from 'node:assert';
import {T, documentSink, audioSink} from './cpu.mjs';

// Only staged files; no page, assets, NPM, device, storage or networking. Keep real
// class bodies (including signal loops) intact. Reject divergent source boundaries.
const source=name=>readFileSync('Playtest/src/'+name+'.js','utf8');
const pick=(body,from,to)=>{
 const start=body.indexOf(from),end=to?body.indexOf(to,start+1):body.length;
 assert(start!==-1&&end>start,from);return body.slice(start,end);
};
function load(text,keys){
 const body=text.replace(/^import .*;\s*$/gm,'').replace(/^export /gm,'');
 return Function('T',`"use strict";\n${body}\nreturn {${keys}};`)(T);
}
const {Salvos}=load(source('salvos'),'Salvos');
const {InterceptField}=load(source('intercept-field'),'InterceptField');
const {BreachFX}=load(source('breach-fx'),'BreachFX');
const {Readout}=load(source('hud'),'Readout');
const {Foley}=load(source('audio'),'Foley');
const {Debris}=load([pick(source('assets'),'export const v=','const planetFiles='),
 pick(source('ships'),'const white=','function perforate('),pick(source('ships'),'export class Debris')].join('\n'),'Debris');

class Flight {
 constructor(){
  this.scene=new T.Group();this.salvos=new Salvos(this.scene);this.field=new InterceptField(this.scene);
  this.vents=new BreachFX(this.scene);this.debris=new Debris(this.scene,new T.Group());
  globalThis.document=this.dom=documentSink();this.hud=new Readout();this.hud.radar=()=>{};
  this.audio=new Foley();audioSink(this.audio);this.previous=-1;
  this.fleet=new Map();this.cabin=new T.Group();
 }
 paint(w,h,s,u,dt){
  const {salvos,field,vents,debris,hud,audio}=this;
  globalThis.document=this.dom;const el=id=>this.dom.getElementById(id);
  for(const ship of w.ships)if(!this.fleet.has(ship.id))this.fleet.set(ship.id,{root:new T.Group(),damage:{anchor:new Map()},sections:[]});
  const old=debris.particles.length;debris.sync(w,s,h,this.fleet,this.cabin);
  const sparks=debris.particles.slice(old).map(({p})=>({x:-p.x,y:p.y,z:p.z}));
  debris.draw(dt);vents.draw(w,s,h,dt);field.draw(w,s,h,dt);salvos.draw(w,s,h,dt);
  assert.equal(salvos.mesh.geometry.drawRange.count,salvos.count*1.5);
  const columns=Array(5).fill(0),iris=Array(5).fill(0);
  const buf=salvos.buffer.array;
  for(let i=0;i<salvos.count*5;i+=20){const k=Math.floor(buf[i+3]*5);columns[k]++;if(Math.floor(buf[i+4]*5)===4)iris[k]++;}
  audio.calls=[];audio.update(w,s,h,u);
  hud.paint({world:w,ui:u,online:true},s,h,'',0,{x:0,y:0});
  return {columns,iris,contacts:field.contacts.filter(c=>c.id).map(c=>c.id),field:field.count,vent:vents.count,
   sparks,sounds:audio.calls,hud:{log:el('log').children.map(e=>e.textContent),button:el('primary').children[1].textContent,
    alarm:el('alarm').textContent,ready:el('readiness').textContent}};
 }
 draw(w,id,u){
  const h=w.people.find(p=>p.id===id),s=w.ships.find(p=>p.id===h.ship);
  const dt=this.previous<0?0:(w.frame-this.previous)/30;this.previous=w.frame;
  return {view:this.paint(w,h,s,u,dt),repeat:this.paint(w,h,s,u,0)};
 }
}
const rows=[];let name,gun,foe,rgb;
for(const line of readFileSync('tape.jsonl','utf8').trim().split(/\r?\n/)){
 const {test,type,w,gun:id,foe:other,u,v}=JSON.parse(line);
 if(type!=='view')continue;
 if(name!==test){name=test;gun=new Flight();foe=new Flight()}
 if(!rgb){
  const image=gun.salvos.mesh.material.map.image;
  rgb=Array.from({length:5},(_,k)=>{let i=(32*image.width+64*k+45)*4;return [...image.data.subarray(i,i+4)]});
 }
 const before=JSON.stringify(w);
 rows.push({test,frame:w.frame,own:gun.draw(w,id,u),enemy:foe.draw(w,other,v)});
 assert.equal(before,JSON.stringify(w),'Flight mutated a snapshot');
}
console.log(JSON.stringify({rows,rgb}));
