// Actual runtime hierarchy + independent fitted GLB, with only texture decode replaced in Node.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Wreckage} from '../../Playtest/src/wreckage.js';
import {BreachFX} from '../../Playtest/src/breach-fx.js';
const root=new URL('../../',import.meta.url),dir=new URL(`Evidence/RivenHull/${process.env.RIVEN_RUN}/`,root);
const branch=process.env.RIVEN_BRANCH,read=p=>readFileSync(new URL(p,root));
const hits=JSON.parse(readFileSync(new URL('hits.json',dir)));
const loader=new GLTFLoader().register(()=>({name:'cpu',loadTexture:async()=>new T.Texture()}));
async function load(path){const b=read(path);return (await loader.parseAsync(b.buffer.slice(b.byteOffset,b.byteOffset+b.length),'')).scene;}
const V=(...p)=>new T.Vector3(...p),xyz=(x=0,y=0,z=0)=>({x,y,z});
const vtx=(g,i)=>V().fromBufferAttribute(g.attributes.position,i),flat=(g,z)=>{
 const t=g.index.array;let a=0,n=0;const pts=new Set();
 for(let i=0;i<t.length;i+=3){const j=t[i];if(Math.abs(g.attributes.position.getZ(j)-z)>1e-6)continue;
  const tri=[j,t[i+1],t[i+2]].map(k=>vtx(g,k));if(!tri.every(p=>Math.abs(p.z-z)<1e-6))continue;
  n++;a+=new T.Triangle(...tri).getArea();for(const p of tri)pts.add([p.x,p.y].join(','));}
 return {triangles:n,m2:a,points:pts.size};
};
const where=[[0,7,-1],[1,7,1],[1,-7,-1],[2,-7,1]], iron=p=>p.getObjectByName(p.name+'_iron');
const compose=o=>{const a=new T.Matrix4().compose(o.position,o.quaternion,o.scale);return o.parent?compose(o.parent).multiply(a):a;};
function shot(part,x,y,z,sign){
 const m=compose(part),origin=V(x,y,z+sign*.08).applyMatrix4(m),dir=V(0,0,-sign).transformDirection(m);
 return new T.Raycaster(origin,dir,0,3).intersectObject(part,true)[0]?.distance-.08;
}
const cases=[],fail=[];
for(const key of ['02','05','10','24']){
 const design=+key,[near,far,fit]=await Promise.all(['Shipyard/Web','ShipLOD/Web','FittedFleet/Near'].map(f=>load(`Art/${f}/${key}.glb`)));
 const yard={hasLOD:()=>true,clone:n=>(n===key?near:far).clone(true)};
 const scene=new T.Scene(),s={id:41,design,mode:0,docked:false,wreck:0,pressure:100,throttle:0,pitch:0,yaw:0,p:xyz(0,1250,0),v:xyz(),f:xyz(0,0,1)};
 const w={frame:120,holes:[],events:[],ships:[s]},h={room:1},wr=new Wreckage(scene);
 const b=new Vessel(scene,yard,s,false,wr.witness(s)),fx=new Debris(scene,new T.Group()),vent=new BreachFX(scene),fleet=new Map([[s.id,b]]);
 vent.bind(fx.scars,new T.Group());
 const draw=(range=40,hidden=false)=>{const before=JSON.stringify(w);b.snap(s);fx.sync(w,s,h,fleet,null);b.frame(w,0,hidden,false,false,range);fx.draw(0);wr.draw(w,s,h,0);vent.draw(w,s,h,0);assert.equal(JSON.stringify(w),before);scene.updateMatrixWorld(true);};
 draw();const panels=b.sections.slice(0,3),after=panels.map(p=>iron(p).geometry);
 const caps=where.map(([k,z,n])=>{
  const group=panels[k],f=iron(fit.getObjectByName(group.name));
  assert.deepEqual(after[k].attributes.position.array,f.geometry.attributes.position.array);assert.deepEqual(after[k].index.array,f.geometry.index.array);
  const cap=flat(after[k],z-.002*n);assert(cap.m2>30&&cap.triangles>=28);return {parent:group.name,z,n,...cap};
 });
 const hit=hits[design],p=xyz(...hit.at),outlet=xyz(...hit.outlet),contact={id:812,ship:s.id,skin:true,open:true,zone:1,at:p,outlet,loss:hit.loss};
 const shell=panels[1].children.filter(o=>o.isMesh),refs=shell.map(o=>[o.geometry,o.material,o.geometry.attributes.position.version,o.geometry.index.version]);
 const ray=()=>{const m=compose(panels[1]),r=new T.Raycaster(V(12,p.y,p.z).applyMatrix4(m),V(-1,0,0).transformDirection(m));return r.intersectObjects(shell,false).map(x=>[x.object.name,12-x.distance]);};
 const intact=ray();assert(intact.length>0);w.holes=[contact];draw();assert.deepEqual(ray(),intact);assert(fx.scars.get(812).userData.ring.visible&&vent.count>0);
 const beforeRing=vent.count/4;contact.open=false;contact.inside=true;draw();assert.deepEqual(ray(),intact);assert(!fx.scars.get(812).userData.ring.visible&&vent.count>0);
 shell.forEach((o,i)=>assert.deepEqual([o.geometry===refs[i][0],o.material===refs[i][1],o.geometry.attributes.position.version,o.geometry.index.version],[true,true,...refs[i].slice(2)]));
 const live={sourceIndex:hit.index,at:hit.at,front: intact[0],offsetToFirstSkin:-p.x-intact[0][1],openVent:beforeRing,sealedFault:vent.count/4};
 w.holes=[];w.frame++;s.mode=3;s.wreck=30;w.events=[{kind:'explosion',ship:s.id,frame:w.frame,id:91,at:s.p}];draw();
 assert.equal(wr.count>0,true);s.wreck=23;w.frame+=210;draw();assert.equal(wr.count,0);assert.equal(fx.scars.size,0);
 const pivots=b.sections.map(o=>o.position.toArray());assert(new Set(pivots.map(p=>p.join(','))).size===7);
 for(const [i,[k,z,n]] of where.entries()){
  const d=[];for(let y=-1.98;y<.91;y+=.29)for(let x=-2.449;x<2.53;x+=.31)d.push(shot(panels[k],x,y,z,n));
  const finite=d.filter(Number.isFinite),deep=d.filter(t=>t>.85).length;
  const ribs=panels[k].getObjectByName('Riven');let exposed=0;
  if(ribs){
   const g=ribs.geometry;
   for(let j=0;j<g.attributes.position.count;j++){
    const p=vtx(g,j),depth=n*(z-p.z);
    if(Math.abs(p.x)<1.8&&Math.abs(p.y+1)<1.4&&depth>.18&&depth<1.35)exposed++;
   }
   const intercepts=finite.filter(x=>x>.18&&x<1.35).length;
   if(exposed<24||intercepts<18)fail.push(`${key}: no exposed ribs in the cavity: ${exposed} interior vertices and ${intercepts} intercepted rays`);
  }
  Object.assign(caps[i],{samples:d.length,blocked:finite.length,deep,exposed,min:Math.min(...finite),max:Math.max(...finite)});
  if(deep<d.length*.25||finite.length!==d.length)fail.push(`${key} ${caps[i].parent} z=${z}: ${deep}/${d.length} rays recessed >0.85 m, ${finite.length} backed`);
 }
 cases.push({design,live,caps,pivots});b.dispose();fx.reset();vent.reset();wr.dispose();
}
writeFileSync(new URL(branch+'-survey.json',dir),JSON.stringify(cases,null,2)+'\n');
console.log(cases.map(o=>[o.design,o.live.front,o.caps.map(c=>[c.triangles,c.deep]) ]));
assert.deepEqual(fail,[],'A split should reveal a real cavity at every joint, not the original flush lid');
console.log('PASS all 16 faces are recessed, optically backed, attached to the actual fitted roots');
