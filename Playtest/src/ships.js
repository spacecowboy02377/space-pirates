import * as T from 'three';
import {pointOnCloth} from './cloth-hit.js';
import {v,point,part,group,lit,box,orb,tube} from './assets.js';
import {IonWake} from './wakes.js';
import {attachCrest} from './heraldry.js';
import {CanvasWind} from './canvas-wind.js';
import {WreckWitness} from './wreckage.js';
const names=['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail'];
const white=new T.Color(0xfff6d5),ember=new T.Color(0xff732f),cyan=new T.Color(0x65fff3);
function cutShader(s,centers,depth){
 // The sun renders packed depth without the colour chunk or the scorched rim.
 const chunk=depth?'#include <alphatest_fragment>':'#include <color_fragment>';
 s.uniforms.puncture={value:centers};
 // CanvasWind pins the rim. Test in sheet coordinates so pitch and split carry the hole.
 s.vertexShader='varying vec3 hullLocal;\n'+s.vertexShader.replace('#include <project_vertex>',`hullLocal=position;
  #include <project_vertex>`);
 s.fragmentShader='uniform vec4 puncture[8]; varying vec3 hullLocal;\n'+s.fragmentShader.replace(chunk,`${chunk}
    for(int j=0;j<8;j++){
     vec4 h=puncture[j];if(h.w<.01)break;
     float ragged=.12*sin(hullLocal.x*8.5)*cos(hullLocal.y*13.)+.072*sin(hullLocal.z*15.2);
     float d=length(hullLocal-h.xyz)+ragged-h.w;
     if(d<0.)discard;
     ${depth?'':'diffuseColor.rgb=mix(vec3(1.65,.17,.035),diffuseColor.rgb,smoothstep(.02,.23,d));'}
    }`);
}
function perforate(mat,centers){
 const m=mat.clone();m.side=T.FrontSide;
 m.onBeforeCompile=(s,renderer)=>{
  mat.onBeforeCompile.call(m,s,renderer);
  cutShader(s,centers,false);
 };
 m.customProgramCacheKey=()=> 'perforated-cloth-v3';return m;
}
function perforatedDepth(centers){
 const m=new T.MeshDepthMaterial({depthPacking:T.RGBADepthPacking});
 m.onBeforeCompile=s=>cutShader(s,centers,true);
 m.customProgramCacheKey=()=> 'perforated-cloth-depth-v1';return m;
}
class Damage {
 constructor(root,sections){this.root=root;this.banks=sections.slice(5,7);this.mesh=[[],[]];this.rest=[[],[]];this.holes=[[],[]];this.inverse=new T.Matrix4();this.clones=[];this.rev='';this.anchor=new Map();
  this.depth=[];
  try{
   for(let j=0;j<2;j++){
    const cut=this.holes[j];for(let i=0;i<8;i++)cut.push(new T.Vector4(0,0,0,0));
    const shared=new Map(),sheet=m=>{
     if(!shared.has(m)){const copy=perforate(m,cut);shared.set(m,copy);this.clones.push(copy);}
     return shared.get(m);
    };
    this.banks[j]?.traverse(o=>{
     if(!o.isMesh||!o.name.startsWith('Curtain_'))return;
     this.mesh[j].push(o);this.rest[j].push(o.geometry);o.material=Array.isArray(o.material)?o.material.map(sheet):sheet(o.material);
    });
   }
  }catch(error){this.dispose();throw error;}
 }
 update(world,id){
  if(this.clones.length===0)return;
  // Scars need the posed sail pivots and the vessel inverse, not a second
  // walk of every hull mesh, crew member and repair drone before rendering.
  for(const bank of this.banks)bank?.updateWorldMatrix(true,false);
  this.inverse.copy(this.root.matrixWorld).invert();
  const hits=world.holes.filter(q=>q.ship===id&&q.zone>=5);const next=hits.map(b=>b.id).join(',');if(this.rev===next)return;this.rev=next;
  this.anchor.clear();for(const row of this.holes)for(const v of row)v.w=0;const cursor=[0,0];
  for(const b of hits){const i=b.zone-5;if(cursor[i]>=8)continue;let p=pointOnCloth(this.rest[i],b.at);this.anchor.set(b.id,p);this.holes[i][cursor[i]++].set(p.x,p.y,p.z,.86+.044*b.loss);}
  // One pooled depth material per wounded bank. Intact banks use Three's stock path.
  for(let i=0;i<2;i++)if(this.mesh[i].length){
   const depth=cursor[i]?(this.depth[i]??=perforatedDepth(this.holes[i])):undefined;
   for(const mesh of this.mesh[i])mesh.customDepthMaterial=depth;
  }
 }
 dispose(){
  this.clones.forEach(m=>m.dispose());
  this.depth.forEach((m,i)=>{for(const mesh of this.mesh[i])mesh.customDepthMaterial=undefined;m.dispose();});
 }
}
export class Vessel {
 constructor(scene,yard,s,distant=false,witness=new WreckWitness(s)){
  this.id=s.id;this.design=s.design;this.root=group();this.yard=yard;
  this.witness=witness;
  this.hasFar=yard.hasLOD?.(s.design)??false;
  this.next=point(s.p);this.rotation=new T.Quaternion();this.axis=new T.Matrix4();this.snap(s);this.root.position.copy(this.next);this.root.quaternion.copy(this.rotation);
  this.rig(distant&&this.hasFar);scene?.add(this.root);
 }
 rig(distant){
  // Crew, repairs and tracking stay under the interpolated root during a swap.
  const key=String(this.design).padStart(2,'0');
  const hull=this.yard.clone(distant?'lod/'+key:key);
  // Fit off-scene. A failed replacement must not retire the current rig's cuts.
  const sections=names.map(key=>hull.getObjectByName(key));
  const crest=distant?null:attachCrest(hull,this.design),damage=new Damage(this.root,sections);
  try{if(this.wake)this.wake.mount(hull);else this.wake=new IonWake(hull,this.s);}
  catch(error){this.wake?.mount(this.model);damage.dispose();crest?.dispose();throw error;}
  if(this.model)this.unrig();
  this.distant=distant;this.model=hull;this.root.add(hull);
  this.crest=crest;this.sections=sections;this.start=sections.map(t=>t&&[t.position.clone(),t.quaternion.clone()]);
  this.damage=damage;
  this.canvasWind=distant?null:new CanvasWind(this.model,this.damage);
 }
 unrig(){
  this.canvasWind?.dispose();this.damage.dispose();this.crest?.dispose();this.model.removeFromParent();
 }
 snap(s){
  this.s=s;this.next.copy(point(s.p));let up=this.next.clone().normalize(),f=point(s.f).normalize(),right=v().crossVectors(up,f).normalize();
  this.rotation.setFromRotationMatrix(this.axis.makeBasis(right,up,f));this.prev=performance.now();
 }
 frame(w,dt,hidden,overhead,local,range=local?0:Infinity,eye=null){
  const a=this.s,root=this.root,lost=a.mode===3||a.mode===4;
  const center=this.witness.sample(w,a,dt),cloth=lost?this.witness.cuts:w;
  const distance=this.next.distanceTo(root.position),alpha=distance>62?1:1-Math.exp(-dt*(local?26:17));
  const extra=Math.max(0,Math.min(.09,(performance.now()-this.prev)/1000));
  root.position.lerp(this.next.clone().addScaledVector(point(a.v),extra),alpha);root.quaternion.slerp(this.rotation,alpha);
  root.visible=!hidden&&(!lost||a.wreck>0);
  if(!root.visible){
   if(lost&&(this.canvasWind?.panels.length||a.wreck<=0&&this.damage.rev))this.dress(cloth,Infinity,dt);
   return;
  }
  if(this.hasFar){
   const distance=eye?eye.distanceTo(root.position):range;
   const distant=!local&&distance>(this.distant?225:290);
   if(distant!==this.distant)this.rig(distant);
  }
  // Reflect world X once. Only the art moves: keep the navigation root,
  // camera and sockets intact, and cancel any remaining pose interpolation.
  if(center)root.worldToLocal(this.model.position.set(-center.x,center.y,center.z));
  else this.model.position.setScalar(0);
  const split=a.mode===3?Math.min(11,30-a.wreck):0;
  for(let k=0;k<this.sections.length;k++){
   const part=this.sections[k];if(!part)continue;part.visible=!overhead||k<5;
   const [pos,rot]=this.start[k];part.position.copy(pos);part.quaternion.copy(rot);
   if(split>0){part.position.x+=Math.sin(7*k)*split*1.7;part.position.y+=(k>4?2.3:-1)*split;part.position.z+=([3,0,-2,0,-3,3,-2][k])*split;part.rotateX(.012*split*(k+1));part.rotateZ(.19*split*Math.cos(k));}
  }
  this.dress(cloth,overhead?Infinity:range,dt);
  this.wake.draw(a,dt);
 }
 dress(cloth,range,dt){
  if(this.canvasWind)this.canvasWind.update(cloth,this.s,range,dt);
  else this.damage.update(cloth,this.id);
 }
 dispose(){this.wake.dispose();this.unrig();this.root.removeFromParent();}
}
export class Debris {
 constructor(scene,robot){
  this.scene=scene;this.robot=robot;this.scars=new Map();this.tools=[];this.particles=[];this.last=0;this.temp=new T.Object3D();
  this.sparks=new T.InstancedMesh(box,new T.MeshBasicMaterial({color:0xffffff,toneMapped:false}),220);this.sparks.instanceMatrix.setUsage(T.DynamicDrawUsage);this.sparks.frustumCulled=false;this.sparks.count=0;this.sparks.setColorAt(0,white);scene.add(this.sparks);
 }
 scar(){
  const item=group(),burn=part(item,orb,lit(0x100d12,.05),v(),v(1.64,1.27,.28));
  const ring=group(item);for(let n=0;n<9;n++){const a=n*2*Math.PI/9;part(ring,box,lit(0xff632d,2.3),v(.75*Math.cos(a),.61*Math.sin(a),.13),v(.12,.39,.12)).rotation.z=a;}
  const drone=group(item),body=this.robot.clone(true);body.rotation.x=Math.PI/2;drone.add(body);
  const scan=part(drone,box,lit(0x5bfff5,3.2),v(0,0,.13),v(2.38,.032,.04));
  const beacon=part(drone,tube,lit(0x64ffef,2.1),v(0,0,1.19),v(.043,1,.043));beacon.rotation.x=Math.PI/2;
  item.userData={burn,ring,drone,scan,beacon};return item;
 }
 align(pos,boat,zone,id){
  const anchor=boat.damage.anchor.get(id),bank=boat.sections[zone];
  if(anchor&&bank)pos.copy(anchor).applyMatrix4(bank.matrixWorld).applyMatrix4(boat.damage.inverse);
 }
 sync(w,s,h,fleet,cabin){
  const inside=h.room===0,access=new Set();this.tools.length=0;
  for(const b of w.holes){
   const boat=fleet.get(b.ship);if(!boat||inside&&(b.ship!==s.id||!b.open)||h.room===5)continue;
   let item=this.scars.get(b.id);if(!item){item=this.scar();this.scars.set(b.id,item);}
   access.add(b.id);const parent=inside?cabin:boat.root;if(item.parent!==parent)parent.add(item);
   let n=b.zone===3?v(0,-1,0):b.zone===4?v(0,0,-1):v(b.at.x>0?-1:1,0,0);let pos=point(b.at);
   if(inside){pos.x=T.MathUtils.clamp(pos.x,-4.2,4.2);pos.y=b.zone===3?.1:1.21;pos.z=T.MathUtils.clamp(pos.z,-15,15);n.negate();}
   const atDeck=b.ship===s.id&&(h.room===2||h.room===6)&&b.zone!==3,working=!!(b.done||b.worker),sail=b.zone>=5;
   if(atDeck){pos=point(b.outlet);n.set(0,1,0);}
   else if(sail){
    this.align(pos,boat,b.zone,b.id);
    if(working&&!inside)this.tools.push({item,boat,zone:b.zone,id:b.id});
   }
   item.visible=!(sail&&!atDeck&&!working)&&!(b.ship===s.id&&h.room===7&&b.zone!==3);
   item.position.copy(pos);item.quaternion.setFromUnitVectors(v(0,0,1),n);
   const {burn,ring,drone,scan,beacon}=item.userData;
   burn.visible=!atDeck&&!sail&&(b.skin||b.zone===4);ring.visible=(b.open||!b.skin)&&(!sail||atDeck)&&!working;
   drone.visible=working;drone.rotation.z=w.frame*.044;drone.position.z=working?.16+.058*Math.sin(w.frame*.17):0;
   scan.position.y=.84*Math.sin(w.frame*.21);beacon.visible=atDeck&&sail;
  }
  for(const [id,obj] of this.scars)if(!access.has(id)){obj.removeFromParent();this.scars.delete(id);}
  for(let j=0;j<w.events.length;j++){
   const e=w.events[j];
   if(e.id<=this.last)continue;this.last=e.id;if(w.frame-e.frame>14||point(e.at).distanceTo(point(s.p))>550)continue;
   if(e.victim&&(e.kind==='cutlass'||e.kind==='bullet'))continue;
   const blast=e.kind==='explosion',cool=e.kind==='seal';
   // Salvos owns launches. Pair only the wound immediately before its gunner receipt.
   if(!blast&&!cool&&e.kind!=='cutlass'){
    if(e.kind!=='breach'&&e.kind!=='impact'&&e.kind!=='tear')continue;
    const next=w.events[j+1];
    if(!e.who&&next?.kind==='impact'&&next.who&&next.frame===e.frame&&next.ship!==e.ship)continue;
   }
   const count=blast?98:cool?36:18;
   for(let i=0;i<count;i++){
    const speed=v(Math.sin(i*3.3),Math.cos(i*2.2),Math.sin(i*.7)).multiplyScalar((blast?26:10)*(.35+Math.random()));
    this.particles.push({p:point(e.at),velocity:speed,life:(blast?2.2:.52)*(.65+Math.random()),k:blast?1.6:.6,tint:cool?cyan:i%4?ember:white});
   }
  }
 }
 draw(dt){
  // Snapshot precedes Vessel.frame. Follow the new tier's posed cut on the
  // very first draw (even a held packet); never replay the event stream.
  for(const {item,boat,zone,id} of this.tools)this.align(item.position,boat,zone,id);
  const dummy=this.temp;this.particles=this.particles.filter(p=>(p.life-=dt)>0).slice(-220);let n=0;
  for(const a of this.particles){a.p.addScaledVector(a.velocity,dt);dummy.position.copy(a.p);dummy.quaternion.setFromUnitVectors(v(0,0,1),a.velocity.clone().normalize());dummy.scale.set(.21,.21,1.2).multiplyScalar(a.k*Math.min(1,a.life));dummy.updateMatrix();this.sparks.setMatrixAt(n,dummy.matrix);this.sparks.setColorAt(n++,a.tint);}
  this.sparks.count=n;this.sparks.instanceMatrix.needsUpdate=true;this.sparks.instanceColor.needsUpdate=true;
 }
 reset(){this.last=0;this.tools.length=0;this.particles=[];this.sparks.count=0;for(const item of this.scars.values())item.removeFromParent();this.scars.clear();}
}
