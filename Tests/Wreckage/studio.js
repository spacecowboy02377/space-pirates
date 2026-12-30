// Actual assets, seven-section split, stock sparks and filmic resolve. The two
// exposures use exactly the same frame, objects and particles, not a re-roll.
import * as T from 'three';
import {Shipyard,v} from '../../Playtest/src/assets.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Wreckage} from '../../Playtest/src/wreckage.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Optics} from '../../Playtest/src/optics.js';

const canvas=document.querySelector('canvas');
const r=new T.WebGLRenderer({canvas,antialias:true,alpha:false});
const scene=new T.Scene(),camera=new T.PerspectiveCamera(44,16/9,.14,12000);
r.setSize(1440,810);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
r.outputColorSpace=T.SRGBColorSpace;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const gl=r.getContext(),post=new Optics(r),yard=new Shipyard(r),fx=new Wreckage(scene),fleet=new Map();
window.ready=yard.load(()=>{}).then(()=>{
  const sky=new Orrery(scene,yard),stock=new Debris(scene,yard.interior('robot'));
  let boat,w,s,level=1;
  window.start=(sample,quality=1,video=false)=>{
    level=quality;boat?.dispose();fleet.clear();fx.reset();stock.reset();
    boat=new Vessel(scene,yard,sample.ships[0]);fleet.set(boat.id,boat);
    const [width,height]=video?[1280,720]:[1440,810];
    r.setSize(width,height);sky.configure(level);r.shadowMap.enabled=!!level;post.size(width,height,level);
  };
  window.advance=sample=>{
    w=sample;s=w.ships[0];boat.snap(s);boat.frame(w,1/30,false,false,true);
    stock.sync(w,s,w.h,fleet,null);stock.draw(1/30);
    fx.draw(w,s,w.h,1/30);
    if(w.count!==fx.count)throw Error(`Frame ${w.frame}: managed ${w.count}, WebGL ${fx.count}`);
  };
  window.image=(eye,focus,fov,video=false,enabled=true)=>{
    const root=boat.root;root.updateMatrixWorld();
    camera.position.copy(root.localToWorld(v(...eye)));camera.up.set(0,1,0).applyQuaternion(root.quaternion);
    camera.lookAt(root.localToWorld(v(...focus)));camera.fov=fov;camera.updateProjectionMatrix();camera.updateMatrixWorld();
    sky.frame({world:w,ui:w.ui},s,root.position,camera,false);
    const before=fx.mesh.visible;fx.mesh.visible=before&&enabled;
    if(!video)post.step=0;
    r.info.reset();post.draw(scene,camera,1/30);
    const image=video?canvas.toDataURL('image/jpeg',.96):canvas.toDataURL();
    const result={image,error:gl.getError(),tris:r.info.render.triangles,calls:r.info.render.calls,frame:w.frame,
      extraIndices:fx.mesh.visible?fx.mesh.geometry.drawRange.count:0,sections:boat.sections.filter(o=>o.visible).length,
      sparks:stock.sparks.count,quality:post.level};
    fx.mesh.visible=before;return result;
  };
  return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,models:Object.keys(yard.models)};
});
