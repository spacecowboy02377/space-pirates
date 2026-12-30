// Independent fit, ownership and cross-client checks against live Vessels. No renderer.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';
const root=new URL('../../',import.meta.url),dir=new URL(`Evidence/RivenHull/${process.env.RIVEN_RUN}/`,root);
const loader=new GLTFLoader().register(()=>({name:'cpu',loadTexture:async()=>new T.Texture()}));
async function load(path){const b=readFileSync(new URL(path,root));return (await loader.parseAsync(b.buffer.slice(b.byteOffset,b.byteOffset+b.length),'')).scene;}
const V=(...p)=>new T.Vector3(...p),vert=(g,i)=>V().fromBufferAttribute(g.attributes.position,i),origin={x:0,y:0,z:0};
const model=part=>part.getObjectByName(part.name+'_iron'),tri=(g,i)=>[0,1,2].map(k=>vert(g,g.index.getX(i+k)));
const bytes=g=>Object.values(g.attributes).reduce((s,a)=>s+a.array.byteLength,g.index.array.byteLength);
const failures=[],rows=[];
// Cross-check all XYZ, UV and winding against the actual Mesh .* arrays saved by the recorder.
function compare(bytes,groups){
 let j=0,maxMetres=0,maxUV=0,vertices=0,triangles=0,minimumArea=Infinity;
 const read=()=>{j+=4;return bytes.readFloatLE(j-4);},integer=()=>{j+=4;return bytes.readInt32LE(j-4);};
 for(const group of groups){const g=group.geometry;const count=integer(),ni=integer();assert.equal(count,g.attributes.position.count);assert.equal(ni,g.index.count);
  vertices+=count;triangles+=ni/3;
  for(let i=0;i<count;i++){
   const p=vert(g,i),q=V(-read(),read(),read());maxMetres=Math.max(maxMetres,p.distanceTo(q));
   maxUV=Math.max(maxUV,Math.abs(g.attributes.uv.getX(i)-read()),Math.abs(g.attributes.uv.getY(i)-read()));
  }
  for(let i=0;i<ni;i+=6){
   const got=Array.from({length:6},integer),expected=[0,3].map(k=>[0,2,1].map(h=>g.index.getX(i+k+h)).join(':')).sort();
   assert.deepEqual([got.slice(0,3).join(':'),got.slice(3).join(':')].sort(),expected);
   for(const k of [0,3])minimumArea=Math.min(minimumArea,new T.Triangle(...tri(g,i+k)).getArea());
  }
 }
 assert.equal(j,bytes.length);assert(maxMetres<.00004&&maxUV<.00005&&minimumArea>1e-9,JSON.stringify({maxMetres,maxUV,minimumArea}));
 return {vertices,triangles,maxMetres,maxUV,minimumArea};
}
// Reconstruct each true cap perimeter from the pristine donor. Test all insert vertices
// against it, then ensure the 18 independent frame roots per face intersect actual wall triangles.
function mounts(clean,back,g,z,n,shell){
 const width=new Map();let moved=0,peak=0;
 for(let i=0;i<clean.attributes.position.count;i++){
  const a=vert(clean,i),b=vert(back,i);if(Math.abs(a.z-(z-n*.002))>=1e-6)continue;
  if(a.x>0)width.set(a.y,a.x);moved++;assert(Math.abs(z-b.z-n*1.64)<1e-6);
 }
 const profile=[...width].sort(([a],[b])=>a-b),points=[],indices=[];
 for(let i=0;i<g.attributes.position.count;i++){
  const p=vert(g,i);if(Math.sign(p.z)!==Math.sign(z))continue;
  const depth=n*(z-p.z);assert(depth>=-2e-6&&depth<=1.640002);
  assert(p.y>=profile[0][0]-1e-5&&p.y<=profile.at(-1)[0]+1e-5);
  const j=Math.max(1,profile.findIndex(([y])=>y>=p.y-1e-6));
  const [l,x]=profile[j-1],[h,u]=profile[j];peak=Math.max(peak,Math.abs(p.x)-(x+(u-x)*(p.y-l)/(h-l)));
  points.push(p);indices.push(i);
 }
 assert(peak<2e-5,`rim escaped by ${peak}`);
 // Shipyard's side-panel U coordinate is the longitudinal station * .18;
 // select those faces only, not proud rubbing strakes, cannon or the cap.
 const skin=[];
 for(const g of [clean,shell])for(let j=0;j<g.index.count;j+=3){
  const id=[0,1,2].map(k=>g.index.getX(j+k));
  if(!id.every(i=>Math.abs(g.attributes.position.getZ(i)*.18-g.attributes.uv.getX(i))<1e-5))continue;
  const abc=tri(g,j);if(abc.some(p=>Math.abs(p.z-z)<1.7))skin.push(abc);
 }
 let outer=0,tested=0;const cross=V(),ray=new T.Ray(V(),V(1,0,0));
 for(const p of points){
  if(Math.abs(z-n*.002-p.z)<1e-6)continue; // exact donor perimeter checked against profile
  ray.origin.set(0,p.y,p.z);let bound=0;
  for(const [a,b,c] of skin)if(ray.intersectTriangle(a,b,c,false,cross))bound=Math.max(bound,cross.x);
  assert(bound>0,`no actual side panel at ${p.toArray()}`);tested++;outer=Math.max(outer,Math.abs(p.x)-bound);
 }
 assert(outer<.00002,`protruding through side by ${outer}`);
 // Strip layout: four quads per rim span, then equal-stride beams. Count spans
 // from exact plane pairs rather than relying on a fixed number or design width.
 const spans=points.filter(p=>Math.abs(p.z-(z-n*.002))<1e-6).length/2,first=spans*16,step=(points.length-first)/22;
 assert(spans>=32,'Keep the original recessed cap boundary');
 assert(Number.isInteger(step)&&step%4===0&&step>=24);
 const wall=[];for(let i=0;i<first*1.5;i+=3)wall.push(tri(g,indices[0]*1.5+i));
 let seated=0;const missed=[];
 for(const k of [...Array(16).keys(),16,19]){
  const start=first+k*step;let glued=false;
  for(let i=start*1.5;i<(start+step)*1.5&&!glued;i+=3){
   const p=tri(g,indices[0]*1.5+i);
   for(let h=0;h<3&&!glued;h++){
    const a=p[h],b=p[(h+1)%3],ray=new T.Ray(a,b.clone().sub(a).normalize()),q=V();
    glued=wall.some(([l,m,r])=>ray.intersectTriangle(l,m,r,false,q)&&q.distanceTo(a)<=b.distanceTo(a)+1e-6);
   }
  }
  if(glued)seated++;else missed.push(k);
 }
 if(missed.length)failures.push(`unseated at ${z}, n ${n}: ${missed}`);
 return {z,n,moved,spans,peak,seated,missed,outer,tested};
}
for(const key of ['02','05','10','24']){
 const design=+key,[near,far]=await Promise.all(['Shipyard/Web','ShipLOD/Web'].map(f=>load(`Art/${f}/${key}.glb`)));
 const yard={hasLOD:()=>true,clone:n=>(n===key?near:far).clone(true)},scene=new T.Scene();
 const s={id:2,design,mode:0,docked:false,wreck:0,pressure:100,throttle:0,pitch:0,yaw:0,p:{x:15,y:1300,z:22},v:{...origin},f:{...origin,z:1}},world={frame:35,holes:[],events:[],ships:[s]};
 const b=new Vessel(scene,yard,s),parts=()=>b.sections.slice(0,3),clean=parts().map(p=>model(p).geometry),copy=clean.map(g=>g.attributes.position.array.slice());
 const twin=near.clone(true),groups=()=>parts().map(p=>p.getObjectByName('Riven')).filter(Boolean);
 let allocations=0,releases=0,err=0;const bags=new Map();for(const g of clean)g.addEventListener('dispose',()=>assert.fail('shared geometry destroyed'));
 function draw(count,range=40,hidden=false){
  const snapshot=JSON.stringify(world);b.snap(s);b.frame(world,0,hidden,false,false,range);assert.equal(snapshot,JSON.stringify(world));
  const active=groups();assert.equal(active.length,count);scene.updateMatrixWorld(true);
  if(!count){assert.equal(allocations,releases,'retired assets');return;}
  assert.equal(new Set(active.map(o=>o.material)).size,1);
  for(const [i,o] of active.entries()){
   assert.equal(o.parent,parts()[i]);assert(o.matrix.equals(new T.Matrix4()));assert.equal(o.castShadow,false);
   const m=new T.Matrix4();for(let a=o.parent;a;a=a.parent)m.premultiply(new T.Matrix4().compose(a.position,a.quaternion,a.scale));
   for(let j=0;j<o.geometry.attributes.position.count;j+=5)err=Math.max(err,vert(o.geometry,j).applyMatrix4(m).distanceTo(vert(o.geometry,j).applyMatrix4(o.matrixWorld)));
   for(const asset of [o.geometry,o.material,o.material.map,model(o.parent).geometry]){
    if(!bags.has(asset)){bags.set(asset,0);allocations++;asset.addEventListener('dispose',()=>{bags.set(asset,bags.get(asset)+1);releases++;});}
    assert.equal(bags.get(asset),0,'used after disposal');
   }
  }
  assert.equal(allocations-releases,8);
 }
 draw(0);s.mode=4;s.wreck=24;draw(0);s.mode=3;s.wreck=30;draw(0);s.wreck=23;draw(3);
 const parity=compare(readFileSync(new URL(`trial-skin-${design}.bin`,dir)),groups()),inserts=groups().reduce((a,o)=>a+bytes(o.geometry),0),fits=[];
 let ironBytes=0,positionBytes=0,privateBytes=0;
 for(const [i,part] of parts().entries()){
  const a=clean[i],b=model(part).geometry;assert.notEqual(a,b);
  ironBytes+=bytes(a);positionBytes+=a.attributes.position.array.byteLength;privateBytes+=b.index===a.index?0:b.index.array.byteLength;
  for(const [name,attr] of Object.entries(b.attributes))if(attr!==a.attributes[name])privateBytes+=attr.array.byteLength;
  assert.deepEqual(a.index.array,b.index.array);
  const faces=[[[7,-1]],[[7,1],[-7,-1]],[[-7,1]]][i];
  for(const [z,n] of faces)fits.push(mounts(a,b,groups()[i].geometry,z,n,part.getObjectByName(part.name+'_shell').geometry));
  for(let j=0;j<a.attributes.position.count;j++){
   const p=vert(a,j);if(!faces.some(([z,n])=>Math.abs(p.z-(z-n*.002))<1e-6))assert(p.equals(vert(b,j)));
  }
 }
 if(privateBytes!==positionBytes)failures.push(`${key}: duplicated ${privateBytes-positionBytes} B of immutable iron attributes`);
 draw(3,290);assert.equal(allocations,8,'churn');draw(0,291);assert(b.distant);draw(0,226);draw(3,225);assert(!b.distant);
 draw(0,24,true);draw(3);s.wreck=0;draw(0);s.wreck=14;draw(3);s.mode=0;draw(0);s.mode=3;draw(3);b.dispose();
 assert.equal(releases,allocations);assert([...bags.values()].every(x=>x===1));assert(err<1e-8);
 for(const [i,name] of ['Bow','Hull','Stern'].entries()){
  assert.equal(model(twin.getObjectByName(name)).geometry,clean[i]);assert.deepEqual(clean[i].attributes.position.array,copy[i]);
 }
 rows.push({design,parity,inserts,ironBytes,positionBytes,privateBytes,err,allocations,releases,fits});
}
writeFileSync(new URL('registration.json',dir),JSON.stringify(rows,null,2)+'\n');
for(const a of rows)console.log(a.design,a.parity,'seated',a.fits.map(o=>o.seated),'bytes',a.inserts+a.privateBytes,'released',a.releases);
assert.deepEqual(failures,[],'No free-floating braces or redundant static buffers');