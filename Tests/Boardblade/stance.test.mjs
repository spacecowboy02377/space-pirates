import test from 'node:test';
import assert from 'node:assert/strict';
import {scene,takes,V} from './fixture.mjs';
import {marker,grip} from './points.mjs';
for(const key of Object.keys(takes))test(key+': separate the guard, commitment and return',()=>{
 const f=scene(key),a=f.attacker,b=f.victim,gun=f.action==='bullet';
 const forward=b.position.clone().sub(a.position).normalize(),right=V(0,1,0).cross(forward),r=[];
 for(let i=0;i<=24;i++){
  f.draw(i);const edge=marker(a,f.rank,gun),tip=edge.clone().sub(a.position),hand=grip(a,f.rank,gun).sub(a.position);
  r.push({side:tip.dot(right),height:tip.y,reach:tip.dot(forward),wrist:hand.dot(right)});
  assert.ok(tip.y>.23,'weapon through deck');
  if(gun&&i<=10){
   const bore=edge.clone().sub(marker(a,f.rank,true,true)).normalize(),aim=V(0,1.24,.14).applyMatrix4(b.matrix).sub(edge).normalize();
   assert.ok(bore.dot(aim)>.9995,`live barrel misses chest: ${bore.dot(aim)}`);
  }
 }
 if(gun){
  for(const i of [4,9]){
   assert.ok(r[i].wrist<-.43&&r[i].side<-.37,`grip or muzzle hidden in coat: ${JSON.stringify(r[i])}`);
   assert.ok(r[i].reach>(i===4?.61:.69),'weapon retracted at hit');
  }
  assert.ok(r[9].reach>r[4].reach+.025,'lost recoil');
 }else{
  assert.ok(r[2].height>1.65&&r[2].side>.85,`low guard: ${JSON.stringify(r[2])}`);
  assert.ok(Math.abs(r[6].side)<.43&&r[6].reach>1.34,`missed cut: ${JSON.stringify(r[6])}`);
  assert.ok(r[12].side<-.42&&r[12].reach<1.27&&r[2].height-r[12].height>.75,`second forward jab instead of follow-through: ${JSON.stringify(r[12])}`);
 }
 assert.ok(!a.getObjectByName('PoseRig')?.visible,'late recovery');f.fence.reset();
});
