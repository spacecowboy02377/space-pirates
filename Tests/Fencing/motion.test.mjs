// No host or game bundle: exercise the renderer with real Three transforms.
import test from 'node:test';
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import { Fencing } from '../../Playtest/src/fencing.js';

const forward = o => new T.Vector3(0, 0, 1).applyQuaternion(o.quaternion);
const up = o => new T.Vector3(0, 1, 0).applyQuaternion(o.quaternion);
function fixture(room = 2) {
  const parent = new T.Group(), people = new Map(), ship = { id: -8, mode: 1 };
  const world = { frame: 60, events: [], people: [] }, fencing = new Fencing();
  function add(id, x, z, properties = {}) {
    const p = { id, ship: ship.id, aboard: 0, hp: 120, rank: 0, room, rebel: false, ...properties };
    world.people.push(p);
    const o = new T.Group();
    o.position.set(x, room === 7 ? -5 : room === 0 || room === 5 ? 0 : 2.1, z);
    parent.add(o); people.set(id, o);
    return p;
  }
  const self = add(-5, -1, 0, { rank: 2 });
  const draw = (dt = 1 / 60) => fencing.draw(world, ship, self, people, dt);
  const step = (n = 1) => { for (let i = 0; i < n; i++) { world.frame++; draw(1 / 30); } };
  return { parent, people, ship, world, fencing, self, add, draw, step };
}

test('local, boot-pivot gait faces actual displacement; idle breath is restrained and reset is reversible', () => {
  const { parent, people, self, draw, fencing } = fixture();
  const o = people.get(self.id);
  o.scale.set(1.1, 1.2, 1.3); o.rotation.y = 0.2;
  const scale = o.scale.clone(), rotation = o.quaternion.clone(), anchor = o.position.clone();
  const idle = [], moving = [];
  for (let i = 0; i < 300; i++) {
    parent.position.x += 100; parent.rotation.z += 0.19; draw();
    assert.deepEqual(o.position, anchor);
    assert.ok(up(o).y > 0.9995, 'ship motion must not count as walking');
    idle.push(o.scale.y / scale.y);
  }
  assert.ok(Math.min(...idle) > 0.99 && Math.max(...idle) < 1.01 && Math.max(...idle) - Math.min(...idle) > 0.004);
  for (let i = 0; i < 120; i++) {
    anchor.x -= 0.075; o.position.copy(anchor); draw();
    assert.deepEqual(o.position, anchor); moving.push(o.scale.y / scale.y);
  }
  assert.ok(forward(o).x < -0.95 && up(o).x < -0.055, 'lean into the reflected local X direction');
  assert.ok(Math.max(...moving) - Math.min(...moving) > 0.018);
  for (let i = 0; i < 120; i++) draw();
  assert.ok(up(o).y > 0.9995); assert.deepEqual(o.position, anchor);
  fencing.reset(); fencing.reset();
  assert.deepEqual(o.scale, scale); assert.ok(o.quaternion.equals(rotation));
  assert.deepEqual(parent.children, [o]);
});

function duel(room = 2) {
  const f = fixture(room);
  f.foe = f.add(-19, 2.4, 0, { ship: 22, aboard: f.ship.id, room: room === 2 ? 6 : room });
  f.a = f.people.get(f.self.id); f.b = f.people.get(f.foe.id);
  f.hit = (kind, fields = {}) => f.world.events.push({
    id: -91, kind, frame: f.world.frame, who: f.self.id, victim: f.foe.id, ship: f.ship.id, ...fields
  });
  return f;
}

test('idle boarders face a real opponent, while keel up is inverted and market strangers are neutral', () => {
  for (const room of [0, 2, 7]) {
    const { a, b, step } = duel(room); step(30);
    assert.ok(forward(a).x > .99 && forward(b).x < -.99);
    assert.ok(up(a).y * (room === 7 ? -1 : 1) > .99);
  }
  const f = duel(5); f.step(30); assert.ok(forward(f.a).z > .99);
  const m = duel(0); m.foe.ship = m.ship.id; m.foe.aboard = 0;
  m.step(15); assert.ok(forward(m.a).z > .99);
  m.foe.rebel = true; m.step(15); assert.ok(forward(m.a).x > .99);
  const convoy = duel();
  convoy.world.ships = [convoy.ship, { id: convoy.foe.ship, leader: convoy.ship.id }];
  convoy.step(20); assert.ok(forward(convoy.a).z > .99, 'a prize shares its flagship faction');
});

test('signed personal hits kick the gunner, stagger the actual victim and resolve once per signal', () => {
  const f = duel(); f.add(-6, -1, 1); f.step(20);
  const bystander = f.people.get(-6);
  f.hit('bullet', { frame: f.world.frame - 3 }); f.draw();
  assert.ok(up(f.a).x < -.07, 'shooter leans back');
  for (let i = 0; i < 7; i++) f.draw();
  assert.ok(up(f.b).x > .1 && f.b.scale.y < .99, 'victim falls away from shooter');
  assert.ok(up(bystander).y > .999);
  // Snapshots repeat at a lower rate than the renderer (or can stall).
  for (let i = 0; i < 90; i++) f.draw();
  assert.ok(up(f.a).y > .999 && up(f.b).y > .999, 'same signal must not retrigger');
  f.hit('cutlass', { id: -92 }); f.step(3);
  assert.ok(up(f.a).x > .06 && Math.abs(forward(f.a).z) > .12, 'blade lunge and twist');
  f.world.frame += 30; f.draw();
  assert.ok(up(f.a).y > .999 && up(f.b).y > .999, 'skip expired impulses on frame jumps');
});

function effect(f) {
  const meshes = [];
  f.parent.traverseVisible(o => { if (o.isMesh) meshes.push(o); });
  assert.ok(meshes.length <= 1, 'batch all live strikes in one draw');
  return meshes[0];
}
function vertices(f) {
  const mesh = effect(f); assert.ok(mesh, 'expected an active strike');
  const g = mesh.geometry, ps = g.attributes.position, pts = [];
  assert.ok(g.drawRange.count > 0 && g.drawRange.count <= ps.count);
  for (let i = 0; i < g.drawRange.count; i++) pts.push(new T.Vector3().fromBufferAttribute(ps, i));
  assert.ok(pts.every(p => Number.isFinite(p.lengthSq())));
  return pts;
}
function socket(o, x, y, z) {
  return new T.Vector3(x, y, z).multiply(o.scale).applyQuaternion(o.quaternion).add(o.position);
}

for (const kind of ['cutlass', 'bullet']) test(`${kind}: stroke grows to the live chest from the posed weapon, then clears`, () => {
  const f = duel(); f.parent.rotation.set(.4, 1.2, .7); f.parent.position.set(700, 850, -351);
  f.step(20); f.hit(kind); f.draw();
  const a = f.a.position.clone(), b = f.b.position.clone();
  const first = vertices(f);
  assert.ok(Math.max(...first.map(p => p.x)) < b.x - .4, 'travelling leading edge');
  f.b.position.z += .45; f.draw(kind === 'cutlass' ? .095 : .069);
  const pts = vertices(f);
  const source = kind === 'cutlass' ? socket(f.a, 1.093, .819, .724) : socket(f.a, -.450, .920, .564);
  const chest = socket(f.b, 0, 1.24, .14);
  for (const target of [source, chest]) assert.ok(pts.some(p => p.distanceTo(target) < .035), 'anchored to a rendered socket');
  const chord = new T.Line3(source, chest);
  const mid = pts.filter(p => Math.abs(chord.closestPointToPointParameter(p, true) - .5) < .12);
  assert.ok(mid.length);
  const bend = Math.max(...mid.map(p => p.distanceTo(chord.closestPointToPoint(p, true, new T.Vector3()))));
  assert.ok(kind === 'cutlass' ? bend > .4 : bend < .14, 'curved blade and straight pistol paths differ');
  assert.deepEqual(f.a.position, a); assert.deepEqual(f.b.position, b.add(new T.Vector3(0, 0, .45)));
  f.draw(.4); assert.equal(effect(f), undefined);
});

test('ignore cannon, bounty, stale, future, self, absent, cross-layer, wrong-ship and detached hits', () => {
  const f = duel(); f.add(-7, 0, 1, { room: 7 }); f.add(-9, 2, 1);
  new T.Group().add(f.people.get(-9));
  for (const [idx, fields] of [{ victim: 0 }, { victim: -7 }, { who: -9 }, { victim: f.self.id },
    { victim: -234 }, { ship: 12 }, { frame: 2 }, { frame: 64 }, { kind: 'impact' }].entries()) {
    f.hit('bullet', { id: -idx - 1, ...fields });
  }
  f.draw(); assert.equal(effect(f), undefined); assert.ok(up(f.a).y > .999);
  f.step(4); assert.ok(effect(f), 'future event becomes valid at its own frame');
  f.people.delete(-19); f.draw(); assert.equal(effect(f), undefined);
});

test('no leakage or snapshot replay across camera switches, reparent, respawn, rewind or reset', () => {
  const f = duel(); f.hit('bullet'); f.draw();
  const mesh = effect(f); assert.ok(mesh);
  let freed = 0;
  for (const item of [mesh.geometry, mesh.material]) item.addEventListener('dispose', () => freed++);
  f.self.room = 1; f.draw();
  assert.equal(freed, 2); assert.equal(f.parent.children.length, 2);
  for (const r of [3, 4, 2]) { f.self.room = r; f.draw(); assert.equal(effect(f), undefined); }
  f.world.frame = 2; f.world.events = []; f.hit('bullet'); f.draw(); assert.ok(effect(f));
  const old = f.parent; f.parent = new T.Group(); f.parent.add(f.a, f.b); f.draw();
  assert.equal(old.children.length, 0); assert.equal(effect(f), undefined);
  f.hit('cutlass', { id: 2 }); f.draw(); assert.ok(effect(f));
  f.b.removeFromParent(); const replacement = new T.Group(); f.people.set(-19, replacement);
  f.parent.add(replacement); f.draw(); assert.equal(effect(f), undefined);
  f.ship.id = 24; f.draw(); assert.equal(f.parent.children.length, 2);
  f.world.events = []; f.fencing.reset(); f.draw(); assert.equal(effect(f), undefined);
  f.hit('bullet'); f.draw(); assert.ok(effect(f));
  f.fencing.reset(); assert.equal(f.parent.children.length, 2);
});

test('a side hit knocks the shooter away from its source, even mid-shot and inverted', () => {
  for (const room of [0, 7]) {
    const f = duel(room);
    f.add(-21, -1, 4, { ship: 22, aboard: f.ship.id, rank: 1 }); f.step(20);
    f.hit('bullet'); f.hit('bullet', {id: 14, who: -21, victim: f.self.id});
    f.draw(); f.draw(.07);
    assert.ok(forward(f.a).x > .92, 'aim at outgoing target');
    assert.ok(up(f.a).z < -.12, 'stagger away from incoming fire instead of own target');
  }
});

test('24 concurrent signed strokes share a buffer, handle overlap and release in repeated view cycles', () => {
  const f = duel(7); f.a.position.copy(f.b.position);
  for (let n = 0; n < 10; n++) {
    f.world.events.length = 0;
    for (let i = 0; i < 24; i++) f.hit(i % 2 ? 'bullet' : 'cutlass', { id: -100 * n - i - 1 });
    f.draw(); const mesh = effect(f); f.draw(.07);
    assert.equal(effect(f), mesh);
    const pts = vertices(f);
    assert.ok(pts.length > 24 * 100 && pts.every(p => p.y < -5));
    f.step(18); assert.equal(effect(f), undefined);
    f.fencing.reset(); assert.equal(f.parent.children.length, 2);
    assert.deepEqual(f.a.scale.toArray(), [1,1,1]);
  }
});
