// Local source GLB, not the shared HCR1 bundle. Use Flight's actual poses and meshes.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Shipyard, point, orb} from '../../Playtest/src/assets.js';
import {Debris} from '../../Playtest/src/ships.js';
import {Fencing} from '../../Playtest/src/fencing.js';
import {Salvos} from '../../Playtest/src/salvos.js';

const cases=JSON.parse(readFileSync(new URL('cases.json',import.meta.url)));
const yard=new Shipyard(null);
yard.glb.register(()=>({name:'NoDOM',loadTexture:()=>Promise.resolve(new T.Texture())}));
yard.robot=JSON.parse(readFileSync('Art/Fitout/robot.json'));
async function model(path) {
  const bytes=readFileSync(path);
  return (await yard.glb.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length),'')).scene;
}
const v=([x,y,z])=>({x,y,z});
const scene=new T.Scene(), root=new T.Group(); scene.add(root);
const kit=await model(process.argv[2]??'Art/Heraldry/10/10.glb'), actor=await model('Art/Harbor/Web/Captain.glb');
root.add(kit,actor);
const ship={id:1,design:10,p:v([0,1250,0]),f:v([0,0,1]),v:v([0,0,0]),yaw:0,pitch:0,mode:0};
root.position.copy(point(ship.p));
const fleet=new Map([[1,{root}]]), fx=new Debris(scene,yard.interior('robot'));

function* faces(mesh) {
  const {index,drawRange,attributes:{position}}=mesh.geometry;
  const end=Math.min(index.count,drawRange.start+drawRange.count);
  for(let i=drawRange.start;i<end;i+=3) {
    const t=new T.Triangle().setFromAttributeAndIndices(position,index.getX(i),index.getX(i+1),index.getX(i+2));
    for(const p of [t.a,t.b,t.c]) p.applyMatrix4(mesh.matrixWorld);
    yield t;
  }
}
kit.updateWorldMatrix(true,true);
const triangles=[];
kit.traverseVisible(o=>{if(o.isMesh)triangles.push(...faces(o));});
const ray=new T.Ray(),hit=new T.Vector3(),bounds=new T.Box3();
function cuts(a,b) {
  for(const [p,q] of [[a.a,a.b],[a.b,a.c],[a.c,a.a]]) {
    ray.origin.copy(p); ray.direction.subVectors(q,p).normalize();
    if(ray.intersectTriangle(b.a,b.b,b.c,false,hit)&&p.distanceToSquared(hit)<=p.distanceToSquared(q))return true;
  }
  return false;
}
function contact(obj) {
  obj.updateWorldMatrix(true,true);
  bounds.setFromObject(obj,true);
  const nearby=triangles.filter(t=>bounds.intersectsTriangle(t));
  if(!nearby.length)return false;
  const meshes=[];obj.traverseVisible(o=>{if(o.isMesh)meshes.push(o);});
  for(const mesh of meshes)for(const f of faces(mesh)) {
    bounds.setFromPoints([f.a,f.b,f.c]);
    for(const g of nearby) if(bounds.intersectsTriangle(g)&&(cuts(f,g)||cuts(g,f)))return true;
  }
  return false;
}
const result={triangles:triangles.length,walk:[],scanner:[],legacyLaunch:[],salvos:[]};
for(const foot of cases.walk_stops) {
  const p={id:1,ship:1,room:2,rank:2,hp:100,...v(foot)},pose=new Fencing();
  actor.position.copy(point(v(foot)));
  pose.draw({frame:90,people:[p],events:[],ships:[ship]},ship,p,new Map([[1,actor]]),1/30);
  result.walk.push({foot,hit:contact(actor)});
  pose.reset();
}
let id=0;
for(const c of cases.scanner_contacts.filter(c=>c.client==='Flight')) {
  assert.equal(c.area,'Bow');
  const b={id:++id,ship:1,zone:0,at:v(c.impact),outlet:v(c.outlet),open:true,skin:true,worker:2};
  fx.sync({frame:c.frame,holes:[b],shots:[],events:[]},ship,{room:2},fleet,null);
  const obj=fx.scars.get(id);
  assert.ok(obj.visible&&obj.userData.drone.visible&&obj.userData.scan.visible);
  result.scanner.push({frame:c.frame,hit:contact(obj.userData.scan)});
}
// The saved trial predates the Salvos integration. Compare its original
// 0.55 x 15 m lance sphere separately from today's translucent FX cards.
const oldBolt=new T.Mesh(orb), salvos=new Salvos(scene);
oldBolt.scale.set(.55,.55,15);
for(const [index,c] of cases.packet_contacts.entries()) {
  if(!c.launch)continue;
  assert.equal(c.kind,4);
  const b={id:++id,owner:ship.id,kind:c.kind,p:v(c.origin),v:v(c.velocity),life:550/222};
  b.p.y+=ship.p.y;
  oldBolt.position.copy(point(b.p));
  oldBolt.quaternion.setFromUnitVectors(new T.Vector3(0,0,1),point(b.v).normalize());
  result.legacyLaunch.push({index,hit:contact(oldBolt)});
  salvos.reset();
  salvos.draw({frame:0,ships:[ship],shots:[b],events:[]},ship,{room:1},0);
  assert.ok(salvos.mesh.visible&&salvos.mesh.geometry.drawRange.count>0);
  result.salvos.push({index,hit:contact(salvos.mesh)});
}
salvos.dispose();
fx.reset();
console.log(JSON.stringify(result));
