// Exercise real Flight mounts and damage transforms on the CPU. No browser or build.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Shipyard,point,orb} from '../../Playtest/src/assets.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Fencing} from '../../Playtest/src/fencing.js';
import {Salvos} from '../../Playtest/src/salvos.js';

const yard = new Shipyard(null);
yard.glb.register(() => ({name:'NoDOM', loadTexture:() => Promise.resolve(new T.Texture())}));
yard.robot = JSON.parse(readFileSync('Art/Fitout/robot.json'));
const robot = yard.interior('robot');
async function model(path) {
  const bin = readFileSync(path);
  return (await yard.glb.parseAsync(bin.buffer.slice(bin.byteOffset,bin.byteOffset+bin.length),'')).scene;
}
const v = ([x,y,z]) => ({x,y,z});
const zones = ['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail'];

// Test edges against faces in both directions. AABB overlaps alone are not evidence.
function faces(mesh) {
  const {index,drawRange,attributes:{position}} = mesh.geometry;
  const end = Math.min(index.count,drawRange.start+drawRange.count);
  const list = [];
  for(let i=drawRange.start; i+2<end; i+=3) {
    const tri = new T.Triangle().setFromAttributeAndIndices(position,index.getX(i),index.getX(i+1),index.getX(i+2));
    for(const a of [tri.a,tri.b,tri.c]) a.applyMatrix4(mesh.matrixWorld);
    list.push({tri,box:new T.Box3().setFromPoints([tri.a,tri.b,tri.c])});
  }
  return list;
}
const ray = new T.Ray(), hit = new T.Vector3();
function crosses(a,b) {
  for(const [p,q] of [[a.a,a.b],[a.b,a.c],[a.c,a.a]]) {
    ray.origin.copy(p); ray.direction.subVectors(q,p).normalize();
    if(ray.intersectTriangle(b.a,b.b,b.c,false,hit) && p.distanceToSquared(hit)<=p.distanceToSquared(q))return true;
  }
  return false;
}
function overlaps(active,kit) {
  // setFromObject would also scan the inactive part of the dynamic buffer.
  const bounds = new T.Box3();
  for(const f of active)bounds.union(f.box);
  const near = kit.filter(f => f.box.intersectsBox(bounds));
  for(const a of active)for(const b of near)
    if(a.box.intersectsBox(b.box) && (crosses(a.tri,b.tri)||crosses(b.tri,a.tri)))return true;
  return false;
}
function touches(obj,kit) {
  obj.updateWorldMatrix(true,true);
  const meshes = [];
  obj.traverseVisible(o => {if(o.isMesh)meshes.push(o);});
  return meshes.some(mesh=>overlaps(faces(mesh),kit));
}

// Observe the boundary while the real renderer fills its batch. No guessed
// quad counts, material substitutions or copies of the flash construction.
class LaunchBatch extends Salvos {
  flash(...args) {
    this.flashCount++;
    super.flash(...args);
  }
  muzzles(...args) {
    this.flashCount=0;
    this.roundVertices=this.count;
    super.muzzles(...args);
  }
}

function launchChecks(scene,s,kit,a,checks) {
  // Retain the measured closed packet including its rear half. This is an
  // independent faceted recast of the wide reservation, NOT a Salvos mesh.
  const packet = new T.Mesh(orb), forward = new T.Vector3(0,0,1);
  for(const [i,shot] of a.packet_contacts.entries()) {
    if(!shot.launch)continue;
    const [radius,half] = a.core_shapes_m.wide[shot.kind];
    packet.position.copy(point(v(shot.origin))).add(point(s.p));
    packet.scale.set(2*radius,2*radius,2*half);
    packet.quaternion.setFromUnitVectors(forward,point(v(shot.velocity)).normalize());
    checks.launch_candidates++;
    if(touches(packet,kit))checks.launch_mesh_indices.push(i);
  }
  checks.launch_mesh_contacts=checks.launch_mesh_indices.length;
  packet.material.dispose(); // The orb geometry itself is shared.

  // Replay every non-grid launch, not just the core contacts. These optical
  // cards include transparent margins and never establish a physical hit.
  const salvos=new LaunchBatch(scene), {mesh}=salvos;
  assert.ok(mesh.material.transparent && !mesh.material.depthWrite,'Salvos is no longer an optical batch');
  const cards=checks.salvos={launches:0,flashes:0,live_triangles:0,round_triangles:0,flash_triangles:0,card_contacts:[]};
  mesh.updateWorldMatrix(true,false);
  for(const {origin,velocity,life,boltId,signal,...trial} of a.launch_probes) {
    const p=v(origin);p.y+=s.p.y;
    const b={id:boltId,owner:s.id,kind:trial.kind,p,v:v(velocity),life};
    cards.launches++;
    salvos.reset();
    const at=v(signal.at);at.y+=s.p.y;
    assert.equal(signal.ship,s.id);
    salvos.draw({frame:signal.frame,ships:[s],shots:[b],events:[{...signal,at}]},s,{room:1},0);
    assert.equal(salvos.flashCount,1,'missing or duplicated muzzle flash');
    cards.flashes+=salvos.flashCount;
    const active=faces(mesh);
    assert.ok(mesh.visible && active.length>0 && salvos.live===1 && salvos.shots[0].age===0,'missing launch');
    assert.equal(active.length*3,mesh.geometry.drawRange.count,'inactive Salvos triangles');
    const {a:lo,c:hi}=active[0].tri;
    assert.ok(lo.clone().lerp(hi,.5).distanceTo(point(p))<.0003,'misplaced launch');
    const split=salvos.roundVertices/2; // Four vertices, two triangles per quad.
    assert.ok(split>0 && split%2===0 && split<active.length && active.length*2===salvos.count);
    cards.live_triangles+=active.length;
    cards.round_triangles+=split;
    cards.flash_triangles+=active.length-split;
    const round=overlaps(active.slice(0,split),kit),flash=overlaps(active.slice(split),kit);
    if(round||flash)cards.card_contacts.push({...trial,round,flash});
  }
  salvos.reset();
  assert.equal(faces(mesh).length,0,'stale launch after reset');
  salvos.dispose();
}

const captain = await model('Art/Harbor/Web/Captain.glb');
const data = JSON.parse(readFileSync(0,'utf8')), result = {};
for(const [key,a] of Object.entries(data)) {
  const scene = new T.Scene();
  yard.models[key] = await model(`Art/Shipyard/Web/${key}.glb`);
  const s = {id:1,design:+key,p:v([0,1250,0]),f:v([0,0,1]),v:v([0,0,0]),yaw:0,pitch:0,mode:0};
  const boat = new Vessel(scene,yard,s), fx = new Debris(scene,robot), fleet = new Map([[s.id,boat]]);
  boat.root.updateMatrixWorld(true);
  const kit = Object.keys(a.production.seat_mesh).flatMap(root=>{
    const mesh = boat.model.getObjectByName(root).children.find(o=>o.name==='Heraldry');
    assert.ok(mesh?.visible && mesh.matrixWorld.equals(boat.root.matrixWorld), key+' mount '+root);
    return faces(mesh);
  });
  assert.equal(kit.length,a.kit_triangles);
  const checks = result[key] = {triangles:kit.length,panels:0,scans:0,scars:0,scar_candidates:0,walk_contacts:[],
    confirmed_segments:0,launch_candidates:0,launch_mesh_indices:[],scar_indices:[],max_tear_error_m:0};
  let serial=0;
  // Recast finite, double-sided crossing segments using the actual mounted Flight geometry.
  const world = p => point(v(p)).add(boat.root.position);
  for(const field of ['lance_crossings','gun_crossings','station_crossings','incoming_crossings','behind_base','raking']) {
    for(const {entry} of a[field]) {
      const [p,q] = entry.segment.map(world);
      ray.origin.copy(p);ray.direction.subVectors(q,p).normalize();
      let first=Infinity;
      for(const {tri:t} of kit)if(ray.intersectTriangle(t.a,t.b,t.c,false,hit))first=Math.min(first,p.distanceTo(hit));
      assert.ok(first<=p.distanceTo(q) && ray.at(first,hit).distanceTo(world(entry.point))<1e-5, key+' '+field);
      checks.confirmed_segments++;
    }
  }
  launchChecks(scene,s,kit,a,checks);
  for(const p of a.panels) {
    const b={id:++serial,ship:s.id,zone:zones.indexOf(p.area),at:v(p.actual),loss:p.loss};
    boat.damage.update({holes:[b]},s.id);
    const anchor=boat.damage.anchor.get(b.id);
    const mesh=boat.model.getObjectByName(p.panel);
    const material=Array.isArray(mesh.material)?mesh.material[0]:mesh.material;
    const shader={uniforms:{},vertexShader:'#include <project_vertex>',fragmentShader:'#include <color_fragment>'};
    material.onBeforeCompile(shader);
    // Fail closed if SailTarget's CPU discard evaluator ceases to describe the shader.
    assert.match(shader.vertexShader,/hullLocal\s*=\s*position\s*;/);
    assert.ok(shader.fragmentShader.replace(/\s/g,'').includes(
      'vec4h=puncture[j];if(h.w<.01)break;floatragged=.12*sin(hullLocal.x*8.5)*cos(hullLocal.y*13.)+.072*sin(hullLocal.z*15.2);floatd=length(hullLocal-h.xyz)+ragged-h.w;if(d<0.)discard;'));
    const error=anchor.distanceTo(point(v(p.tear))), uniform=shader.uniforms.puncture.value[0];
    assert.ok(error<1e-5, key+' tear '+p.panel);
    assert.ok(anchor.equals(uniform), key+' tear uniform '+p.panel);
    assert.equal(uniform.w,.86+.044*b.loss);
    checks.max_tear_error_m=Math.max(checks.max_tear_error_m,error);
    checks.panels++;
  }
  for(const sample of [...a.scanner_contacts,...a.scar_envelopes]) {
    if(sample.client!=='Flight')continue;
    const working = !!sample.outlet;
    const b={id:++serial,ship:s.id,zone:zones.indexOf(sample.area),at:v(sample.impact),
      outlet:v(sample.outlet??sample.impact),open:true,skin:true,worker:working?2:0};
    fx.sync({frame:sample.frame??0,holes:[b],shots:[],events:[]},s,{room:working?2:1},fleet,null);
    const item = fx.scars.get(b.id);
    assert.ok(item.visible);
    if(working) {
      assert.ok(item.userData.drone.visible && touches(item.userData.scan,kit), key+' scanner '+sample.frame);
      checks.scans++;
    } else {
      assert.ok(item.userData.burn.visible);
      checks.scar_candidates++;
      if(touches(item.userData.burn,kit)) {
        checks.scars++;
        checks.scar_indices.push(a.scar_envelopes.indexOf(sample));
      }
    }
  }
  for(const foot of a.walk_stops) {
    const actor=captain.clone(true), pose=new Fencing();
    boat.root.add(actor);actor.position.copy(point(v(foot)));
    const person={id:1,ship:s.id,room:2,rank:2,hp:100,...v(foot)};
    pose.draw({frame:90,people:[person],events:[],ships:[s]},s,person,new Map([[1,actor]]),1/30);
    if(touches(actor,kit))checks.walk_contacts.push(foot);
    pose.reset();actor.removeFromParent();
  }
  boat.dispose();fx.reset();
}
console.log(JSON.stringify(result));
