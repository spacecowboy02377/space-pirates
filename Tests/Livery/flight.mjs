// No game process or browser. Exercise the real Harbor GLBs and clothing adapter.
import assert from 'node:assert/strict';
import {readFileSync, existsSync} from 'node:fs';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Fencing} from '../../Playtest/src/fencing.js';

const file = name => new URL('../../' + name, import.meta.url);
assert.ok(existsSync(file('Playtest/src/livery.js')), 'Harbor characters need a wearable livery adapter');
const {fitLivery, removeLivery, clearLiveryCache} = await import('../../Playtest/src/livery.js');
const managed = process.argv[2] ? JSON.parse(readFileSync(process.argv[2],'utf8')) : null;

// No assumed mirror or skeleton. Check every GLB vertex and triangle against the
// paired HBR1 stream used by Harbor.cs, then ray-test the matching body surfaces.
function harbor(name,model) {
  const bytes = readFileSync(file(`Unity/Assets/Resources/Harbor/${name}.bytes`));
  const parts=[]; model.traverse(o=>{if(o.isMesh)parts.push(o.geometry);});
  assert.equal(bytes.toString('ascii',0,4),'HBR1');
  assert.equal(parts.length,bytes.readUInt32LE(4));
  let pos=8, tris=0;
  for (const g of parts) {
    const a=g.getAttribute('position'), n=bytes.readUInt32LE(pos+36), k=bytes.readUInt32LE(pos+40);
    assert.equal(a.count,n); assert.equal(g.index.count,k); pos+=44;
    for(let j=0;j<n;j++,pos+=32) {
      assert.equal(a.getX(j),bytes.readFloatLE(pos)); assert.equal(a.getY(j),bytes.readFloatLE(pos+4));
      assert.equal(a.getZ(j),bytes.readFloatLE(pos+8));
    }
    for(let j=0;j<k;j++,pos+=2) assert.equal(g.index.getX(j),bytes.readUInt16LE(pos));
    tris+=k/3;
  }
  assert.equal(pos,bytes.length);
  console.log(`PASS: ${name} HBR1 and GLB positions/indices coincide (${tris} body triangles)`);
}
const templates = await Promise.all(['Crew','Officer','Captain'].map(async name => {
  const b = readFileSync(file(`Art/Harbor/Web/${name}.glb`));
  const {scene} = await new GLTFLoader().parseAsync(b.buffer.slice(b.byteOffset, b.byteOffset + b.length), '');
  harbor(name,scene); return scene;
}));
const ship = {id:1, leader:0, design:2, mode:0};
const mounted = o => o.children.find(c => c.name === 'Livery');
const meshes = new Set(), mats = new Set();
const hands = (managed?.roster ?? [1,...Array.from({length:11},(_,i) => -1-i)].map((id,i) =>
  ({id, ship:1, rank:i===0?2:i<=2?1:0, hp:120}))).map(h=>({...h,room:0}));
const root = new T.Group(), people = new Map();
for (const h of hands) {
  const actor = templates[h.rank].clone();
  actor.position.set(-h.id,0,h.id*.1); root.add(actor); people.set(h.id,actor);
  const original = actor.children.slice(), pose = actor.matrix.clone();
  fitLivery(actor,h,ship);
  const node = mounted(actor);
  assert.ok(node?.isMesh && !node.children.length && !node.castShadow && !node.material.transparent);
  assert.ok(node.material.depthWrite && node.material.depthTest && !node.geometry.groups.length);
  assert.equal(actor.children.length, original.length+1);
  assert.deepEqual(actor.children.filter(x=>x!==node), original);
  assert.ok(actor.matrix.equals(pose));
  for (let i=0;i<20;i++) fitLivery(actor,{...h,slot:i,aboard:i},ship);
  assert.equal(mounted(actor),node);
  assert.equal(actor.children.length, original.length+1);
  meshes.add(node.geometry); mats.add(node.material);
}
assert.equal(meshes.size, 12, 'one captain, two officers and nine crew need distinct combinations');
assert.equal(mats.size, 1, 'all hands wear the same colours');
const h = hands[1], actor = people.get(h.id), node = mounted(actor), geo = node.geometry, mat = node.material;
const twin = templates[h.rank].clone(); fitLivery(twin,h,ship);
assert.equal(mounted(twin).geometry,geo); assert.equal(mounted(twin).material,mat);
fitLivery(actor,{...h, ship:2}, {id:2});
assert.notEqual(mounted(actor).material,mat); assert.equal(mounted(actor).geometry,geo);
fitLivery(actor,{...h, ship:2}, {id:2,leader:1});
assert.equal(mounted(actor).material,mat,'an appointed prize wears the flagship colours');
fitLivery(actor,{...h, rebel:true}, ship); assert.notEqual(mounted(actor).material,mat);
fitLivery(actor,{...h, rank:2}, ship); assert.notEqual(mounted(actor).geometry,geo);
fitLivery(actor,h,ship); assert.equal(mounted(actor).geometry,geo);
fitLivery(twin,{id:h.id,rank:h.rank},null); assert.equal(mounted(twin).material,mat,'missing home');
fitLivery(twin,h,null); assert.equal(mounted(twin).material,mat,'missing ship snapshot');
fitLivery(twin,{...h,aboard:2},{id:2,leader:3}); assert.equal(mounted(twin).material,mat,'ignore boarding target');
removeLivery(twin); removeLivery(twin); assert.ok(!mounted(twin));
fitLivery(null,h,ship); removeLivery(null);
for(const invalid of [null,{}, {rank:-1}, {rank:3}, {rank:'length'}, {rank:'0'}]) {
  fitLivery(twin,h,ship); fitLivery(twin,invalid,ship);
  assert.ok(!mounted(twin),'invalid rank must dismount the old fitting');
}
assert.equal(mounted(actor).geometry,geo);
console.log('PASS: actual Harbor actors, 12 outfits, shared fleet finish, refit, mutiny and cache reuse');

const streams = [...meshes];
function stats(g) {
  assert.ok(g.index.array instanceof Uint16Array);
  const {position,normal,uv}=g.attributes;
  for (const a of [position,normal,uv]) assert.ok(a.array.every(Number.isFinite));
  const v=new T.Vector3();
  for (let i=0;i<position.count;i++) {
    assert.ok(Math.abs(v.fromBufferAttribute(normal,i).length()-1)<1e-5,'bad normal');
    const {x,y,z}=v.fromBufferAttribute(position,i);
    assert.ok(Math.abs(x)>.2&&Math.abs(x)<.53&&y>1.19&&y<1.455&&z>=-.54&&z<.143,'shoulder envelope');
  }
  const face=new T.Triangle();
  for (let i=0;i<g.index.count;i+=3) {
    const [a,b,c]=g.index.array.subarray(i,i+3);
    assert.ok(Math.max(a,b,c)<position.count);
    face.setFromAttributeAndIndices(position,a,b,c);
    assert.ok(face.getArea()>1e-6,'degenerate face');
    assert.ok(uv.getX(a)===uv.getX(b)&&uv.getX(b)===uv.getX(c),'palette bleed');
  }
  return {triangles:g.index.count/3,bytes:g.index.array.byteLength+[position,normal,uv].reduce((s,a)=>s+a.array.byteLength,0)};
}

const metrics=streams.map(stats);
console.log('12-hand payload (position + normal + UV + uint16 index):', {
  triangles:metrics.reduce((n,x)=>n+x.triangles,0), bytes:metrics.reduce((n,x)=>n+x.bytes,0),
  paletteBytes:mat.map.image.data.length+mat.emissiveMap.image.data.length
});

let rays=0;
for (const [rank,model] of templates.entries()) for(const id of [2,3]) {
  const holder=model.clone(); fitLivery(holder,{...h,id,rank},ship);
  const kit=mounted(holder);
  holder.updateMatrixWorld(true); model.updateMatrixWorld(true);
  for(const s of [-1,1]) {
    const up=new T.Vector3(s*Math.sin(.24),Math.cos(.24),0), tangent=new T.Vector3(s*up.y,-Math.sin(.24),0);
    // Count the visible enamel bands, not generated table names or vertex counts.
    // Use a narrow inboard-to-outboard transect on both halves of each plate.
    for (const z of [-.026,.026]) {
      let bands=0, on=false;
      for(let mm=-18;mm<=138;mm+=2) {
        const origin=new T.Vector3(s*.238,1.321,-.003+z).addScaledVector(tangent,mm*.001).addScaledVector(up,.16);
        const hit=new T.Raycaster(origin,up.clone().negate(),0,.046).intersectObject(kit)[0];
        const enamel=!!hit && [8,9].includes(Math.floor(hit.uv.x*32));
        if(enamel && !on) bands++;
        on=enamel;
      }
      assert.equal(bands,rank+1,`rank ${rank}, hand ${id}, shoulder ${s}, z ${z}`);
    }
    for(const x of [-.020,0,.020]) for(const z of [-.025,0,.025]) {
      const seat=new T.Vector3(s*.238,1.321,-.003+z).addScaledVector(tangent,x);
      const ray=new T.Raycaster(seat.clone().addScaledVector(up,.16),up.clone().negate(),0,.16);
      const crown=.16-ray.intersectObject(model)[0]?.distance;
      const roof=.16-ray.intersectObject(kit)[0]?.distance;
      const foot=new T.Raycaster(seat,up,0,.16).intersectObject(kit)[0]?.distance;
      assert.ok(Math.abs(crown-.105)<.0001,'real shoulder socket');
      assert.ok(foot<crown && Math.abs(foot-.082)<.001,'floating underside');
      assert.ok(roof>crown+.011 && roof<crown+.022,'plate too close/far above suit');
      rays++;
    }
  }
  removeLivery(holder);
}
console.log(`PASS: 1/2/3 visible chevrons on both shoulders; ${rays} socket probes, 82 mm seat / 105 mm real crown / 118+ mm face`);

// The actual motion controller bends the entire actor transform. A fitted node
// must follow it through melee, recoil, walking and a change to the inverted keel.
const fence=new Fencing(), world={people:hands,ships:[ship],frame:0,events:[]};
const anchor=new T.Vector3(.268,1.435,-.003);
root.updateMatrixWorld(true); const bind=node.matrix.clone(), peak=[];
for(let i=0;i<75;i++) {
  world.frame++;
  if(i===10||i===33) world.events.push({id:i,ship:1,who:h.id,victim:1,kind:i===10?'cutlass':'bullet',frame:world.frame});
  if(i===53) for(const p of hands)p.room=7;
  actor.position.x+=.06;
  fence.draw(world,ship,hands[0],people,1/30); root.updateMatrixWorld(true);
  assert.ok(node.matrix.equals(bind));
  const parentAnchor=anchor.clone().applyMatrix4(bind).applyMatrix4(actor.matrixWorld);
  assert.ok(anchor.clone().applyMatrix4(node.matrixWorld).distanceTo(parentAnchor)<1e-6);
  peak.push(parentAnchor.y);
}
assert.ok(Math.max(...peak)>1.3&&Math.min(...peak)<-1.3); fence.reset();
console.log('PASS: 75 Fencing poses, including attack, shot, stride and inverted keel');

const probe=new T.Group(), shapes=new Set(), finishes=new Set();
const samples=managed?.samples ?? [0,1,2].flatMap(rank=>Array.from({length:64},(_,i)=>({rank,id:i-32})));
for(const sample of samples) {
  const {id,rank}=sample;
  fitLivery(probe,{id,rank,ship:1},ship);
  const m=mounted(probe), g=m.geometry;
  meshes.add(g);
  // Compare actual buffers, not object UUIDs. Mirror side is part of the silhouette.
  const identity=[m.scale.x,g.attributes.position.array,g.attributes.uv.array].join('/');
  shapes.add(identity);
  if(managed) {
    assert.equal(sample.side,m.scale.x); assert.equal(sample.house,0);
    const actual=g.attributes.position.array;
    assert.equal(sample.positions.length,actual.length);
    assert.ok(sample.positions.every((v,i)=>Math.abs(v-actual[i])<2e-7));
    assert.deepEqual(sample.uv,[...g.attributes.uv.array]); assert.deepEqual(sample.indices,[...g.index.array]);
  }
}
assert.equal(shapes.size,192,'three ranks with 64 combinations each');
for(let i=0;i<13;i++) {
  fitLivery(probe,{...h,ship:i+1,rebel:i===12},{id:i+1});
  const m=mounted(probe).material; finishes.add(m);
  const swatches=[m.map,m.emissiveMap].map(t=>[...t.image.data]);
  if(managed) assert.deepEqual(swatches,managed.swatches[i]);
}
for (let i=0;i<3000;i++) {
  fitLivery(probe,{id:137*i-10000,ship:i+1,rank:i%3},{id:i+1});
  meshes.add(mounted(probe).geometry); finishes.add(mounted(probe).material);
}
assert.equal(meshes.size,96); assert.equal(finishes.size,13);
const costs=[...meshes].map(stats);
assert.ok(costs.every(c=>c.triangles<=240));
assert.ok(costs.reduce((n,c)=>n+c.bytes,0)<=1400000);
assert.ok(metrics.reduce((n,c)=>n+c.bytes,0)<=160000);
assert.ok([...finishes].every(m=>[m.map,m.emissiveMap].every(t=>
  t.image.data.byteLength===128 && t.colorSpace===T.SRGBColorSpace && t.magFilter===T.NearestFilter && !t.generateMipmaps)));
console.log('PASS:',managed?`${samples.length} Unity/Flight mesh pairs and 13 paired albedo/glow tables;`:'Flight;',
  shapes.size,'distinct handed cuts, triangle range', Math.min(...costs.map(s=>s.triangles)),Math.max(...costs.map(s=>s.triangles)),
  'all indexed geometry bytes',costs.reduce((n,s)=>n+s.bytes,0));
const cleanup=[...meshes,...finishes,...[...finishes].flatMap(m=>[m.map,m.emissiveMap])];
const released=new Set();
for(const asset of cleanup)asset.addEventListener('dispose',()=>{
  assert.ok(!released.has(asset),'duplicate disposal'); released.add(asset);
});
for(const o of people.values())removeLivery(o);
removeLivery(probe); assert.equal(released.size,0);
clearLiveryCache(); clearLiveryCache(); assert.equal(released.size,cleanup.length);
fitLivery(probe,h,ship); assert.notEqual(mounted(probe).geometry,geo); assert.notEqual(mounted(probe).material,mat);
removeLivery(probe); clearLiveryCache();
console.log(`PASS: 3,000 refits; bounded cache, ${released.size} owned assets released once and fresh on next fit`);
