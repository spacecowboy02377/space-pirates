import assert from 'node:assert/strict';
import {Scene,Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
import {Slipstream} from '../../Playtest/src/slipstream.js';

const scene=new Scene(),dust=new Slipstream(scene);
assert.equal(scene.children.length,1);assert.equal(scene.children[0].visible,false);
const w={frame:0,nodes:[]},h={room:1,hp:240,aboard:0,mine:0,rank:2,ship:1};
const s={id:1,p:{x:0,y:1500,z:0},v:{x:0,y:0,z:0},mode:0};
dust.draw(w,s,h,0);
assert.equal(scene.children.length,1);
const mesh=scene.children[0],{position}=mesh.geometry.attributes;
assert.ok(mesh.visible);
// At the zenith and t=0, the .13 cross-product gives negative sim X.
const wind=new Vector3(.13*.65,.36,.65+.55).normalize();
for(let i=0;i<position.count;i+=8){
 const travel=new Vector3().fromBufferAttribute(position,i+6).sub(new Vector3().fromBufferAttribute(position,i));
 assert.ok(travel.normalize().dot(wind)>.99999,'reflect only X; point tails upwind');
}
console.log(`Flight: ${position.count/8} ribbons on the reflected wind`);
function visible(ship={},hand={},nodes=[]){
 dust.draw({...w,nodes},{...s,...ship},{...h,...hand},0);return mesh.visible;
}
for(let room=0;room<8;room++)assert.equal(visible({},{room}),room===1,`room ${room}`);
for(let mode=0;mode<6;mode++)assert.equal(visible({mode}),mode===0,`mode ${mode}`);
for(const hand of [{hp:0},{mine:4},{aboard:3},{exiled:true},{rank:1},{ship:2}])assert.equal(visible({},hand),false);
assert.equal(visible({docked:true}),false);
assert.equal(visible({p:{x:0,y:1250,z:0}}),false,'within docking reach');
const rock={p:{x:0,y:1450,z:0},cool:0};
assert.equal(visible({},{},[rock]),false,'inside mining reach');
assert.equal(visible({},{},[{...rock,cool:5}]),true,'depleted seam');
console.log('Flight: helm-only open space gating OK');
const head=()=>new Vector3().fromBufferAttribute(position,6),start=head();
dust.draw(w,s,h,1/60);
const movement=head().sub(start);
assert.ok(movement.length()>.08&&movement.length()<.25&&movement.normalize().dot(wind)>.9999,'smooth 60Hz advection between snapshots');
for(let i=0;i<15;i++)dust.draw(w,s,h,1/60);
const held=head();dust.draw(w,s,h,3);
assert.deepEqual(head(),held,'do not free-run when packets stop');
dust.draw({...w,frame:15},s,h,0);dust.draw(w,s,h,0);
assert.deepEqual(head(),start,'rewind must start a new phase');
dust.draw(w,s,h,1/60);
dust.reset();assert.equal(mesh.visible,false);dust.draw(w,s,h,0);
assert.deepEqual(head(),start,'reset is deterministic');
assert.ok(mesh.geometry.attributes.position===position&&mesh.geometry.index.count===24*18);
assert.ok(mesh.material.depthTest&&!mesh.material.depthWrite&&mesh.material.forceSinglePass);
let released=0;
for(const resource of [mesh.material,mesh.geometry,mesh.material.uniforms.metal.value])resource.addEventListener('dispose',()=>released++);
dust.dispose();dust.dispose();dust.reset();dust.draw(w,s,h,0);
assert.equal(scene.children.length,0);assert.equal(released,3);
console.log('Flight stage API: Slipstream(scene), draw(w,s,h,dt), reset(), dispose(); travel, stall, rewind and teardown OK');
