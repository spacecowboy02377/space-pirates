// Real Flight assets, interpolated craft, weather deck and ACES resolve. No host.
import * as T from 'three';
import {Shipyard,v} from '../../Playtest/src/assets.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Optics} from '../../Playtest/src/optics.js';
import {Grapnels} from '../../Playtest/src/grapnels.js';
const canvas=document.querySelector('canvas');
const r=new T.WebGLRenderer({canvas,antialias:true,alpha:false}),gl=r.getContext();
const scene=new T.Scene(),camera=new T.PerspectiveCamera(51,16/9,.14,12000);
r.setSize(1440,810);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
r.outputColorSpace=T.SRGBColorSpace;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const post=new Optics(r),yard=new Shipyard(r),fleet=new Map(),fx=new Grapnels(scene);
fx.resolve=id=>fleet.get(id)?.root;
window.ready=yard.load(()=>{}).then(()=>{
 const sky=new Orrery(scene,yard),deck=yard.interior('deck'),captain=yard.clone('Captain');
 scene.add(deck);deck.add(captain);captain.rotation.y=Math.PI;
 let key;
 function prepare(row,walking=false){
  const w=row.world,[a,b]=w.ships;
  if(key!==row.key){
   for(const boat of fleet.values())boat.dispose();fleet.clear();fx.reset();
   for(const s of w.ships)fleet.set(s.id,new Vessel(scene,yard,s));key=row.key;
  }
  for(const s of w.ships){const boat=fleet.get(s.id);boat.snap(s);boat.frame(w,1,false,walking&&s===b,s===b);}
  const root=fleet.get(b.id).root,hand=w.people.find(p=>p.id===(walking?17:68));
  deck.visible=walking;deck.position.copy(root.position);deck.quaternion.copy(root.quaternion);
  captain.position.set(-hand.x,2.1,hand.z);
  fx.draw(w,b,hand,1/30);return {a,b,root};
 }
 window.parity=seq=>{
  let maxError=0,rods=0,snapshots=0;
  for(const row of seq){
   if(row.ticks===0)fx.reset();prepare(row);snapshots++;
   const g=fx.batch?.mesh.visible?fx.batch.mesh.geometry:null;
   if((g?.drawRange.count??0)!==row.line.length*24)throw Error('geometry mismatch at '+row.key+':'+row.ticks);
   row.line.forEach((want,k)=>{
    const pos=g.attributes.position;
    for(const [j,offset] of [[0,0],[3,5]]){
     const i=k*24+offset,pt=v().fromBufferAttribute(pos,i).lerp(v().fromBufferAttribute(pos,i+12),.5);
     maxError=Math.max(maxError,pt.distanceTo(v(-want[j],want[j+1],want[j+2])));
    }
    rods++;
   });
  }
  fx.reset();return {rods,maxError,snapshots};
 };
 function setup(row,view,quality){
  const [a,b]=row.world.ships,root=fleet.get(b.id).root;
  const center=root.position.clone().lerp(fleet.get(a.id).root.position,.5);center.y+=4;
  camera.up.copy(root.position).normalize();let aim=center;
  if(view==='deck'){
   // Same pose as Ocean.observe when the board command moves the captain onto the weather deck.
   aim=root.localToWorld(captain.position.clone().add(v(0,1,1.15)));
   camera.position.copy(aim).addScaledVector(camera.up,11.3).addScaledVector(v(0,0,1).applyQuaternion(root.quaternion),-7.25);camera.fov=56;
  }else if(view==='detail'){
   aim=root.localToWorld(v(5.45,3.42,7.5));camera.position.copy(root.localToWorld(v(3.3,5.9,5.3)));camera.fov=43;
  }else if(key==='broadside'){
   camera.position.copy(center).add(v(1,22,-38));camera.fov=46;
  }else{
   camera.position.copy(center).add(v(54,49,2));camera.fov=48;
  }
  camera.lookAt(aim);camera.updateProjectionMatrix();camera.updateMatrixWorld();
  sky.configure(quality);r.shadowMap.enabled=!!quality;
  if(post.level!==quality)post.size(1440,810,quality);
  sky.frame({world:row.world,ui:{moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0}}},b,center,camera,false);
 }
 window.study=(rows,view,quality)=>{
  fx.reset();for(const row of rows)prepare(row,view!=='pair'&&row.stage==='active');
  setup(rows.at(-1),view,quality);post.step=0;
  let draws=0,triangles=0;
  if(fx.batch)fx.batch.mesh.onBeforeRender=()=>{draws++;triangles+=fx.batch.mesh.geometry.drawRange.count/3;};
  for(let j=0;j<4;j++){draws=triangles=0;r.info.reset();post.draw(scene,camera,1/60);}
  return {image:canvas.toDataURL(),gl:gl.getError(),tris:r.info.render.triangles,calls:r.info.render.calls,draws,triangles};
 };
 window.video=row=>{
  if(key!==row.key){post.step=0;post.flow.reset();}
  prepare(row);setup(row,'pair',1);r.info.reset();post.draw(scene,camera,1/30);
  if(gl.getError()!==0)throw Error('WebGL error');return canvas.toDataURL('image/jpeg',.96);
 };
 return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,models:Object.keys(yard.models)};
});
