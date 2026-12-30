import * as T from 'three';

// Tools/PoseRig/bind.py: [vertex count, topology check, (joint, triangles)...]
// 0 suit & shoulder shells; 1..6 thigh/shin/boot; 7..12 sleeve/cuff/glove
// including everything in its grasp; 13/14 lined coat halves; 15 sash.
const runs = [
  [ // Crew
    [1636, -1882320600, 1, 96, 2, 80, 4, 96, 5, 80, 0, 92, 7, 76, 8, 76, 10, 76, 11, 76],
    [3060, -526231994, 1, 36, 3, 68, 2, 104, 4, 36, 6, 68, 5, 104, 0, 572, 8, 80, 0, 84, 9, 142, 11, 80, 0, 84, 12, 230],
    [4068, -920683692, 1, 48, 3, 56, 2, 144, 4, 48, 6, 56, 5, 144, 0, 720, 15, 24, 0, 288, 7, 36, 8, 96, 0, 36, 10, 36, 11, 96, 0, 36, 12, 288],
    [2058, 288651452, 1, 28, 3, 92, 2, 80, 4, 28, 6, 92, 5, 80, 0, 272, 8, 50, 9, 112, 11, 50, 12, 112],
    [806, 1065110203, 3, 12, 6, 12, 0, 240, 8, 12, 0, 28, 11, 12, 0, 28, 12, 112],
    [1534, -693145779, 2, 28, 5, 28, 0, 144, 15, 24, 0, 236, 8, 32, 0, 76, 11, 32, 0, 76],
    [861, 649043442, 0, 356, 7, 56, 10, 56],
    [144, 1241544529, 0, 80],
    [235, 694734846, 0, 188],
  ],
  [ // Officer
    [1636, 1296416609, 1, 96, 2, 80, 4, 96, 5, 80, 0, 92, 7, 76, 8, 76, 10, 76, 11, 76],
    [3730, 1249553680, 1, 36, 3, 124, 2, 104, 4, 36, 6, 124, 5, 104, 0, 656, 8, 80, 0, 84, 9, 262, 11, 80, 0, 84, 12, 230],
    [5172, -1583624172, 1, 48, 2, 144, 4, 36, 5, 144, 13, 188, 14, 188, 0, 756, 15, 24, 0, 468, 7, 36, 8, 96, 0, 72, 9, 160, 10, 36, 11, 96, 0, 72, 12, 236],
    [1871, -1226163373, 1, 28, 3, 92, 2, 36, 6, 92, 5, 36, 0, 388, 8, 50, 9, 140, 11, 50, 12, 112],
    [1086, -1855631919, 3, 12, 6, 12, 0, 200, 8, 12, 0, 28, 9, 200, 11, 12, 0, 28, 12, 112],
    [1640, 1104197362, 2, 44, 5, 44, 13, 10, 14, 10, 0, 280, 7, 56, 0, 76, 10, 56, 0, 76],
    [276, 1498761235, 2, 28, 5, 28, 0, 24, 9, 24, 12, 52],
    [1050, -810643316, 13, 110, 14, 110, 0, 120, 15, 24, 0, 80, 8, 32, 11, 32],
    [144, 983888809, 0, 80],
    [295, -175990034, 0, 188, 9, 36],
  ],
  [ // Captain
    [1636, -437722173, 1, 96, 2, 80, 4, 96, 5, 80, 0, 92, 7, 76, 8, 76, 10, 76, 11, 76],
    [3798, -2011521645, 1, 36, 3, 124, 2, 104, 4, 36, 6, 124, 5, 104, 0, 680, 8, 80, 0, 84, 9, 262, 11, 80, 0, 84, 12, 230],
    [6156, -1130124789, 1, 48, 2, 144, 4, 36, 5, 144, 13, 188, 14, 188, 0, 768, 15, 24, 0, 808, 7, 36, 8, 96, 0, 168, 9, 160, 10, 36, 11, 96, 0, 168, 12, 236],
    [1872, 1734313421, 1, 28, 3, 92, 2, 36, 6, 92, 5, 36, 0, 388, 8, 50, 9, 140, 11, 50, 12, 112],
    [1134, 714132327, 3, 12, 6, 12, 0, 228, 8, 12, 0, 28, 9, 200, 11, 12, 0, 28, 12, 112],
    [1400, 229637113, 2, 44, 5, 44, 13, 10, 14, 10, 0, 188, 7, 56, 0, 76, 10, 56, 0, 76],
    [276, -1104741890, 2, 28, 5, 28, 0, 24, 9, 24, 12, 52],
    [1194, 47832265, 13, 110, 14, 110, 0, 120, 15, 24, 0, 152, 8, 32, 11, 32],
    [504, 1462102280, 0, 272],
    [292, 1663310623, 0, 188, 9, 36],
    [216, 954298836, 0, 116],
  ],
];

const names = ['Crew', 'Officer', 'Captain'];
const {sin, cos, max} = Math;
const V = (x,y,z) => new T.Vector3(x,y,z);
const bore = [null, V(-.245652,-.226195,.942598), V(-.196155,-.511853,.836379)];
export const muzzles = [[-.353,.87,.144],[-.457165,1.082422,.565678],[-.449632,.919924,.563924]];
function ease(t) { t = T.MathUtils.clamp(t,0,1); return t*t*(3-2*t); }

// Share a single immutable, grouped skin per Harbor template. Keep all finishes
// and the exact original index order; never install attributes on a yard clone.
function skin(parts, rows) {
  const count = rows.reduce((n,a) => n + a[0], 0);
  const verts = new Float32Array(count*8), joints = new Uint8Array(count*4), weights = new Uint8Array(count*4);
  const index = new Uint16Array(parts.reduce((n,p) => n + p.geometry.index.count,0));
  const g = new T.BufferGeometry();
  let base = 0, start = 0;
  for (let i=0; i<rows.length; i++) {
    const row = rows[i], src = parts[i].geometry, ix = src.index.array;
    const {position, normal, uv} = src.attributes;
    if (position?.count !== row[0] || normal?.count !== row[0] || uv?.count !== row[0]) return null;
    for (let j=0; j<row[0]; j++) {
      const k = (base+j)*8;
      verts[k] = position.getX(j); verts[k+1] = position.getY(j); verts[k+2] = position.getZ(j);
      verts[k+3] = normal.getX(j); verts[k+4] = normal.getY(j); verts[k+5] = normal.getZ(j);
      verts[k+6] = uv.getX(j); verts[k+7] = uv.getY(j);
    }
    let at = 0, check = 2166136261;
    for (let j=2; j<row.length; j+=2) {
      const end = at + 3*row[j+1];
      if (end > ix.length) return null;
      for (; at<end; at++) {
        check = Math.imul(check ^ ix[at], 16777619);
        const id = base + ix[at];
        index[start+at] = id; joints[id*4] = row[j]; weights[id*4] = 255;
      }
    }
    if (at !== ix.length || check !== row[1]) return null;
    g.addGroup(start, at, i); base += row[0]; start += at;
  }
  const buf = new T.InterleavedBuffer(verts,8);
  g.setAttribute('position',new T.InterleavedBufferAttribute(buf,3,0));
  g.setAttribute('normal',new T.InterleavedBufferAttribute(buf,3,3));
  g.setAttribute('uv',new T.InterleavedBufferAttribute(buf,2,6));
  g.setAttribute('skinIndex',new T.BufferAttribute(joints,4));
  g.setAttribute('skinWeight',new T.BufferAttribute(weights,4,true));
  g.setIndex(new T.BufferAttribute(index,1));
  return g;
}

export class PoseBank {
  constructor() { this.cache = new Map(); }
  fit(actor, rank) {
    const group = actor.children.find(o => o.name === names[rank]);
    const parts = group?.children, rows = runs[rank];
    if (!group?.visible || !rows || parts.length !== rows.length ||
        parts.some(o => !o.visible || !o.isMesh || !o.geometry.index)) return null;
    // Clones share every finish. A replaced sleeve must still pass binding
    // checks even if the first batch happens to match another actor.
    const key = parts.map(p => p.geometry.id).join(',');
    let g = this.cache.get(key);
    if (!g) {
      g = skin(parts,rows);
      if (!g) return null;
      this.cache.set(key,g);
    }
    return new PoseRig(group,rank,g);
  }
  dispose() {
    for (const g of this.cache.values()) g.dispose();
    this.cache.clear();
  }
}

// Detached bones are actor-space matrices, never orbit-space: no precision loss
// and no scene traversal needed to resolve a weapon before rendering the frame.
class PoseRig {
  constructor(group,rank,g) {
    this.group = group; this.rank = rank;
    const parts = group.children;
    const mesh = this.mesh = new T.SkinnedMesh(g,parts.map(p => p.material));
    mesh.name = 'PoseRig'; mesh.layers.mask = parts[0].layers.mask;
    mesh.castShadow = parts[0].castShadow; mesh.receiveShadow = parts[0].receiveShadow;
    mesh.boundingSphere = new T.Sphere(V(0,1,0),1.85);
    mesh.bindMode = T.DetachedBindMode;
    this.bones = Array.from({length:16}, () => new T.Bone());
    mesh.bind(new T.Skeleton(this.bones),new T.Matrix4());
    mesh.visible = false; group.parent.add(mesh);
    this.euler = new T.Euler(0,0,0,'YXZ');
    this.q = new T.Quaternion(); this.level = new T.Quaternion();
    this.aim = V(); this.aimRotation = new T.Quaternion();
    this.a = V(); this.b = V(); this.c = V(); this.d = V();
    this.hip = V(); this.knee = V(); this.ankle = V(); this.bent = V(); this.foot = V();
    this.shoulder = V(); this.elbow = V(); this.hand = V(); this.joint = V();
  }
  release() {
    this.group.visible = true;
    this.mesh.removeFromParent(); this.mesh.skeleton.dispose();
  }
  turn(x,y=0,z=0) { return this.q.setFromEuler(this.euler.set(x,y,z)); }
  // Each joint maps a bind pivot to a posed point. Uniform stretch between
  // knee and ankle absorbs the small reach difference of a planted foot.
  place(id, pivot, at, q, scale=1) {
    const bone = this.bones[id];
    bone.position.copy(pivot).applyQuaternion(q).multiplyScalar(-scale).add(at);
    bone.scale.setScalar(scale);
    bone.matrixWorld.compose(bone.position,q,bone.scale);
  }
  span(id, a,b, start,end) {
    const u = this.a.subVectors(b,a), v = this.b.subVectors(end,start);
    // Center the residual inside overlapping knee/boot cuffs, rather than
    // swelling the armour to reach a fully extended foot.
    const reach = v.length()/u.length(), scale = T.MathUtils.clamp(reach,.94,1.06);
    const seat = this.d.copy(start).addScaledVector(v,.5*(1-scale/reach));
    this.place(id,a,seat,this.q.setFromUnitVectors(u.normalize(),v.normalize()),scale);
  }
  leg(s,w,lead,lift) {
    const i = s<0 ? 1 : 4, z = s*(this.rank===1 ? -.076 : .092);
    const hip = this.hip.set(.087*s,.922,-.024), knee = this.knee.set(.148*s,.536,z+.024);
    const ankle = this.ankle.set(s*(this.rank ? .168 : .181),.16,z);
    const foot = this.foot.set(ankle.x,.16+.16*lift,z*(1-w)+.35*lead).applyQuaternion(this.level);
    const bent = this.bent.copy(knee).addScaledVector(this.c.subVectors(foot,ankle),.5);
    bent.z += .22*lift;
    this.span(i,hip,knee,hip,bent); this.span(i+1,knee,ankle,bent,foot);
    this.place(i+2,ankle,foot,this.level);
    const hem = this.d.set(.1*s,.981,0);
    if (this.rank) this.place(s<0 ? 13 : 14,hem,hem,this.turn(-.32*lead-.12*lift));
    if (s<0) {
      const sash = this.d.set(-.107,.925,.152);
      this.place(15,sash,sash,this.turn(-.52*max(0,lead)-.46*lift));
    }
  }
  arm(s,lead,cut,u,gun,kick) {
    const i = s<0 ? 7 : 10;
    const upper = this.shoulder.set(.238*s,1.321,-.003), elbow = this.elbow.set(.323*s,1.078,s>0 ? .016 : -.024);
    const hand = s>0 ? this.hand.set(.394,.924,.247) : this.rank ?
      this.hand.set(-.368,this.rank===2 ? .982 : 1.044,.254) : this.hand.set(-.353,.87,.144);
    const blade = s>0 ? cut : 0, raise = s<0 ? gun : 0;
    const reach = blade*(.22+.94*u) + raise*(.94-.25*kick);
    this.place(i,upper,upper,this.turn(.53*lead-reach+(s<0 ? .31*cut : 0),0,.19*blade));
    const pivot = this.joint.copy(elbow).applyMatrix4(this.bones[i].matrixWorld);
    this.place(i+1,elbow,pivot,this.turn(.34*lead+blade*(-.95+.48*u)-raise*(.32+.34*kick),
      blade*(.44-.86*u)+.24*raise));
    pivot.copy(hand).applyMatrix4(this.bones[i+1].matrixWorld);
    const q = this.turn(.21*lead-.52*raise+blade*(-.31+.3*u),blade*(.45-1.62*u),blade*(.72-.39*u));
    if (raise && this.rank) {
      // The bore is 111 mm above the grip. Aim the ray through the live
      // chest, not a parallel ray passing through the wrist instead.
      const delta = this.a.subVectors(this.aim,pivot);
      if (delta.lengthSq()>.12) {
        const run = Math.sqrt(delta.lengthSq()-.111**2)-.307;
        const ray = this.b.fromArray(muzzles[this.rank]).sub(hand).addScaledVector(bore[this.rank],run);
        q.slerp(this.aimRotation.setFromUnitVectors(ray.normalize(),delta.normalize()),raise);
      }
    }
    this.place(i+2,hand,pivot,q);
  }
  weapon(point,gun) {
    if (this.mesh.visible) point.applyMatrix4(this.bones[gun ? 9 : 12].matrixWorld);
  }
  pose(w,stride,pitch,roll,attack) {
    const age = attack?.age ?? 1, u = ease(age/.145);
    const cut = attack && !attack.gun ? 1-ease((age-.145)/.2) : 0;
    const gun = attack?.gun ? 1-ease((age-.17)/.17) : 0;
    const active = w>.008 || cut+gun>0;
    this.group.visible = !active; this.mesh.visible = active;
    if (!active) return;
    this.level.copy(this.turn(pitch,0,roll)).invert();
    const lead = w*sin(stride), lift = cos(stride);
    const lunge = lead + (1-w)*.51*cut*u, swing = lead*(1-cut-gun);
    this.leg(-1,w,-lunge,w*max(0,-lift)**2); this.leg(1,w,lunge,w*max(0,lift)**2);
    this.arm(-1,-swing,cut,u,gun,max(0,1-age/.19)**2); this.arm(1,swing,cut,u,0,0);
  }
}
