import assert from 'node:assert/strict';
import * as T from 'three';
import {BreachFX as Stock} from './.work/stock/Playtest/src/breach-fx.js';
import {BreachFX as Trial} from './.work/trial/Playtest/src/breach-fx.js';
import {Debris as Marks} from './.work/stock/Playtest/src/ships.js';
import {Debris as TrialMarks} from './.work/trial/Playtest/src/ships.js';
const {stock,trial}=globalThis.rows;
const vec=(x=0,y=0,z=0)=>new T.Vector3(x,y,z),point=p=>vec(-p.x,p.y,p.z);
function setup(candidate){
 const scene=new T.Scene(),fx=candidate?new Trial(scene):new Stock(scene),marks=candidate?new TrialMarks(scene,new T.Group()):new Marks(scene,new T.Group());
 const cabin=new T.Group(),fleet=new Map();scene.add(cabin);fx.bind(marks.scars,cabin);
 function draw(row){
  const {packet:{world:w,id},phase}=row,h=w.people.find(t=>t.id===id),s=w.ships.find(t=>t.id===(h.aboard||h.ship));
  const b=w.holes[0];
  for(const a of w.ships){
   if(!fleet.has(a.id))fleet.set(a.id,{root:new T.Group(),damage:{anchor:new Map()},sections:[]});
   const t=fleet.get(a.id).root,v=point(a.p).normalize(),f=point(a.f).normalize();
   t.quaternion.setFromRotationMatrix(new T.Matrix4().makeBasis(vec().crossVectors(v,f).normalize(),v,f));t.position.copy(point(a.p));
   if(a===s){cabin.position.copy(t.position);cabin.quaternion.copy(t.quaternion);}
  }
  marks.sync(w,s,h,fleet,cabin);fx.time=phase;fx.draw(w,s,h,0);
  const mark=b&&marks.scars.get(b.id),normal=mark&&vec(0,0,1).applyQuaternion(mark.quaternion);
  const pos=fx.pos,verts=[],tiles=[];
  for(let k=0;k<fx.count;k++){
   const p=vec().fromBufferAttribute(pos,k);assert.ok(Number.isFinite(p.x+p.y+p.z));verts.push(p);
   if(k%4===0)tiles.push(Math.floor(fx.uv.getX(k)*4)+4*Math.floor(fx.uv.getY(k)*4));
  }
  return {b,h,s,mark,normal,verts,tiles};
 }
 return {scene,fx,marks,cabin,fleet,draw};
}
const A=setup(false),B=setup(true);
const pick=(name,src=trial)=>src.find(r=>r.name===name);
for(const key of ['05','24','quarter','02','10','keel']){
 const row=pick(key+'-4'),old=A.draw(row),out=B.draw(row),{b,normal:n,mark}=out;
 const end=Math.abs(b.at.z)>19.99;
 const expect=b.zone===3?vec(0,1,0):end?vec(0,0,-Math.sign(b.at.z)):vec(Math.sign(b.at.x));
 assert.equal(mark.parent,B.cabin);
 if(end)assert.ok(Math.abs(old.normal.dot(expect))<.001,'stock should reproduce transverse jet');
 assert.ok(n.dot(expect)>.999,key+' socket not perpendicular to the actual seam: '+n.toArray());
 assert.ok(B.fx.n.dot(expect.applyQuaternion(B.cabin.quaternion))>.999,key+' jet misaligned with socket');
 assert.ok(Math.hypot(mark.position.x+T.MathUtils.clamp(b.at.x,-3.6,3.6),mark.position.z-T.MathUtils.clamp(b.at.z,-15,15))<1.7,'out of walk-up range');
 assert.equal(out.tiles.filter(t=>t===0).length,4,'duplicated jet');
 assert.equal(out.verts.length,old.verts.length,'sheet budget');
}
console.log('PASS measured side / bow / stern / keel plane normals and walk-up range');
function unpair(row){const clean=structuredClone(row);clean.packet.world.events.pop();return clean;}
function changed(a,b){return a.tiles.filter((t,k)=>t!==b.tiles[k]).length;}
for(const key of ['02','05','10','24','quarter','keel']){
 let hot=0;
 for(let i=0;i<=18;i++){
  const r=pick(key+'-'+i),a=A.draw(r),b=B.draw(r),muted=B.draw(unpair(r));
  assert.equal(changed(a,A.draw(unpair(r))),0,'expected no stock transient in pressure sheet');
  assert.equal(a.verts.length,b.verts.length);assert.equal(b.tiles.filter(t=>t===0).length,4);
  assert.deepEqual(b.verts.slice(0,4*29),muted.verts.slice(0,4*29),'jet and swarf displaced');
  const count=changed(b,muted);
  if(i<15){assert.ok(count>=8&&count<=15,key+': missing short lit shower at '+i);hot++;}
  else assert.deepEqual(b.verts,muted.verts,'stale chips');
 }
 assert.equal(hot,15);
}
console.log('PASS transient on impact only; exact pressure sheet size and ordinary steady state');

// The managed batch writes Unity world XYZ/UV. Flight already mirrored X;
// factor out pre-existing 04.5 side/grille origin differences, not end cap errors.
assert.equal(stock.length,trial.length);
const machine=setup(true),stockMachine=setup(false);
let maxError=0,maxUV=0,checked=0,maxOffset=0,maxChip=0;
for(let j=0;j<trial.length;j++){
 const row=trial[j],ref=stock[j];assert.equal(row.name,ref.name);assert.deepEqual(row.packet,ref.packet,'simulation or UI changed');
 const {verts,b,h,mark,tiles,s}=machine.draw(row),old=stockMachine.draw(ref),fx=machine.fx;
 const bytes=Buffer.from(row.vertices,'base64');assert.equal(bytes.length,verts.length*20,row.name+' count');
 if(!verts.length)continue;
 const diff=vec();
 if(h.room===0&&Math.abs(b.at.z)<19.99){
  diff.x=T.MathUtils.clamp(b.at.x,-4.2,4.2)-T.MathUtils.clamp(b.at.x,-4.25,4.25);
  diff.y=b.zone===3?.02:-.21;
  diff.applyQuaternion(machine.cabin.quaternion);
 }
 maxOffset=Math.max(maxOffset,diff.length());
 for(let i=0;i<verts.length;i++){
  const p=vec(-bytes.readFloatLE(i*20),bytes.readFloatLE(i*20+4),bytes.readFloatLE(i*20+8));
  const d=p.sub(diff).distanceTo(verts[i]);maxError=Math.max(maxError,d);checked++;
  maxUV=Math.max(maxUV,Math.abs(bytes.readFloatLE(i*20+12)-fx.uv.getX(i)),Math.abs(bytes.readFloatLE(i*20+16)-fx.uv.getY(i)));
  assert.ok(d<.002&&maxUV===0,`${row.name} vertex ${i}: gap ${d}, UV ${maxUV}`);
  if(tiles[i>>2]===15){
   const local=verts[i].clone().sub(fx.origin);maxChip=Math.max(maxChip,local.length());
   assert.ok(local.dot(fx.n)>.1&&local.length()<2.7,'chip outside wound neighborhood');
  }
 }
 if(h.room===0&&b.open){
  const throat=verts[0].clone().lerp(verts[1],.5).addScaledVector(fx.n,-.13);
  assert.ok(throat.distanceTo(mark.getWorldPosition(vec()))<.0005,'disconnected rendered throat '+row.name);
  assert.equal(mark.userData.drone.visible,!!(b.worker||b.done));
 }
 if(!b.open||b.worker||b.done||h.room!==0)assert.ok(!tiles.includes(15));
 if(!b.open)assert.ok(!tiles.includes(0));
 if(h.room!==0||(row.age>=15&&Math.abs(b.at.z)<19.99))assert.deepEqual(verts,old.verts,'steady-state regression '+row.name);
}
console.log('PASS identical packets & managed UVs; reflected managed-vs-Flight comparison',JSON.stringify({samples:trial.length,checked,maxError,maxOffset,maxUV,maxChip}));
const bound=setup(true),attached=pick('10-4');
const anchor=bound.draw(attached),marker=anchor.mark;
for(const way of ['hidden','missing','otherParent']){
 if(way==='hidden')marker.visible=false;
 if(way==='missing')bound.marks.scars.delete(anchor.b.id);
 if(way==='otherParent'){marker.visible=true;bound.scene.add(marker);bound.marks.scars.set(anchor.b.id,marker);}
 bound.fx.draw(attached.packet.world,anchor.s,anchor.h,0);
 assert.equal(bound.fx.count,0,'must not synthesize a jet for '+way+' cabin mark');
}
