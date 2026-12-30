// Real Flight Test hulls, shots, illumination and resolve. Isolate only the
// countermeasure layer, as if the old Vessel shield / Debris flare were removed.
import * as T from 'three';
import {Shipyard,v,point} from '../../Playtest/src/assets.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Optics} from '../../Playtest/src/optics.js';
import {InterceptField} from '../../Playtest/src/intercept-field.js';
const canvas=document.querySelector('canvas');
const r=new T.WebGLRenderer({canvas,antialias:true,alpha:false});
const scene=new T.Scene(),camera=new T.PerspectiveCamera(48,16/9,.14,12000);
r.setSize(1440,810);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
r.outputColorSpace=T.SRGBColorSpace;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const gl=r.getContext(),post=new Optics(r),yard=new Shipyard(r);
const fleet=new Map(),field=new InterceptField(scene);field.fleet=fleet;
window.ready=yard.load(()=>{}).then(()=>{
  const sky=new Orrery(scene,yard),debris=new Debris(scene,yard.interior('robot'));
  window.render=({row,view='orbit',layer='all',level=1,design,clip=false})=>{
    const {w,phase}=row,s=w.ships[0],h=w.people[0];if(design)s.design=design;
    if(!clip||phase===0){post.step=0;field.reset();}
    if(post.level!==level||!post.w)post.size(1440,810,level);
    sky.configure(level);r.shadowMap.enabled=!!level;
    const atPost=view==='watch'||view==='gun';
    for(const ship of w.ships){
      let boat=fleet.get(ship.id);
      if(boat?.design!==ship.design){boat?.dispose();boat=new Vessel(scene,yard,ship);fleet.set(ship.id,boat);}
      boat.snap(ship);boat.frame(w,1/30,atPost&&ship===s,false,ship===s);
      if(boat.shield)boat.shield.visible=false;
    }
    const root=fleet.get(s.id).root,center=root.position;
    const packet={world:w,ui:{moon:row.moon,port:row.port}};
    debris.sync({...w,events:[]},s,h,fleet,null);debris.draw(1/30);
    const eye=v(62,24,-52),target=v(0,5,0);camera.fov=48;
    if(view==='impact'){
      eye.set(51,7,-24);target.set(24,1.4,0);camera.fov=39;
    }else if(view==='watch'||view==='gun'){
      h.room=view==='watch'?4:3;const mount=point(view==='watch'?row.watch:row.gun);
      target.copy(point(w.ships[1].p)).sub(center);
      eye.copy(mount).addScaledVector(target.clone().sub(mount).normalize(),2.4);
      if(view==='watch')eye.y+=1.8;camera.fov=view==='watch'?47:34;
    }else if(view==='helm'){
      const a=88*Math.PI/180,b=30*Math.PI/180;
      target.set(0,s.design===2?3.9:6.1,0);eye.copy(target).add(v(72*Math.cos(b)*Math.sin(a),72*Math.sin(b),-72*Math.cos(b)*Math.cos(a)));camera.fov=51;
    }
    camera.position.copy(eye).add(center);camera.lookAt(target.add(center));camera.updateProjectionMatrix();camera.updateMatrixWorld();
    sky.frame(packet,s,center,camera,false);
    if(layer!=='none')field.draw(layer==='screen'?{...w,events:[]}:w,s,h,1/30);
    const count=field.mesh?.visible?field.mesh.geometry.drawRange.count/6*4:0;
    if(!design&&view==='orbit'&&layer==='all'&&count!==row.count)throw Error(`phase ${phase}: ${count} vs ${row.count} managed vertices`);
    for(let k=0;k<(clip?1:4);k++){r.info.reset();post.draw(scene,camera,clip?1/30:1/60);}
    const image=clip?canvas.toDataURL('image/jpeg',.96):canvas.toDataURL();
    return {image,count,tris:r.info.render.triangles,calls:r.info.render.calls,error:gl.getError()};
  };
  return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,models:Object.keys(yard.models)};
});
