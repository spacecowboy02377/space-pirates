// Run just the Flight client CPU camera and projectile batches. Never create a GPU,
// renderer, browser, socket or audio context. A projected centre is not proof of detection.
import {createReadStream} from 'node:fs';
import {createInterface} from 'node:readline';
import {strict as assert} from 'node:assert';
import {Vector3, Matrix4, Quaternion, PerspectiveCamera, Object3D, Scene} from '../../Playtest/node_modules/three/build/three.module.js';
import {Salvos} from '../../Playtest/src/salvos.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {point} from '../../Playtest/src/assets.js';

const fx = new Salvos(new Scene());
const lens = Object.assign(Object.create(Ocean.prototype), {
  camera:new PerspectiveCamera(51,16/9,.14,12000), look:new Matrix4(), pose:new Quaternion(),
  fleet:new Map(),post:{},cabin:{visible:false},market:{visible:false}
});
function check(w, index) {
  if (!w) return {head:false,flash:false,cue:false};
  if (index===1) { fx.reset(); lens.lastRoom=-1; lens.fleet.clear(); }
  for (const s of w.ships) {
    const boat={next:new Vector3(),rotation:new Quaternion(),axis:new Matrix4(),root:new Object3D()};
    Vessel.prototype.snap.call(boat,s);
    boat.root.position.copy(boat.next);boat.root.quaternion.copy(boat.rotation);
    lens.fleet.set(s.id,boat);
  }
  lens.packet=w; lens.hand=w.hand; lens.s=w.ships[0];
  lens.observe(1/60,false);
  assert.equal(lens.camera.fov,47);
  fx.draw(w,lens.s,w.hand,1/60);
  const vertices=fx.mesh.geometry.getAttribute('position');
  const source=w.events.find(e=>e.ship===w.ui.locked && ['laser','bullet','cannon','missile'].includes(e.kind));
  const muzzle=point(source.at), bolt=w.shots.length?point(w.shots[0].p):null;
  let flash=false,head=false;
  const p=new Vector3(), v=new Vector3();
  // Match core quads in the emitted mesh, not private shot or event availability.
  for(let i=0;i<fx.mesh.geometry.drawRange.count/6;i++) {
    p.set(0,0,0);
    for(let j=0;j<4;j++)p.add(v.fromBufferAttribute(vertices,4*i+j));
    p.multiplyScalar(.25);
    const atHead=bolt && bolt.distanceTo(p)<.002, atFlash=muzzle.distanceTo(p)<.002;
    if(!atHead && !atFlash)continue;
    p.project(lens.camera);
    if(Math.max(Math.abs(p.x),Math.abs(p.y),Math.abs(p.z))>=1)continue;
    if(atHead)head=true;
    if(atFlash)flash=true;
  }
  assert(!head || bolt);
  return {head,flash,cue:head||flash};
}
for await (const line of createInterface({input:createReadStream(process.argv[2] || 'samples.jsonl'),crlfDelay:Infinity})) {
  const row=JSON.parse(line);
  for (const i of [1,2]) {
    const got=check(row['cue'+i],i);
    for(const [name,value] of Object.entries(got))row[name+i]=value;
  }
  process.stdout.write(JSON.stringify(row)+'\n');
}
fx.dispose();
