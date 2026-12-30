// Recast the original Flight packet, current light cards and scorch geometry
// at the recorded poses against the local GLB, without a fleet bake.
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Shipyard,orb,point} from '../../Playtest/src/assets.js';
import {Debris} from '../../Playtest/src/ships.js';
import {Salvos} from '../../Playtest/src/salvos.js';

const data = JSON.parse(readFileSync(0,'utf8'));
const bytes = readFileSync(data.glb);
const {scene:kit} = await new Shipyard(null).glb.parseAsync(
  bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset+bytes.byteLength), '');
function faces(mesh) {
  mesh.updateWorldMatrix(true,false);
  const {index,attributes:{position},drawRange} = mesh.geometry;
  const faces = [];
  for (let i=drawRange.start; i<Math.min(index.count,drawRange.start+drawRange.count); i+=3) {
    const tri = new T.Triangle().setFromAttributeAndIndices(position,index.getX(i),index.getX(i+1),index.getX(i+2));
    for (const v of [tri.a,tri.b,tri.c]) v.applyMatrix4(mesh.matrixWorld);
    faces.push({tri, box:new T.Box3().setFromPoints([tri.a,tri.b,tri.c])});
  }
  return faces;
}
const surface = [];
kit.traverseVisible(o => { if (o.isMesh) surface.push(...faces(o)); });
assert.equal(surface.length,data.triangles);
const ray = new T.Ray(), hit = new T.Vector3();
function crosses(a,b) {
  for (const [p,q] of [[a.a,a.b],[a.b,a.c],[a.c,a.a]]) {
    ray.origin.copy(p);
    ray.direction.subVectors(q,p).normalize();
    if (ray.intersectTriangle(b.a,b.b,b.c,false,hit) && p.distanceToSquared(hit)<=p.distanceToSquared(q)) return true;
  }
  return false;
}
function touches(mesh) {
  assert.ok(mesh.visible && mesh.isMesh);
  mesh.updateWorldMatrix(true,false);
  const active = faces(mesh);
  assert.ok(active.length);
  const bounds = new T.Box3();
  for (const a of active) bounds.union(a.box);
  const near = surface.filter(f => f.box.intersectsBox(bounds));
  for (const a of active) for (const b of near)
    if (a.box.intersectsBox(b.box) && (crosses(a.tri,b.tri) || crosses(b.tri,a.tri))) return true;
  return false;
}
const xyz = ([x,y,z]) => ({x,y,z});
const fx = new Debris(new T.Scene(),new T.Group());
const ship = {id:1, p:new T.Vector3(0,1250,0)};
const fleet = new Map([[1,{root:new T.Group()}]]);
const sync = (shots,holes) => fx.sync({frame:0,shots,holes,events:[]},ship,{room:1},fleet,null);
let serial = 0;
// Debris.shots was replaced by a transparent atlas. Keep the full closed
// sphere from the recorded regression (including its rear half), not just
// a ray or the newer visual flash. Reuse Flight's actual orb and basis.
const packet = new T.Mesh(orb);
const forward = new T.Vector3(0,0,1);
const launch_contacts = data.launches.filter(a => {
  assert.equal(a.kind,4);
  packet.position.copy(point(xyz(a.origin)));
  packet.scale.set(.55,.55,15);
  packet.quaternion.setFromUnitVectors(forward,point(xyz(a.velocity)).normalize());
  return touches(packet);
}).length;
// Measure submitted optical geometry separately: full triangles, including
// transparent margins of the muzzle glow, not a physical projectile width.
const light = new Salvos(new T.Scene());
light.mesh.position.y = -ship.p.y;
const optical_card_contacts = data.launches.filter(a => {
  const p = new T.Vector3(...a.origin).add(ship.p);
  const shot = {id:++serial,owner:1,kind:a.kind,p,v:new T.Vector3(...a.velocity),life:550/222};
  light.reset();
  light.draw({frame:0,shots:[shot],events:[],ships:[ship]},ship,{room:1},0);
  return touches(light.mesh);
}).length;
light.dispose();
const scorch_contacts = data.scars.filter(a => {
  const zone = ['Bow','Hull','Stern','Keel','Drive'].indexOf(a.area);
  assert.ok(zone>=0);
  sync([],[{id:++serial,ship:1,zone,at:xyz(a.impact),outlet:xyz(a.impact),open:true,skin:true,worker:0}]);
  return touches(fx.scars.get(serial).userData.burn);
}).length;
fx.reset();
console.log(JSON.stringify({launches:data.launches.length,launch_contacts,optical_card_contacts,
  scorches:data.scars.length,scorch_contacts}));
