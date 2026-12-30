// No server or asset imports: exercise the scene contract against real Three geometry.
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Grapnels} from '../../Playtest/src/grapnels.js';
const ship=(id,x,mode,design)=>({id,p:{x,y:1250,z:0},f:{x:0,y:0,z:1},mode,design,leader:0,protection:0,docked:false});
const a=ship(37,0,0,2),b=ship(71,40,1,24);
const raider={id:26,ship:37,hp:100,room:1,aboard:0},guard={id:78,ship:71,hp:200,room:1,aboard:0};
const w={frame:3,ships:[b,a],people:[guard,raider]};
const scene=new T.Scene(),fx=new Grapnels(scene);
const draw=(s=b,h=guard,dt=1/60)=>{
 const state=JSON.stringify(w);fx.draw(w,s,h,dt);assert.equal(JSON.stringify(w),state,'presentation mutated World');
 const meshes=[];scene.traverse(o=>{
  if(!o.isMesh)return;
  if(!o.visible)assert.equal(o.geometry.drawRange.count,0,'released crossing retains drawable cables');
  else if(o.geometry.drawRange.count)meshes.push(o);
 });return meshes;
};
assert.equal(draw().length,0,'a disabled enemy alone is not a boarding');
raider.aboard=b.id;raider.room=6;
const [mesh]=draw();assert(mesh,'defender sees the crossing');
assert.equal(draw(b,raider).length,1,'one batch from the occupied deck');
assert(mesh.material.depthTest,'hulls occlude the lines');
const tint=mesh.geometry.attributes.color.array.slice(0,3*mesh.geometry.drawRange.count);
assert(tint.every(v=>Number.isFinite(v)&&v>=0&&v<3),'finite restrained HDR');
const gold=tint.filter((r,i)=>i%3===0&&r>.09&&r<1.35&&tint[i+2]<r*.3);
assert(gold.length&&Math.max(...gold)>Math.min(...gold)*2,'brass catches directional light');
const points=mesh.geometry.attributes.position.array.slice(0,3*mesh.geometry.drawRange.count);
assert(points.length&&points.every(Number.isFinite));
const xs=points.filter((_,i)=>i%3===0);
assert(Math.min(...xs)>-37&&Math.max(...xs)<-3&&Math.max(...xs)-Math.min(...xs)>27,'opposing gunwales, world X reflected exactly once');
raider.aboard=0;raider.room=1;assert.equal(draw().length,0,'last hand home releases immediately');
fx.reset();assert.equal(scene.children.length,0);
console.log('Activation, opposing rails, depth, read-only World and immediate release OK');

// Locate the traveling amber needle in the live vertex stream, not an animation timer.
function pulse(m,lane){
 const {position,color}=m.geometry.attributes;const xs=[];
 for(let i=0;i<m.geometry.drawRange.count;i++)if((position.getZ(i)>4)===lane&&color.getX(i)>1.35&&color.getZ(i)<.5)xs.push(-position.getX(i));
 return xs.length?xs.reduce((a,b)=>a+b)/xs.length:null;
}
raider.aboard=b.id;raider.room=6;
const tracks=[[],[]];
for(let i=0;i<45;i++){
 const [next]=draw(b,guard,1/30);
 tracks.forEach((track,lane)=>{const peak=pulse(next,!!lane);if(peak!==null)track.push(peak);});
}
for(const track of tracks){
 assert(track.length>10&&track.length<34,'short visible pulse with a quiet interval');
 assert(track[0]<10&&track.at(-1)>30&&track.every((x,i)=>!i||x>track[i-1]),'pulse travels from assailant to prize');
}
console.log('Directed pulse: '+tracks.map(t=>t.length).join(' / ')+' samples on the two cables');

for(const room of [0,3,4,5,7]){guard.room=room;assert(!draw().length,'unsuitable room '+room);}
guard.room=2;assert.equal(draw().length,1,'weather deck');guard.room=1;
for(const [obj,key,value] of [[a,'mode',1],[a,'docked',true],[b,'mode',0],[b,'mode',3],[b,'mode',4],[b,'mode',5],
 [b,'leader',37],[b,'docked',true],[b,'protection',1],[raider,'hp',0],[raider,'exiled',true],[raider,'aboard',80],
 [b.p,'x',64],[b.p,'x',0],[guard,'hp',0]]){
 const old=obj[key];obj[key]=value;
 assert.equal(draw().length,0,`${key}=${value} should release`);obj[key]=old;assert.equal(draw().length,1);
}
const other=ship(89,29,0,10);w.ships.push(other);
assert(!draw(other,{id:1,ship:89,hp:100,room:1,aboard:0}).length,'only the engaged ships');
const copy={...raider,id:46,room:0};w.people.push(copy);
assert.equal(draw().length,1);raider.aboard=0;assert.equal(draw().length,1,'a surviving invader below decks still occupies the hull');
copy.aboard=0;assert(!draw().length);raider.aboard=b.id;
const roots=new Map([[a.id,new T.Group()],[b.id,new T.Group()]]);
roots.get(a.id).position.set(2,1249,6);roots.get(b.id).position.set(-38,1249,6);
fx.resolve=id=>roots.get(id);
const [posed]=draw();assert(posed);const pos=posed.geometry.attributes.position;
assert(Math.min(...pos.array.slice(0,posed.geometry.drawRange.count*3).filter((v,i)=>i%3===2))>4,'follow interpolated craft roots');
roots.get(a.id).visible=false;assert(!draw().length);roots.delete(b.id);roots.get(a.id).visible=true;assert(!draw().length);
fx.resolve=null;
for(let i=0;i<300;i++){raider.aboard=0;assert(!draw().length);raider.aboard=b.id;assert.equal(draw()[0],posed);}
assert.equal(scene.children.length,1,'no scene growth on re-boarding');
let disposed=0;for(const o of [posed.geometry,posed.material])o.addEventListener('dispose',()=>disposed++);
fx.reset();fx.reset();assert.equal(disposed,2);assert.equal(scene.children.length,0);
console.log('Perspective, invalidation, multiple hands, root following, 300 cycles and disposal OK');
