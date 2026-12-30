// Drive the actual Flight stage, vessel pose, camera, scope and HUD on the CPU.
// Empty THREE groups stand in for meshes; no WebGL context, server or browser.
import {readFileSync,writeFileSync} from 'node:fs';
import {pathToFileURL} from 'node:url';
import {resolve} from 'node:path';
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Vessel} from '../../Playtest/src/ships.js';

const src=new URL('../../Playtest/src/',import.meta.url);
const text=readFileSync('stage.js','utf8').replaceAll("from './",`from '${src.href}`)
  .replace(`from '${src.href}hud.js'`,"from './hud.mjs'")
  .replace("from 'three'",`from '${new URL('../node_modules/three/build/three.module.js',src).href}'`);
writeFileSync('stage.mjs',text);
writeFileSync('hud.mjs',readFileSync('hud.js'));
const {Ocean}=await import(pathToFileURL(resolve('stage.mjs')));
const {Readout}=await import(pathToFileURL(resolve('hud.mjs')));
const glyphs=JSON.parse(readFileSync('plex.json','utf8'));
const width=(text,px)=>[...text].reduce((n,ch)=>n+(glyphs[px][ch]??px),0);
const token=id=>id<0?'B'+(-id):'P'+id;
const results=[];
const frames=readFileSync('frames.jsonl','utf8').trim().split('\n').map(s=>JSON.parse(s));

// DOM output sink: record text passed into the real Readout.paint. Layout is
// checked independently with shipped font metrics, not simulated by these nodes.
function el(localName){
  return {localName,dataset:{},children:[],classList:{toggle(){}},style:{setProperty(){}},
    append(...nodes){this.children.push(...nodes)},prepend(...nodes){this.children.unshift(...nodes)},
    replaceChildren(...nodes){this.children=nodes},querySelector:()=>el('child')};
}
function hud(packet,home,h){
  const elements={};const get=id=>elements[id]??=el('div');
  globalThis.document={getElementById:get,createElement:el,createTextNode:text=>({textContent:text})};
  const panel=new Readout();panel.radar=()=>{};
  panel.paint(packet,home,h,'',0,{x:0,y:0});
  const own=get('health').children[0].textContent;
  return {own,duel:get('readiness').textContent,target:get('target').textContent};
}
function draw(packet,screenWidth,screenHeight){
  globalThis.innerWidth=screenWidth;globalThis.innerHeight=screenHeight;
  globalThis.document={querySelectorAll:()=>[]};
  const {world:w,ui,self,markers}=packet,h=w.people.find(p=>p.id===self),home=w.ships.find(s=>s.id===h.ship);
  const plates=[];
  const ctx={save(){},restore(){},clearRect(){},beginPath(){},moveTo(){},lineTo(){},closePath(){},stroke(){},fillRect(){},
    measureText(label){return {width:width(label,parseInt(this.font))}},translate(){},
    fillText(label,x,y){plates.push({text:label,tint:this.fillStyle,x,y,width:width(label,parseInt(this.font))})}};
  const stage=Object.assign(Object.create(Ocean.prototype),{ctx,scope:{hidden:false},people:new Map(),fleet:new Map(),
    fx:{sync(){},scars:new Map()},yard:{clone:()=>new T.Group()},cabin:new T.Group(),market:new T.Group(),
    pose:new T.Quaternion(),look:new T.Matrix4(),post:{},camera:new T.PerspectiveCamera(51,screenWidth/screenHeight,.14,12000)});
  for(const s of w.ships){
    const vessel=Object.assign(Object.create(Vessel.prototype),{design:s.design,root:new T.Group(),next:new T.Vector3(),rotation:new T.Quaternion(),axis:new T.Matrix4()});
    stage.fleet.set(s.id,vessel);
  }
  stage.snapshot(packet,home,h);
  for(const boat of stage.fleet.values()){
    boat.root.position.copy(boat.next);boat.root.quaternion.copy(boat.rotation);
  }
  const root=stage.fleet.get(stage.s.id).root;
  if(stage.cabin.visible){stage.cabin.quaternion.copy(root.quaternion);stage.cabin.position.copy(root.position)}
  stage.observe(1/30,false);stage.scopePaint(w,stage.s,h,{x:0,y:0},root);
  const labels=hud(packet,home,h);
  const picked=markers.map((id,index)=>{
    const p=w.people.find(x=>x.id===id),position=stage.people.get(id).getWorldPosition(new T.Vector3());
    const feet=position.clone().project(stage.camera);
    const ndc=position.addScaledVector(new T.Vector3(0,1,0).applyQuaternion(root.quaternion),2.12).project(stage.camera);
    const pins=stage.placards.placed.filter(q=>!q.repair&&q.id===id);
    assert.equal(pins.length,1,'missing or duplicate pin: '+id);
    const {x,y,box,text}=pins[0];
    assert.ok(box&&Math.abs(x-(ndc.x+feet.x+2)*screenWidth/4)<=.51&&Math.abs(y-(2-ndc.y-feet.y)*screenHeight/4)<=.51,'pin left its hand: '+id);
    const target=plates.filter(t=>t.text.replace(/^› /,'').startsWith(token(id)+' '));
    assert.equal(target.length,1,'projected hand missing or duplicated: '+id);
    const hit=target[0];
    assert.ok(hit.text===text&&hit.x===box.x+box.width/2+1&&hit.y===box.y+box.height/2&&hit.width<=box.width-2,'wrong caption: '+id);
    assert.equal(hit.tint==='#ffce81',id===ui.foe,'wrong Flight focus');
    assert.equal(hit.tint==='#8af3ea',ui.foe===0,'wrong Flight allegiance');
    assert.ok(hit.text.endsWith('  '+Math.ceil(p.hp)+' HP'),'wrong HP');
    const plain=hit.text.replace(/^› /,'');
    return {...hit,id,box,correct:plain.startsWith(token(id)+' ')&&hit.text===packet.native[index]};
  });
  const [a,b]=picked.map(t=>t.box);
  const separated=a.x+a.width<=b.x||b.x+b.width<=a.x||a.y+a.height<=b.y||b.y+b.height<=a.y;
  const match=labels.own.startsWith(token(self)+' ')&&(!ui.foe||labels.duel.startsWith(token(ui.foe)+' '))&&labels.target.startsWith('#'+ui.locked+' ');
  results.push({phase:packet.phase,screenWidth,screenHeight,foe:ui.foe,pick:ui.pick,markers:picked,...labels,match,separated});
}
for(const frame of frames)for(const [w,h] of [[800,500],[1260,780],[1920,1080]])draw(frame,w,h);
writeFileSync('flight.json',JSON.stringify(results));
