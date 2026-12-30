import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {Scene,Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
import {Slipstream} from '../../Playtest/src/slipstream.js';

const rows=readFileSync(new URL('./obj/trace.jsonl',import.meta.url),'utf8').trim().split(/\r?\n/).map(JSON.parse);
const reflect=p=>new Vector3(-p.x,p.y,p.z);
function ease(t){t=Math.min(1,Math.max(0,t));return t*t*(3-2*t);}
const scene=new Scene(),dust=new Slipstream(scene),mesh=dust.mesh;
const {position,uv,span}=mesh.geometry.attributes;
const raw=position.data.array,designs=new Set(),wire=JSON.stringify(rows),coverage=new Map();
let active=0,n=0,maxOffset=0,maxWidth=0,maxInk=0,minDot=1,withWind=false,against=false;
for(const row of rows){
 const {w,pairs}=row,s=w.ships[0],h=w.people[0];designs.add(s.design);
 if(!coverage.has(s.design))coverage.set(s.design,new Set());
 const ticks=coverage.get(s.design);
 assert.ok(!ticks.has(w.frame),`duplicate snapshot ${s.design} / ${w.frame}`);ticks.add(w.frame);
 dust.reset();dust.draw(w,s,h,0);
 assert.equal(mesh.visible,pairs.length!==0,`visibility ${s.design} / ${w.frame}`);
 if(!mesh.visible)continue;
 active++;assert.equal(position.count,pairs.length/5*2);
 assert.ok(mesh.position.distanceTo(reflect(s.p))<.0001);
 const eye=reflect(row.eye),forward=reflect(row.at).sub(eye).normalize(),wind=reflect(row.wind).normalize();
 const bow=reflect(s.f),right=reflect(s.p).normalize().cross(bow).normalize().negate();
 assert.ok(Math.abs(wind.dot(right)-row.windX)<.00001&&Math.abs(wind.dot(bow)-row.windZ)<.00001);
 withWind||=row.windZ>.5;against||=row.windZ<-.25;
 const pos=i=>new Vector3().fromBufferAttribute(position,i);
 for(let j=0,k=0;j<position.count;j+=2,k+=5){
  const p=pos(j);assert.ok(p.length()<mesh.geometry.boundingSphere.radius);
  maxOffset=Math.max(maxOffset,p.distanceTo(new Vector3(-pairs[k],pairs[k+1],pairs[k+2])));
  const eyeRay=p.add(mesh.position).sub(eye),z=forward.dot(eyeRay);
  const size=Math.max(.5,Math.min(1.65,z/85));
  maxWidth=Math.max(maxWidth,Math.abs(size*span.getX(j+1)-pairs[k+3]));
  const ratio=eyeRay.addScaledVector(forward,-z).length()/Math.max(1,z);
  const a=uv.getY(j),base=Math.floor(a*2)*.5+.125;
  const v=base+(a-base)*ease((z-24)/26)*ease((ratio-.1)/.15);
  maxInk=Math.max(maxInk,Math.abs(v-pairs[k+4]));
  if(j%8===0){
   const d=pos(j+6).sub(pos(j));assert.ok(d.length()>1&&d.length()<2.8);
   minDot=Math.min(minDot,d.normalize().dot(wind));n++;
  }
 }
}
const result={snapshots:rows.length,active,designs:[...designs],ribbons:n,minDot,maxOffset,maxWidth,maxInk,withWind,against};
console.log(JSON.stringify(result,null,2));
assert.deepEqual(designs,new Set([2,5,10,24]));
for(const [design,ticks] of coverage){
 for(let i=0;i<=2700;i+=90)assert.ok(ticks.has(i),`missing snapshot ${design} / ${i}`);
}
for(let i=225;i<=255;i+=3)assert.ok(coverage.get(2).has(i),`missing helm snapshot ${i}`);
assert.ok(active>=80&&active<rows.length&&withWind&&against&&n===active*24);
assert.ok(minDot>.99999&&maxOffset<.002&&maxWidth<.0001&&maxInk<.0001,'Unity / Flight wind or geometry disagreement');
assert.ok(raw===mesh.geometry.attributes.position.data.array&&JSON.stringify(rows)===wire,'no reallocation or mutation');
dust.dispose();
