// In-memory bundle. Use the actual ship, light rig, damage, motion and filmic pass.
import * as T from 'three';
import {Shipyard,v} from '../../Playtest/src/assets.js';
import {Vessel,Debris} from '../../Playtest/src/ships.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Optics} from '../../Playtest/src/optics.js';
import {BreachFX} from '../../Playtest/src/breach-fx.js';
const r=new T.WebGLRenderer({canvas:document.querySelector('canvas'),antialias:true,alpha:false});
const scene=new T.Scene(),camera=new T.PerspectiveCamera(51,16/9,.14,12000),fleet=new Map();
r.setSize(1280,720);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
r.outputColorSpace=T.SRGBColorSpace;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
const gl=r.getContext(),post=new Optics(r),yard=new Shipyard(r),fx=new BreachFX(scene);
const ui={moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0}};
const bytes=s=>Uint8Array.from(atob(s),ch=>ch.charCodeAt(0));
window.ready=yard.load(()=>{}).then(async()=>{
  const sky=new Orrery(scene,yard),cabin=yard.interior(),deck=yard.interior('deck'),debris=new Debris(scene,yard.interior('robot'));
  scene.add(cabin,deck);fx.bind(debris.scars,cabin);
  const pixels=new Uint8Array(await (await fetch('atlas.rgba')).arrayBuffer());
  const data=new T.DataTexture(pixels,256,256);data.magFilter=data.minFilter=T.LinearFilter;data.needsUpdate=true;
  const material=new T.MeshBasicMaterial({map:data,transparent:true,depthWrite:false,side:T.DoubleSide});
  material.forceSinglePass=true;material.color.setScalar(2.65);
  const replay=new T.Mesh(new T.BufferGeometry(),material);replay.name='Unity managed vertex replay / WebGL';replay.renderOrder=4;replay.frustumCulled=false;scene.add(replay);
  let boat;
  function configure({w,h,name},level){
    const s=w.ships[0],inside=h.room===0,weather=h.room===2;
    if(boat?.design!==s.design){
      boat?.dispose();debris.reset();fleet.clear();boat=new Vessel(scene,yard,s);fleet.set(s.id,boat);
    }
    if(post.level!==level)post.size(1280,720,level);
    sky.configure(level);r.shadowMap.enabled=level>0;
    boat.snap(s);boat.frame(w,1/30,inside,weather,true);
    cabin.visible=inside;deck.visible=weather;
    for(const o of [cabin,deck]){o.position.copy(boat.root.position);o.quaternion.copy(boat.root.quaternion);}
    debris.sync(w,s,h,fleet,cabin);debris.draw(1/30);
    let eye=[-16,4,-11.5],at=[-8,.32,.55],fov=34;
    if(name==='scar'){eye=[-10,1.6,-3.6];at=[-5,.32,.55];fov=32;}
    if(inside){eye=[.25,2.64,-2.4];at=[-3.7,1.26,.55];fov=37;}
    if(weather){eye=[.5,8.6,-3.25];at=[-3,2.2,.55];fov=31;}
    camera.position.copy(boat.root.localToWorld(v(...eye)));
    camera.up.set(0,1,0).applyQuaternion(boat.root.quaternion);
    camera.lookAt(boat.root.localToWorld(v(...at)));camera.fov=fov;camera.updateProjectionMatrix();camera.updateMatrixWorld();
    sky.frame({world:w,ui},s,boat.root.position,camera,inside);
    return s;
  }
  function replayGeometry(row){
    // Mirror X once for right-handed display. Keep the real Unity cabin offsets;
    // subtract only that prescribed difference for the numeric parity check.
    const values=new Float32Array(bytes(row.vertices).buffer),n=values.length/5;
    if(fx.count!==n)throw Error(`${row.name}: ${fx.count} JS vertices vs ${n} C#`);
    const xyz=new Float32Array(n*3),uv=new Float32Array(n*2),index=[];
    const dx=row.h.room===0?-.05:0,dy=row.h.room===0?-.21:0;
    let error=0;
    for(let i=0;i<n;i++){
      const x=xyz[i*3]=-values[5*i],y=xyz[i*3+1]=values[5*i+1],z=xyz[i*3+2]=values[5*i+2];
      const u=uv[i*2]=values[5*i+3],v=uv[i*2+1]=values[5*i+4];
      error=Math.max(error,Math.abs(x-dx-fx.pos.getX(i)),Math.abs(y-dy-fx.pos.getY(i)),Math.abs(z-fx.pos.getZ(i)),Math.abs(u-fx.uv.getX(i)),Math.abs(v-fx.uv.getY(i)));
      if(!(i%4))index.push(i,i+1,i+2,i,i+2,i+3);
    }
    replay.geometry.dispose();replay.geometry=new T.BufferGeometry();
    replay.geometry.setAttribute('position',new T.BufferAttribute(xyz,3));replay.geometry.setAttribute('uv',new T.BufferAttribute(uv,2));replay.geometry.setIndex(index);
    return error;
  }
  window.study=(row,level=1)=>{
    const ship=configure(row,level);
    fx.time=0;fx.draw(row.w,ship,row.h,.07);
    const error=replayGeometry(row),atlas=fx.mesh.material.map.image.data;
    let maxChannelError=0;
    for(let i=0;i<pixels.length;i++)maxChannelError=Math.max(maxChannelError,Math.abs(pixels[i]-atlas[i]));
    const result={name:row.name,level,frame:row.w.frame,pressure:ship.pressure,vertices:fx.count,error,maxChannelError};
    for(const view of ['before','flight','managed']){
      fx.mesh.visible=view==='flight'&&fx.count>0;replay.visible=view==='managed'&&fx.count>0;
      post.step=0;
      for(let j=0;j<4;j++){r.info.reset();post.draw(scene,camera,1/60);}
      result[view]={image:r.domElement.toDataURL('image/png'),tris:r.info.render.triangles,calls:r.info.render.calls};
    }
    result.gl=gl.getError();return result;
  };
  // Editorial strip on the clip only; the three PNGs above are unmodified GPU frames.
  const cut=document.createElement('canvas');cut.width=1280;cut.height=720;
  const context=cut.getContext('2d'),labels={
    'hull-24':'Hull pierced  /  venting to space','low-pressure':'Pressure falling  /  shorter plume',
    deploy:'Cabin  /  deploying nanites',weave:'Repair  /  weaving the inner seal',latch:'Leak stopped  /  temporary seal',
    refilled:'Cabin pressure recovering  /  10× speed',scar:'Outer skin still exposed',outside:'Deck  /  welding the outer skin',restored:'Structural repair complete'
  };
  let previous='';
  window.motion=row=>{
    const s=configure(row,1),name=row.name;
    if(name!==previous){post.step=0;previous=name;}
    replay.visible=false;fx.draw(row.w,s,row.h,1/30);
    const error=replayGeometry(row);
    r.info.reset();post.draw(scene,camera,1/30);
    context.drawImage(r.domElement,0,0);
    const shade=context.createLinearGradient(0,586,0,720);shade.addColorStop(0,'#040d1900');shade.addColorStop(1,'#040d19f8');
    context.fillStyle=shade;context.fillRect(0,586,1280,134);
    context.fillStyle='#86ffec';context.font='18px Consolas';context.fillText('24   /   SECONDHAND GHOST     +     FLIGHT TEST   /   WEBGL 2',36,650);
    context.fillStyle='#fffaf1';context.font='31px Bahnschrift';context.fillText(labels[name],35,690);
    context.fillStyle='#f8cc95';context.font='21px Consolas';context.fillText(`PRESSURE  ${s.pressure.toFixed(1).padStart(5)}%      HULL  ${String(s.hull).padStart(3)}%`,836,682);
    return {image:cut.toDataURL('image/jpeg',.95),error,gl:gl.getError()};
  };
  return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,models:Object.keys(yard.models)};
});
