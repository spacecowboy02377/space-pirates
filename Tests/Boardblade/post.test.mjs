import test from 'node:test';
import assert from 'node:assert/strict';
import {scene,takes,T} from './fixture.mjs';
for(const key of Object.keys(takes).filter(k=>takes[k][24].packet.ui.defending))test(key+': accepted action visible on posted deck camera, idle hand untouched',()=>{
 const f=scene(key),signed=f.frames[24].packet.world.events.filter(e=>e.who===f.who&&e.victim===f.target);
 assert.equal(signed.length,1);assert.equal(signed[0].kind,f.action);
 assert.equal(f.other.children.length,2);const rest=f.other.matrix.clone();assert.ok(f.other.quaternion.equals(new T.Quaternion()));
 let active=0;
 for(let n=0;n<=33;n++){
  const actors=[f.attacker,f.victim],before=actors.map(a=>a.quaternion.clone());
  const {trail}=f.draw(n);if(trail)active++;
  if(n>=16)for(const [j,o] of actors.entries()){
   const jump=o.quaternion.angleTo(before[j]);
   assert.ok(jump<.42&&!(n>=28&&jump>.055),`post reset jolted ${jump.toFixed(3)} radians at frame ${n}`);
  }
  if(n===3){assert.ok(f.attacker.getObjectByName('PoseRig')?.visible,'accepted '+f.action+' produced no weapon pose');assert.ok(trail,'no strike geometry');}
  assert.ok(rest.equals(f.other.matrix),'unsignalled hand moved');assert.equal(f.other.getObjectByName('PoseRig'),undefined);
  if(n>=28){assert.ok(!trail);assert.ok(!f.attacker.getObjectByName('PoseRig')?.visible);assert.equal(f.attacker.children.length,2);assert.ok(f.attacker.quaternion.equals(new T.Quaternion()));assert.ok(f.victim.quaternion.equals(new T.Quaternion()));}
 }
 assert.ok(active>=5&&active<=17,'one short impulse');f.fence.reset();
});
