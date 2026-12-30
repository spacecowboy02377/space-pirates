// From the project root: node Tests/StallSigns/check.mjs
import assert from 'node:assert/strict';
import {readFileSync,existsSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
const root=new URL('../../',import.meta.url);
const read=p=>readFileSync(new URL(p,root));
const bytes=read('Art/Harbor/Web/Market.glb');
const model=(await new GLTFLoader().parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'')).scene;
const market=new T.Group(); model.scale.x=-1; market.add(model);
const source=new URL('Playtest/src/stall-signs.js',root);
assert.ok(existsSync(source),'Missing Flight attachment');
const {attachStallSigns:attach}=await import(source);
const kit=attach(market);
const added=market.children.filter(node=>node!==model);
assert.equal(added.length,1,'expected one static sign assembly on the actual Market');
market.updateMatrixWorld();
const signs=added[0];
const geo=signs.geometry,{position,color,normal}=geo.attributes;
assert.equal(geo.groups.length,3);assert.ok(position.count/3<3100);
assert.ok(!signs.castShadow && !signs.receiveShadow);
assert.ok(position.array.every(Number.isFinite));
for(let i=0;i<normal.count;i++)assert.ok(Math.abs(new T.Vector3().fromBufferAttribute(normal,i).lengthSq()-1)<.0001,'degenerate face');

// Harbor.Create reads the same geometry as the GLB, in the same unreflected metres.
const hbr=read('Unity/Assets/Resources/Harbor/Market.bytes');
assert.equal(hbr.subarray(0,4).toString(),'HBR1');
let cursor=8,parts=0;
const old=[];
model.traverse(node=>{
  if(!node.isMesh)return;
  const n=hbr.readInt32LE(cursor+36),k=hbr.readInt32LE(cursor+40);
  cursor+=44;parts++;
  const p=node.geometry.attributes.position,idx=node.geometry.index;
  assert.equal(p.count,n);assert.equal(idx.count,k);
  for(let j=0;j<n;j++,cursor+=32){
    assert.equal(p.getX(j),hbr.readFloatLE(cursor));assert.equal(p.getY(j),hbr.readFloatLE(cursor+4));assert.equal(p.getZ(j),hbr.readFloatLE(cursor+8));
  }
  for(let j=0;j<k;j++,cursor+=2)assert.equal(idx.getX(j),hbr.readUInt16LE(cursor));
  for(let j=0;j<k;j+=3){
    const tri=new T.Triangle().setFromAttributeAndIndices(p,idx.getX(j),idx.getX(j+1),idx.getX(j+2));
    old.push(tri);
  }
});
assert.equal(cursor,hbr.length);assert.equal(parts,hbr.readInt32LE(4));

// Check individual facets, not bounding boxes of a whole stall (which include
// the intentional mounting recess). Floor paint is covered by the approach keys.
const boxes=Array.from({length:9},()=>new T.Box3()),facets=boxes.map(()=>[]);
for(let i=0;i<position.count;i+=3){
  const face=new T.Triangle().setFromAttributeAndIndices(position,i,i+1,i+2);
  const id=Math.round(face.a.x/7)+1,zone=face.a.y<.1?0:face.a.y<2?1:2;
  const box=new T.Box3().setFromPoints([face.a,face.b,face.c]);
  facets[id*3+zone].push(box);boxes[id*3+zone].union(box);
}
for(const [i,box] of boxes.entries()){
  assert.ok(!box.isEmpty());
  if(i%3===0){assert.ok(box.max.y<.05 && box.min.z>2 && box.max.z<5.17 && box.max.x-box.min.x<3.7);continue;}
  if(i%3===1)assert.ok(box.min.z>5.176,'readout extends past the old counter');
  else assert.ok(box.min.y>3,'crest intrudes on the walk lane');
  const hits=old.filter(t=>box.intersectsTriangle(t)&&facets[i].some(b=>b.intersectsTriangle(t)));
  assert.equal(hits.length,0,`stall ${Math.floor(i/3)} zone ${i%3} cuts ${hits.length} existing triangles`);
}
console.log(`Real GLB / HBR1: ${old.length} identical triangles, clear mounting envelopes.`);
if(process.argv[2]){
  const capture=readFileSync(process.argv[2]);
  let offset=0,v=0;
  for(let j=0;j<5;j++){
    const count=capture.readInt32LE(offset);offset+=4;
    assert.ok(count>0&&count%3===0);
    for(let n=0;n<count;n++,v++){
      if(j<2)assert.equal(geo.groups[j].count,count);
      else assert.ok(Math.abs(position.getX(v)-(j-3)*7)<1.8&&Math.max(color.getX(v),color.getY(v),color.getZ(v))>1,'mixed lamp groups');
      for(let k=0;k<3;k++,offset+=4)assert.ok(Math.abs(capture.readFloatLE(offset)-position.array[v*3+k])<.000002,'mesh mismatch');
    }
  }
  assert.equal(offset,capture.length);assert.equal(v,position.count);
  console.log(`${v/3} matching triangles; 5 HDRP submeshes, 3 Flight draw groups.`);
}
for(const [index,trade] of ['Shipwright','Armourer','Factor'].entries()){
  const x=7-index*7;
  // The entrance HUD sits above this band. The floor lettering, not the top
  // edge of a hanging badge, must survive both steep 720p walk projections.
  for(const [height,back,up,ahead,fov] of [[9.5,-6.1,1,1.15,56],[9.9,-5.9,1.1,1.1,58]]){
    const camera=new T.PerspectiveCamera(fov,16/9,.14,12000);
    camera.position.set(0,height,back);camera.lookAt(0,up,ahead);camera.updateMatrixWorld();
    const screen=new T.Box3();
    for(let n=geo.groups[2].start;n<position.count;n++){
      const p=new T.Vector3().fromBufferAttribute(position,n).applyMatrix4(signs.matrixWorld);
      if(Math.abs(p.x-x)>1.5 || p.y>.05 || p.z>3.23)continue;
      screen.expandByPoint(p.project(camera));
    }
    assert.ok(screen.min.x>-.95 && screen.max.x<.95 && screen.min.y>-.1 && screen.max.y<.25,`${trade} floor name out of frame`);
    assert.ok((screen.max.y-screen.min.y)*360>=19,`${trade} floor name too small at ${fov} degrees`);
  }
  for(const [part,y,z] of [['crest',[3.99,4.162,4.27][index],4.68],['terminal',.04,2.9],['counter',.517,5.19]]){
    for(const [eyeHeight,back] of [[9.5,-6.1],[9.9,-5.9]])for(const walk of [0,2,5]){
      const eye=new T.Vector3(walk?x:0,eyeHeight,back+walk);
      const ray=new T.Raycaster(eye,new T.Vector3(x,y,z).sub(eye).normalize());
      assert.ok(ray.intersectObject(market)[0]?.object===signs,`${trade} ${part} blocked at z=${walk}`);
    }
  }
}
console.log('All three crests, counter terminals and approach lights visible from both walk rigs.');
const freed=new Set(),resources=[signs.geometry,...signs.material];
for(const o of resources)o.addEventListener('dispose',()=>{assert.ok(!freed.has(o),'duplicate release');freed.add(o);});
assert.equal(attach(market),kit,'one reusable attachment per model');
kit.dispose();kit.dispose();
assert.equal(freed.size,resources.length);assert.ok(market.children.length===1&&model.parent===market);
const next=attach(market);kit.dispose();assert.equal(market.children.length,2);next.dispose();
// A stage can attach to either the unreflected root or its already mirrored GLB.
const onModel=attach(model);market.updateMatrixWorld();
assert.ok(model.children.at(-1).matrixWorld.determinant()<0,'Market was reflected twice');
onModel.dispose();
