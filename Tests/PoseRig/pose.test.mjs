import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { GLTFLoader } from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import { Fencing } from '../../Playtest/src/fencing.js';
import { fitLivery } from '../../Playtest/src/livery.js';

const ranks = ['Crew', 'Officer', 'Captain'];
const templates = await Promise.all(ranks.map(async name => {
  const glb = readFileSync(new URL(`../../Art/Harbor/Web/${name}.glb`, import.meta.url));
  return (await new GLTFLoader().parseAsync(glb.buffer.slice(glb.byteOffset, glb.byteOffset + glb.length), '')).scene;
}));
function stage(rank, room = 0) {
  const parent = new T.Group(), ship = { id: 3, mode: 0 }, people = new Map(), fence = new Fencing();
  const world = {frame: 10, people: [], ships: [ship], events: []};
  function add(id, who, x = 0, z = 0) {
    const p = {id, rank:who, room, ship:3, hp:120, aboard:0};
    const actor = templates[who].clone(); parent.add(actor); actor.position.set(x,room === 7 ? -5 : 0,z);
    world.people.push(p); people.set(id,actor); fitLivery(actor,p,ship); return actor;
  }
  const actor = add(-7,rank), self = world.people[0];
  function draw(dt = 1/60) {
    fence.draw(world,ship,self,people,dt); parent.updateMatrixWorld(true);
  }
  return {actor, self, ship, world, parent, people, fence, add, draw};
}

// Track actual surface points in actor bind space. No use of a production socket,
// hard-coded vertex index, pivot matrix or animation parameter as the observation.
function nearest(actor, xyz) {
  let distance = Infinity, mesh, vertex;
  const point = new T.Vector3(), target = new T.Vector3(...xyz);
  actor.traverseVisible(o => {
    if (!o.isMesh || o.name === 'Livery') return;
    const a = o.geometry.attributes.position;
    for (let i=0; i<a.count; i++) {
      const d = point.fromBufferAttribute(a,i).distanceTo(target);
      if (d < distance) { distance=d; mesh=o; vertex=i; }
    }
  });
  assert.ok(distance < .09, `missing landmark ${xyz} (${distance})`);
  const rest = new T.Vector3().fromBufferAttribute(mesh.geometry.attributes.position,vertex);
  return () => mesh.getVertexPosition(vertex,new T.Vector3()).applyMatrix4(mesh.matrixWorld)
    .applyMatrix4(actor.matrixWorld.clone().invert()).sub(rest);
}

for (const [rank,name] of ranks.entries()) test(`${name}: alternate real boots and opposing gauntlets, keep shoulder fittings seated`, () => {
  const {actor, draw, fence} = stage(rank); draw();
  const step = () => { actor.position.z += .092; draw(); };
  for (let i=0; i<36; i++) step();
  const offset = rank === 1 ? -.076 : .092;
  const feet = [-1,1].map(s => nearest(actor,[s*.17,.045,offset*s]));
  const hands = [nearest(actor,rank ? [-.37,rank===2?.982:1.044,.31] : [-.35,.87,.19]), nearest(actor,[.39,.92,.30])];
  const shoulder = nearest(actor,[.26,1.415,0]), badge = actor.getObjectByName('Livery');
  const strides = [], swings = [];
  for (let i=0; i<64; i++) {
    step();
    strides.push(feet[1]().z-feet[0]().z); swings.push(hands[1]().z-hands[0]().z);
    assert.ok(shoulder().length()<1e-5); assert.equal(badge.parent,actor);
  }
  assert.ok(Math.max(...strides)>.38 && Math.min(...strides)<-.38,'boots must trade the lead in model space');
  assert.ok(Math.max(...swings)>.16 && Math.min(...swings)<-.16,'gauntlets must swing');
  assert.ok(strides.filter((d,i)=>d*swings[i]<0).length>45,'opposite arm to raised leg');
  fence.reset();
});

const v = xyz => new T.Vector3(...xyz);
const tips = [[1.067035,.708783,.724199],[1.014278,.585547,.724199],[1.092727,.818759,.724199]];
const muzzles = [null,[-.457165,1.082422,.565678],[-.449632,.919924,.563924]];
const axes = [null,[-.245652,-.226195,.942598],[-.196155,-.511853,.836379]];
// Average the two blade bevels or the ten vertices of a barrel ring, using the
// actual displayed geometry. This catches a moving socket on a static weapon.
function ring(actor,center,axis=null) {
  const unique = new Map(), point = new T.Vector3();
  actor.traverseVisible(o => {
    if (!o.isMesh || o.name === 'Livery') return;
    const a = o.geometry.attributes.position;
    for (let i=0; i<a.count; i++) {
      const d = point.fromBufferAttribute(a,i).sub(center);
      if (axis ? d.length()>.041 || Math.abs(d.dot(axis))>2e-6 : d.length()>.0121) continue;
      unique.set(d.toArray().join(','),o.getVertexPosition(i,new T.Vector3()).applyMatrix4(o.matrixWorld));
    }
  });
  assert.ok(unique.size >= (axis ? 10 : 2),`weapon surface missing: ${unique.size}`);
  const result = new T.Vector3(); for (const p of unique.values()) result.add(p);
  return result.divideScalar(unique.size).applyMatrix4(actor.parent.matrixWorld.clone().invert());
}

function duel(rank, kind, room) {
  const f = stage(rank,room);
  f.parent.position.set(150,-560,1250); f.parent.rotation.set(.51,.74,-.33);
  f.actor.scale.set(1.04,.97,1.01);
  f.enemy = f.add(2,0,-1,kind==='bullet'?5:2.3); f.world.people[1].ship=2;
  for (let i=0;i<40;i++) f.draw();
  f.world.events.push({id:-13,kind,ship:3,frame:10,who:f.self.id,victim:2});
  f.draw(); return f;
}
function source(f) {
  const g = f.parent.children.find(o=>o.isMesh && o.visible)?.geometry;
  assert.ok(g?.drawRange.count); return new T.Vector3().fromBufferAttribute(g.attributes.position,0);
}
for (const [rank,name] of ranks.entries()) test(`${name}: held blade sweeps from backswing through contact, trail from the real edge`, () => {
  const f=duel(rank,'cutlass',rank===1?7:2);
  const tip = v(tips[rank]);
  const local = () => ring(f.actor,tip).applyMatrix4(f.actor.matrix.clone().invert());
  const wind = local(); f.draw(.09);
  const cut = local();
  assert.ok(cut.distanceTo(wind)>.65,`insufficient wrist/arm sweep: ${cut.distanceTo(wind)}`);
  assert.ok(cut.z>1.12,'cut reaches forward');
  assert.ok(nearest(f.actor,[.394,.924,.30])().length()>.22,'glove must leave the bind pose');
  assert.ok(ring(f.actor,tip).distanceTo(source(f))<.001,'arc detached from edge');
  f.fence.reset();
});
for (const [rank,name] of ranks.entries()) if(rank) test(`${name}: muzzle and bore track live chest in deck space`, () => {
  const f = duel(rank,'bullet',rank===1?7:0);
  const muzzle=v(muzzles[rank]), axis=v(axes[rank]), back=muzzle.clone().addScaledVector(axis,-.103);
  for(let i=0;i<4;i++) {
    f.enemy.position.x+=.11; f.draw(.016);
    const a=ring(f.actor,muzzle,axis), b=ring(f.actor,back,axis);
    assert.ok(a.distanceTo(muzzle.clone().applyMatrix4(f.actor.matrix))>.16,'barrel is still at bind pose');
    assert.ok(a.distanceTo(source(f))<.001,'bolt detached from muzzle');
    const target=v([0,1.24,.14]).applyMatrix4(f.enemy.matrix);
    assert.ok(a.clone().sub(b).normalize().dot(target.sub(a).normalize())>.9995,'bore not aimed at victim');
  }
  f.fence.reset();
});

test('idle costs no skinning; shared assets survive independent dress, replay, replacement, death and teardown', () => {
  const f=stage(2), {actor,draw,self,world,people,fence,parent}=f;
  const twin=f.add(15,2,1), group=actor.children[0], livery=actor.getObjectByName('Livery');
  const original=group.children.map(m=>[m.geometry,m.material]), counts=new Map();
  const watch=o=>{ counts.set(o,0); o.addEventListener('dispose',()=>counts.set(o,counts.get(o)+1)); };
  original.flat().forEach(watch); watch(livery.geometry); watch(livery.material);
  for(let i=0;i<180;i++){parent.position.x+=.43; parent.rotation.z+=.014; draw();}
  assert.equal(actor.children.length,2,'idle binding'); assert.ok(group.visible);
  for(let i=0;i<40;i++){actor.position.x+=.07; draw();}
  const rig=actor.getObjectByName('PoseRig'); assert.ok(rig.visible); assert.ok(!group.visible);
  assert.equal(rig.geometry.groups.length,original.length);
  assert.equal(twin.children.length,2); assert.ok(twin.children[0].visible);
  assert.deepEqual(rig.material,original.map(x=>x[1]));
  assert.equal(actor.getObjectByName('Livery'),livery);
  const skin=rig.geometry; watch(skin);
  for(let i=0;i<110;i++){twin.position.z-=.06; draw();}
  assert.ok(group.visible && !rig.visible,'idle must restore static rendering');
  const other=twin.getObjectByName('PoseRig'); assert.ok(other.visible);
  assert.equal(other.geometry,skin); assert.notEqual(other.skeleton,rig.skeleton);
  const saved=rig.skeleton.bones.map(b=>b.matrixWorld.clone());
  for(let i=0;i<120;i++)draw();
  assert.ok(saved.every((m,i)=>rig.skeleton.bones[i].matrixWorld.equals(m)),'unnecessary idle writes');
  actor.position.z+=.11; draw(); assert.ok(rig.visible,'must reuse own rig after pause');
  for (const bone of [rig,other]) { bone.skeleton.computeBoneTexture(); watch(bone.skeleton.boneTexture); }
  const ta=rig.skeleton.boneTexture, tb=other.skeleton.boneTexture;
  actor.removeFromParent();const fresh=templates[1].clone(); people.set(self.id,fresh); parent.add(fresh);self.rank=1;draw();
  assert.equal(counts.get(ta),1);assert.equal(counts.get(tb),0);
  assert.equal(group.visible,true); assert.equal(rig.parent,null); assert.equal(actor.children.length,2);
  world.people[1].hp=0;draw();assert.equal(counts.get(tb),1);
  world.frame=1;draw();assert.equal(counts.get(skin),1);
  fresh.position.z+=.1;draw(); const replaced=fresh.getObjectByName('PoseRig');assert.ok(replaced?.visible);
  const next=replaced.geometry;watch(next);
  self.room=1;draw();assert.equal(fresh.children.length,1);assert.ok(fresh.children[0].visible);
  fence.reset(); fence.reset();
  for(const [o,n] of counts)assert.equal(n,[skin,next,ta,tb].includes(o)?1:0,'resource ownership');
  for(const [i,part] of group.children.entries()) {
    assert.equal(part.geometry,original[i][0]); assert.equal(part.material,original[i][1]);
    assert.ok(!part.geometry.attributes.skinIndex && !part.geometry.attributes.skinWeight);
  }
});

test('a changed index stream fails closed, with no partial skin or hidden clothing', () => {
  const {actor,draw,fence}=stage(1); const group=actor.children[0];
  const part=group.children[3];part.geometry=part.geometry.clone();
  part.geometry.index.array.reverse();draw(); actor.position.z+=.1;draw();
  assert.equal(actor.children.length,2);assert.ok(group.visible);fence.reset();part.geometry.dispose();
});

test('a custom replacement cuff cannot borrow a warm template just by sharing its first batch',()=>{
  const {actor,draw,fence,add}=stage(2);draw();actor.position.z+=.1;draw();
  const other=add(9,2,1), part=other.children[0].children[3];
  part.geometry=part.geometry.clone();part.geometry.index.array.reverse();
  draw();other.position.z+=.1;draw();
  assert.equal(other.getObjectByName('PoseRig'),undefined,'custom body was overwritten by another actor');
  assert.ok(actor.getObjectByName('PoseRig').visible);
  fence.reset();part.geometry.dispose();
});

test('planted soles stay on deck; the shin bands do not inflate and the joints stay seated', () => {
  for (const [rank,name] of ranks.entries()) for (const room of [0,7]) {
    const f=stage(rank,room);f.draw();
    for(let i=0;i<70;i++){
      f.actor.position.z+=.1;f.draw();
      const rig=f.actor.getObjectByName('PoseRig'), joints=rig.skeleton.bones;
      const heights=[];
      for(const s of [-1,1]){
        const id=s<0?1:4,z=s*(rank===1?-.076:.092),x=s*(rank ? .168 : .181);
        const at=(index,xyz)=>v(xyz).applyMatrix4(joints[index].matrixWorld);
        const sole=at(id+2,[x,0,z]).applyMatrix4(f.actor.matrix);
        heights.push((sole.y-f.actor.position.y)*(room===7?-1:1));
        const knee=[.148*s,.536,z+.024], cuff=[x,.16,z];
        assert.ok(at(id,knee).distanceTo(at(id+1,knee))<.055,'knee gap');
        assert.ok(at(id+2,cuff).distanceTo(at(id+1,cuff))<.045,'cuff gap');
        const width=at(id+1,[x+.08,.19,z]).distanceTo(at(id+1,[x-.08,.19,z]));
        assert.ok(Math.abs(width/.16-1)<.065,`${name} shin armour changed width: ${width}`);
      }
      assert.ok(Math.abs(Math.min(...heights))<.006,'no support foot');
    }
    f.fence.reset();
  }
});
