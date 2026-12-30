import assert from 'node:assert/strict';
import {existsSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';

const src=new URL('../../Playtest/src/manometer.js',import.meta.url);
assert.ok(existsSync(src),'missing Flight cabin manometer');
const {Manometer}=await import(src);
const cabin=new T.Group(),dial=new Manometer(cabin),root=cabin.children[0];
assert.ok(root.isGroup&&!root.visible&&cabin.children.length===1);
const [casework,needle,alarm]=root.children;
const hand={ship:41,room:0,aboard:0},ship={id:41,mode:0,air:4};
const hold=new Set(),assets=[casework.material,casework.material.map];
let triangles=0;
for(const o of root.children){
 assert.ok(o.isMesh&&o.material===casework.material&&!o.castShadow&&!o.receiveShadow);
 assert.ok(o.material.depthTest&&o.material.depthWrite&&!o.material.transparent);
 assets.push(o.geometry);triangles+=o.geometry.index.count/3;
}
assert.ok(triangles<1000&&assets.length===5,`excess geometry: ${triangles}`);
for(const item of assets)item.addEventListener('dispose',()=>{assert.ok(!hold.has(item),'double disposal');hold.add(item);});
const versions=()=>root.children.map(o=>[o.geometry.index.version,o.geometry.attributes.position.version,o.geometry.attributes.uv.version]);
const initial=versions();
function check(kpa,shown=true){
 ship.pressure=kpa;dial.draw(ship,hand);assert.equal(root.visible,shown,'visibility: '+kpa);
 if(!shown)return;
 assert.equal(alarm.visible,kpa<=28,'warning must be pressure only, not reserve');
 const expected=(125-2.5*Math.min(100,Math.max(kpa,0)))*Math.PI/180;
 assert.ok(Math.abs(needle.rotation.z-expected)<.00001,'calibration '+kpa);
 assert.equal(ship.pressure,kpa);assert.deepEqual(versions(),initial,'per-sample geometry upload');
}
for(const k of [100,88.25,50,28.01,28,27.99,0,-1,12,28,28.01,100,170])check(k);
for(const k of [NaN,Infinity,undefined])check(k,false);
for(hand.room=1;hand.room<=7;hand.room++)check(30,false);
hand.room=0;hand.aboard=74;check(79,false);ship.id=74;check(9);ship.mode=3;check(0,false);ship.mode=4;check(0,false);
ship.mode=5;check(78);dial.reset();assert.ok(!root.visible);check(5);dial.reset();check(88);
for(let i=0;i<10000;i++){ship.pressure=i%101;dial.draw(ship,hand);}
assert.deepEqual(versions(),initial);assert.equal(hold.size,0);
dial.dispose();dial.dispose();dial.reset();dial.draw(ship,hand);
assert.ok(!root.visible&&!root.parent&&cabin.children.length===0&&hold.size===assets.length);
console.log(`Flight: pressure sweep, alarm, boarder, reset, ${triangles} triangles, ${hold.size} releases, 10000 updates without mesh writes`);
