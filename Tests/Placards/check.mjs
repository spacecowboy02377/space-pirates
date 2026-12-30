// node --test Tests/Placards/check.mjs — no renderer or network.
import test from 'node:test';
import assert from 'node:assert/strict';
import {existsSync,readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {Placards} from '../../Playtest/src/placards.js';

export function duel(w,h,tab=3,room=4,own=[0,15],foe=[0,4],phase=0){
 const root=new T.Group(),cabin=new T.Group(),a=new T.Group(),b=new T.Group();
 root.rotation.set(phase,-.63*phase,.2*phase);root.position.set(0,1250,0).applyQuaternion(root.quaternion);
 cabin.visible=room===0;cabin.position.copy(root.position);cabin.quaternion.copy(root.quaternion);
 const parent=cabin.visible?cabin:root;parent.add(a,b);
 a.position.set(-own[0],room===0?0:2.1,own[1]);b.position.set(-foe[0],room===0?0:2.1,foe[1]);
 const camera=new T.PerspectiveCamera(51,w/h,.14,12000);
 const scene={s:{id:1},hand:{id:1,room,z:own[1]},packet:{ui:{defending:room===4||room===1,foe:2,tab}},people:new Map([[1,a],[2,b]]),post:{},camera,cabin,market:{visible:false},look:new T.Matrix4(),pose:new T.Quaternion(),fleet:new Map([[1,{root}]])};
 Ocean.prototype.observe.call(scene,1/60,false);
 function px(actor,x,y,z){const p=actor.localToWorld(new T.Vector3(x,y,z)).project(camera);assert(p.z>-1&&p.z<1);return {x:(1+p.x)*w/2,y:(1-p.y)*h/2};}
 const body=actor=>[px(actor,0,2.12,0),px(actor,0,0,0)];
 return {me:body(a),rook:body(b),hole:px(root,4.6,.43+1.18,1.8)};
}
const hit=(a,b,g=0)=>a.x<b.x+b.width+g&&b.x<a.x+a.width+g&&a.y<b.y+b.height+g&&b.y<a.y+a.height+g;
const inside=(a,p)=>p.x>=a.x&&p.y>=a.y&&p.x<=a.x+a.width&&p.y<=a.y+a.height;

test('board-Beacon: bind selected caption to Rook, not to the adjacent nanite repair',()=>{
 const {me,rook,hole}=duel(960,600);
 assert(Math.hypot(rook[0].x-187,rook[0].y-295)<1,'different camera than capture');
 assert(Math.hypot(hole.x-163,hole.y-265)<1,'repair contact witness missed');
 const p=new Placards();p.begin(960,600);
 for(const r of [[12,12,222,143],[12,161,117,48],[12,311,126,150],[592,161,252,259],[370,426,220,33]])p.avoid(...r);
 p.add(7,4,hole,null,'FILLING  3 s',87);p.add(1,5,...me,null,0);
 p.add(-8,2,...rook,'Latch  160',72);p.add(2,0,...rook,'› Rook  240 HP',118);
 const out=p.layout();assert.deepEqual(out.map(o=>o.id),[2,7]);
 assert(rook.every(pt=>inside(out[0].frame,pt)));
 assert(!hit(out[0].box,out[1].box,4));assert(!hit(out[0].box,out[1].frame));
 assert(out[0].box.width>=118 && out[0].box.height>=22);
});

test('slide either side of the pin below a fractional HUD rail without moving the stem',()=>{
 for(const right of [true,false]){
  const p=new Placards();p.begin(960,600);
  p.avoid(16.761906,182.85715,230.85715,66.28571);
  p.avoid(16.761906,292.1905,144.7619,146.28572);
  p.avoid(right?5:150,254,right?126:110,30);
  p.add(2,0,{x:187,y:295},{x:209,y:331},'› P2 Rook  240 HP',136);
  p.add(8,4,{x:141,y:263},null,'FILLING  3 s',84);
  const out=p.layout();assert.deepEqual(out.map(o=>o.id),[2,8]);
  assert.deepEqual(out[1].box,{x:right?154:26,y:254,width:102,height:20});
  assert.deepEqual(out[1].stem,{x:right?145:128,y:262,width:9,height:2});
 }
});

test('current camera: full 18-character focused label with and without Crew/Gunnery',()=>{
 let frames=0;const failures=[];
 for(const [w,h] of [[800,520],[960,600]])for(const tab of [0,3,5])for(const room of [0,1,2,4,6]){
  for(const [x,z,tx,tz] of [[0,15,0,4],[0,-10,-2,0],[3.5,3,-2,-9],[-3.5,-9,2,15],[0,0,-2,-2.4],[3,-1,-3,-1],[-2,0,3,0],[0,0,0,0],[2,2.8,3,3.1],[0,3,-2,13]])for(const phase of [0,1.74,3.14]){
   const {rook,me}=duel(w,h,tab,room,[x,z],[tx,tz],phase);frames++;
   const plan=new Placards();plan.begin(w,h);
   const masks=[[8,8,222,146],[8,157,154,48],[w/2-140,8,280,121],[w-230,8,222,115],[8,h-284,w===960?125:110,147],[8,h-110,195,102],[w/2-213,h-138,426,130],[w/2-112,h-174,224,36],[w-108,h-253,100,245]];
   if(tab)masks.push([w===960?592:476,156,w===960?252:211,h-336]);
   for(const r of masks)plan.avoid(...r);
   plan.add(1,5,...me,null,0);plan.add(2,0,...rook,'› Quartermaster Rook  240 HP',236);
   const focus=plan.layout()[0];
   if(!focus?.box)failures.push({w,h,room,tab,x,z,tx,tz,rook});
   else {
    assert.equal(focus.id,2);assert(focus.box.width>=236);
    for(const [x,y,width,height] of masks)for(const r of [focus.box,focus.stem,focus.frame])assert(!hit(r,{x,y,width,height}));
   }
  }
 }
 assert.equal(failures.length,0,JSON.stringify({frames,failed:failures.length,first:failures.slice(0,3)}));
});

test('near the edge flip inward; no clamped ghosts, no marker on top of an instrument',()=>{
 const plan=new Placards(),at=(x,y)=>({x,y});
 for(const [x,y] of [[8,8],[790,8],[790,510],[8,510]]){
  plan.begin(800,520);plan.add(6,0,at(x,y-6),at(x,y+6),'› Rook  240 HP',118);
  const out=plan.layout();assert.equal(out.length,1,`missing ${x} ${y}`);
  assert(inside(out[0].frame,at(x,y)));
  for (const r of [out[0].frame,out[0].box,out[0].stem])assert(r.x>=5&&r.y>=5&&r.x+r.width<=795&&r.y+r.height<=515);
 }
 plan.begin(800,520);plan.avoid(310,180,245,176);
 for(const x of [-1,805,400,NaN,Infinity])plan.add(6,0,at(x,240),at(x,260),'› Rook  240 HP',118);
 assert.deepEqual(plan.layout(),[]);
});

test('body lock survives crowds; omit impossible captions rather than clipping HP',()=>{
 const p=new Placards();p.begin(800,520);
 const pin=(x,y)=>({x,y});
 for(let n=0;n<32;n++)p.add(n,4,pin(400+Math.round(Math.cos(n)*42),260+Math.round(Math.sin(n)*42)),null,'FILLING  3 s',87);
 p.add(33,0,pin(400,250),pin(400,272),'› Rook  240 HP',118);
 const out=p.layout();assert.equal(out[0]?.id,33);assert(out[0].box);assert(out.length<=6);
 p.begin(800,520);p.add(33,0,pin(400,250),pin(400,272),'long localised label',940);
 const lock=p.layout()[0];assert.equal(lock.id,33);assert.equal(lock.box,null);assert(inside(lock.frame,pin(400,265)));
});

test('a personal deployment can clear the worker’s body; a clipped repair pin never floats',()=>{
 const plan=new Placards();plan.begin(800,520);
 plan.add(1,5,{x:400,y:230},{x:400,y:290},null,0);
 plan.add(8,1,{x:400,y:260},null,'DEPLOYING',67);
 plan.add(9,4,{x:6,y:6},null,'FILLING  3 s',87);
 plan.add(10,2,{x:210,y:180},{x:210,y:209},'Latch  160 HP',-1);
 const results=plan.layout();assert.deepEqual(results.map(p=>p.id),[8]);
 const a=results[0];assert(a.box&&a.stem);assert(!hit(a.box,{x:390,y:224,width:20,height:72},4));
});

if(existsSync('parity.jsonl'))test('identical geometry in the native and Flight leaves; all pairs clear',()=>{
 const rect=r=>r?[r.x,r.y,r.width,r.height]:[0,0,0,0];
 const lines=readFileSync('parity.jsonl','utf8').trim().split(/\r?\n/);assert.equal(lines.length,320);
 let count=0;
 for(const line of lines){
  const {w,h,masks,inputs,output}=JSON.parse(line);
  const p=new Placards();p.begin(w,h);
  for(const m of masks)p.avoid(...m);
  for(const {id,rank,x,y,dx,dy,text,width,body} of inputs.reverse())p.add(id,rank,{x,y},body?{x:x+dx,y:y+dy}:null,text,width);
  const out=p.layout();count+=out.length;
  assert.deepEqual(out.map(({id,rank,text,frame,box,stem})=>({id,rank,text,frame:rect(frame),box:rect(box),stem:rect(stem)})),output);
  const prior=masks.map(([x,y,width,height])=>({x,y,width,height}));
  for(const mark of out){
   const parts=[mark.frame,mark.box,mark.stem].filter(Boolean);
   for(const r of parts){
    assert(r.x>=5&&r.y>=5&&r.x+r.width<=w-5&&r.y+r.height<=h-5);
    assert(!prior.some(b=>hit(b,r,4)));
   }
   prior.push(...parts);
  }
 }
 console.log(`${count} matching marks in ${lines.length} reversed-order frames`);
});
