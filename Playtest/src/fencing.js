import * as T from 'three';
import { PoseBank, muzzles } from './PoseRig.js';

const { PI, sin, cos, atan2, exp, hypot, min, max } = Math;
const clamp = x => min(1, max(0, x));
const walking = room => room === 0 || room === 2 || room === 5 || room === 6 || room === 7;
const layer = room => room === 3 ? 0 : room === 1 || room === 4 || room === 6 ? 2 : room;
const rest = p => p.room === 3 ? (p.slot % 2 ? -1 : 1) * PI / 2 : p.aboard ? PI : 0;

// Harbor's pivot is between the boots. Always pose from the bind scale,
// never from the last animation sample. The caller owns position and interpolation.
class Body {
  constructor(o, p) {
    this.o = o;
    this.bind = o.scale.clone();
    this.original = o.quaternion.clone();
    this.applied = o.quaternion.clone();
    this.angles = new T.Euler(0, 0, 0, 'YXZ');
    this.last = o.position.clone();
    this.seed = (p.id % 997) * 2.39996;
    this.stride = this.seed;
    this.walk = 0;
    this.yaw = this.goal = rest(p);
    this.room = p.room;
  }
  release() {
    this.rig?.release();
    this.o.scale.copy(this.bind);
    if (this.o.quaternion.equals(this.applied)) this.o.quaternion.copy(this.original);
  }
  sample(p, world, dt) {
    const v = this.o.position, dx = v.x - this.last.x, dz = v.z - this.last.z;
    this.last.copy(v);
    this.p = p;
    this.faction = p.ship;
    if (world.ships) for (const s of world.ships) if (s.id === p.ship) { this.faction = s.leader || s.id; break; }
    this.attack = this.hit = null;
    this.present = true;
    const distance = hypot(dx, dz);
    const speed = walking(p.room) && distance < 1.6 && dt > 0 ? distance / dt : 0;
    this.walk += (clamp((speed - .16) / 4) - this.walk) * (1 - exp(-dt * 14));
    this.stride = (this.stride + dt * (6 + 9 * this.walk)) % (2 * PI);
    if (speed > .25) this.goal = atan2(dx, dz);
    if (!walking(p.room)) this.goal = rest(p);
  }
  face(bodies, dt) {
    let target = this.attack?.to ?? this.hit?.from;
    if (!target && this.walk < .1 && this.room !== 5) {
      let best = 12 * 12;
      for (const b of bodies.values()) {
        if (b.p.ship === this.p.ship ? b.p.rebel === this.p.rebel : b.faction === this.faction) continue;
        const r = b.last.distanceToSquared(this.last);
        if (r < best) { best = r; target = b; }
      }
    }
    if (target) {
      const dx = target.last.x - this.last.x, dz = target.last.z - this.last.z;
      if (dx * dx + dz * dz > .001) this.goal = atan2(dx, dz);
    }
    const turn = this.goal - this.yaw;
    this.yaw += atan2(sin(turn), cos(turn)) * (1 - exp(-dt * (this.attack || this.hit ? 48 : 15)));
  }
  pose(time, bank) {
    const sway = sin(this.stride), w = this.walk;
    const breath = sin(time * 2.2 + this.seed) * (1 - w);
    const t = this.attack?.age ?? 1;
    const kick = this.attack?.gun ? clamp(1 - t / .19) ** 2 : 0;
    const swing = this.attack && !this.attack.gun ? clamp(1 - (t - .09) / .22) : 0;
    const twist = swing * (.32 - .9 * clamp(t / .105));
    const impact = this.hit ? this.hit.age - this.hit.contact : -1;
    const flinch = impact < 0 ? 0 : clamp(1 - impact / .26) ** 2;
    const up = this.room === 7 ? -1 : 1, heading = this.yaw + up * twist;
    let pitch = .008 * breath + w * (.123 + .018 * cos(2 * this.stride))
      + .16 * swing * clamp(t / .07) - .17 * kick;
    let roll = .004 * breath + .043 * sway * w + .09 * swing + .045 * kick;
    if (flinch) {
      // The victim can be mid-attack facing somebody else. Resolve the blow in that stance.
      const at = this.hit.from.last;
      const angle = atan2(at.x - this.last.x, at.z - this.last.z) - heading;
      pitch -= .23 * flinch * cos(angle);
      roll += (.23 * up * sin(angle) - .046) * flinch;
    }
    const height = 1 + .005 * breath + w * (.016 * cos(2 * this.stride) - .006) - .045 * flinch;
    this.o.scale.copy(this.bind); this.o.scale.y *= height;
    this.angles.set(up * pitch, heading, up < 0 ? PI + roll : roll);
    this.o.quaternion.setFromEuler(this.angles);
    this.applied.copy(this.o.quaternion);
    this.pitch = pitch; this.roll = roll;
    if ((w > .008 || this.attack) && this.rig === undefined) this.rig = bank.fit(this.o, this.p.rank);
  }
  articulate() {
    if (!this.rig) return;
    if (this.attack?.gun) socket(this.rig.aim, this.attack.to, chest).sub(this.last)
      .applyQuaternion(this.rig.aimRotation.copy(this.o.quaternion).invert()).divide(this.o.scale);
    this.rig.pose(this.walk, this.stride, this.pitch, this.roll, this.attack);
  }
}

// Exact tip and coil-lock locations in Harbor's +Z model space (Crew has only a left glove).
const tips = [[1.067035, .708783, .724199], [1.014278, .585547, .724199], [1.092727, .818759, .724199]];
const chest = [0, 1.24, .14];
const ice = new T.Color(.015, 1.3, 2.35), ember = new T.Color(3, .46, .025), core = new T.Color(4.4, 3.9, 3.2);
const limit = 24; // Same as World's signal window.
const ring = () => Array.from({length: 4}, () => new T.Vector3());
function socket(out, b, at, gun) {
  out.fromArray(at);
  if (gun !== undefined) b.rig?.weapon(out, gun);
  return out.multiply(b.o.scale).applyQuaternion(b.o.quaternion).add(b.last);
}

// One dynamic, opaque, depth-tested batch. A diamond section keeps the edge readable
// at both walking-camera angles, including when the chord points straight at the eye.
class Trails {
  constructor(parent) {
    const g = new T.BufferGeometry();
    // 12 sections x 4 sides + at most 12 flash rays. Only upload the live prefix.
    for (const key of ['position', 'color']) g.setAttribute(key,
      new T.BufferAttribute(new Float32Array(limit * 60 * 6 * 3), 3).setUsage(T.DynamicDrawUsage));
    this.mesh = new T.Mesh(g, new T.MeshBasicMaterial({vertexColors: true, side: T.DoubleSide}));
    this.mesh.name = 'Boarding / blade & coil'; this.mesh.frustumCulled = false;
    parent.add(this.mesh);
    this.a = new T.Vector3(); this.b = new T.Vector3(); this.side = new T.Vector3();
    this.center = new T.Vector3(); this.prev = ring(); this.next = ring();
  }
  dispose() {
    this.mesh.removeFromParent(); this.mesh.geometry.dispose(); this.mesh.material.dispose();
  }
  quad(a, b, c, d, color) {
    const {position, color: rgb} = this.mesh.geometry.attributes, i = this.count;
    a.toArray(position.array, i * 3); b.toArray(position.array, (i + 1) * 3); c.toArray(position.array, (i + 2) * 3);
    a.toArray(position.array, (i + 3) * 3); c.toArray(position.array, (i + 4) * 3); d.toArray(position.array, (i + 5) * 3);
    for (let k = i; k < i + 6; k++) rgb.setXYZ(k, color.r, color.g, color.b);
    this.count += 6;
  }
  flash(at, t, size, up, tint) {
    if (t < 0 || t >= 1) return;
    const [a, b, c, d] = this.prev, v = this.center;
    for (let k = 0; k < 6; k++) {
      const angle = k * 2.4, x = cos(angle), z = sin(angle), r = size * (1 - t);
      v.set(x, up * (.2 + .5 * (k % 2)), z);
      a.copy(at).addScaledVector(v, size * t);
      c.copy(a).addScaledVector(v, r * (.72 + .2 * (k % 3)));
      b.set(-z, 0, x).multiplyScalar(.1 * r).add(a).addScaledVector(v, .32 * r);
      d.set(z, 0, -x).multiplyScalar(.1 * r).add(a).addScaledVector(v, .32 * r);
      this.quad(a, b, c, d, k % 2 ? tint : core);
    }
  }
  trace(s) {
    const after = s.age - s.contact, span = s.gun ? .105 : .18;
    if (after >= span) return;
    const anchors = s.gun ? muzzles : tips;
    const a = socket(this.a, s.from, anchors[s.from.p.rank] ?? anchors[0], s.gun);
    const b = socket(this.b, s.to, chest), up = s.from.room === 7 ? -1 : 1;
    const tint = s.gun ? ember : ice, n = s.gun ? 6 : 12;
    const side = this.side.set(b.z - a.z, 0, a.x - b.x);
    if (side.lengthSq() < .0001) side.set(1, 0, 0);
    side.normalize().multiplyScalar(up);
    const tail = clamp((after - .015) / (span - .015)), head = min(1, .23 + .77 * s.age / s.contact);
    let prev = this.prev, next = this.next;
    for (let i = 0; i <= n; i++) {
      const t = i / n, u = tail + (head - tail) * t;
      const arc = s.gun ? 0 : 4 * u * (1 - u);
      const p = this.center.lerpVectors(a, b, u).addScaledVector(side, .68 * arc);
      p.y += up * .42 * arc;
      const width = (s.gun ? .067 : .175) * (1 - tail) * Math.sqrt(4 * t * (1 - t));
      next[0].copy(p).addScaledVector(side, .48 * width);
      next[1].copy(p).y += up * .55 * width;
      next[2].copy(p).addScaledVector(side, -width);
      next[3].copy(p).y -= up * .55 * width;
      if (i) for (let k = 0; k < 4; k++) {
        const j = (k + 1) % 4;
        this.quad(prev[k], prev[j], next[j], next[k], k === 0 || k === 3 ? core : tint);
      }
      const swap = prev; prev = next; next = swap;
    }
    if (s.gun) this.flash(a, s.age / .085, .32, up, tint);
    this.flash(b, after / span, .57, up, tint);
  }
  draw(live) {
    this.count = 0;
    for (const strike of live) this.trace(strike);
    this.mesh.visible = this.count !== 0;
    if (!this.count) return;
    const g = this.mesh.geometry;
    g.setDrawRange(0, this.count);
    for (const attr of [g.attributes.position, g.attributes.color]) {
      attr.clearUpdateRanges(); attr.addUpdateRange(0, this.count * 3); attr.needsUpdate = true;
    }
  }
}

export class Fencing {
  constructor() {
    this.bodies = new Map();
    this.bank = new PoseBank();
    this.seen = new Map();
    this.live = [];
    this.reset();
  }
  reset() {
    this.seen.clear(); this.frame = -1; this.time = 0;
    this.leave();
    this.bank.dispose();
  }
  leave() {
    for (const b of this.bodies.values()) b.release();
    this.bodies.clear(); this.live.length = 0; this.parent = null;
    this.trails?.dispose(); this.trails = null;
  }
  signals(events) {
    // Network snapshots repeat. Deduplicate by opaque (signed) ID, not a high-water mark.
    for (const [id, at] of this.seen) if (this.frame - at > 7) this.seen.delete(id);
    for (const e of events) {
      if (!e.victim || (e.kind !== 'bullet' && e.kind !== 'cutlass') || e.frame > this.frame ||
          this.frame - e.frame > 7 || this.seen.has(e.id)) continue;
      this.seen.set(e.id, e.frame);
      if (!this.parent || e.ship !== this.ship) continue;
      const from = this.bodies.get(e.who), to = this.bodies.get(e.victim);
      if (!from || !to || from === to) continue;
      if (this.live.length === limit) this.live.shift();
      const gun = e.kind === 'bullet';
      this.live.push({ from, to, gun, age: 0, contact: gun ? .065 : .09, start: this.time, frame: this.frame });
    }
    for (let i = this.live.length - 1; i >= 0; i--) {
      const s = this.live[i];
      s.age = max(this.time - s.start, (this.frame - s.frame) / 30);
      if (s.age > .46 || this.bodies.get(s.from.p.id) !== s.from || this.bodies.get(s.to.p.id) !== s.to) {
        this.live.splice(i, 1); continue;
      }
      s.from.attack ??= s; s.to.hit ??= s;
    }
  }
  draw(world, ship, hand, people, dt) {
    if (world.frame < this.frame) this.reset();
    this.frame = world.frame;
    const parent = people.get(hand.id)?.parent ?? people.values().next().value?.parent;
    if (!walking(hand.room) || !parent || ship.mode === 3 || ship.mode === 4) {
      if (this.parent) this.leave();
      this.signals(world.events);
      return;
    }
    if (this.parent !== parent || this.ship !== ship.id || this.room !== hand.room) this.leave();
    this.parent = parent; this.ship = ship.id; this.room = hand.room;
    this.time += max(0, dt); dt = min(.1, max(0, dt));
    for (const b of this.bodies.values()) b.present = false;
    for (const p of world.people) {
      const o = people.get(p.id);
      if (!o?.visible || o.parent !== parent || p.hp <= 0 || layer(p.room) !== layer(hand.room)) continue;
      let b = this.bodies.get(p.id);
      if (!b || b.o !== o || b.room !== p.room) {
        b?.release(); b = new Body(o, p); this.bodies.set(p.id, b);
      }
      b.sample(p, world, dt);
    }
    for (const [id, b] of this.bodies) {
      if (!b.present) { b.release(); this.bodies.delete(id); }
    }
    this.signals(world.events);
    for (const b of this.bodies.values()) { b.face(this.bodies, dt); b.pose(this.time, this.bank); }
    // Finish both root poses before aiming into the other actor's chest.
    for (const b of this.bodies.values()) b.articulate();
    if (this.live.length && !this.trails) this.trails = new Trails(parent);
    this.trails?.draw(this.live);
  }
}
