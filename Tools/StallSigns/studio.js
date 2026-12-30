import * as T from 'three';
import {GLTFLoader} from 'three/examples/jsm/loaders/GLTFLoader.js';
import {RGBELoader} from 'three/examples/jsm/loaders/RGBELoader.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {firmament,illuminate,sunward} from '../../Playtest/src/firmament.js';
import {Shipyard} from '../../Playtest/src/assets.js';
import {orient} from '../../Playtest/src/earthshine.js';
import {Optics} from '../../Playtest/src/optics.js';
import {attachStallSigns} from '../../Playtest/src/stall-signs.js';

const data={};
window.put=async (name,b64)=>{
  const s=atob(b64),bytes=new Uint8Array(s.length);
  for(let i=0;i<s.length;i++)bytes[i]=s.charCodeAt(i);
  if(name.endsWith('.glb'))data[name]=(await new GLTFLoader().parseAsync(bytes.buffer,'')).scene;
  else if(name.endsWith('.hdr')){
    const {data:array,width,height}=new RGBELoader().parse(bytes.buffer);
    const sky=data[name]=new T.DataTexture(array,width,height,T.RGBAFormat,T.HalfFloatType);
    sky.flipY=true;sky.minFilter=sky.magFilter=T.LinearFilter;sky.mapping=T.EquirectangularReflectionMapping;sky.needsUpdate=true;
  }else{
    const bmp=await createImageBitmap(new Blob([bytes],{type:'image/png'}),{premultiplyAlpha:'none'});
    const canvas=document.createElement('canvas');canvas.width=bmp.width;canvas.height=bmp.height;
    const ctx=canvas.getContext('2d');ctx.drawImage(bmp,0,0);bmp.close();
    if(name.endsWith('_M.png')){
      const image=ctx.getImageData(0,0,canvas.width,canvas.height),p=image.data;
      for(let i=0;i<p.length;i+=4){const metal=p[i];p[i]=p[i+1];p[i+1]=255-p[i+3];p[i+2]=metal;p[i+3]=255;}
      ctx.putImageData(image,0,0);
    }
    const map=data[name]=new T.CanvasTexture(canvas);
    if(!name.includes('_'))map.colorSpace=T.SRGBColorSpace;
    map.wrapS=map.wrapT=T.RepeatWrapping;map.anisotropy=4;
  }
};
window.show=()=>{
  const w=1600,h=900,r=new T.WebGLRenderer({antialias:true,preserveDrawingBuffer:true});
  r.setSize(w,h,false);r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
  r.shadowMap.enabled=true;r.shadowMap.type=T.PCFSoftShadowMap;r.info.autoReset=false;
  const scene=new T.Scene(),market=new T.Group(),yard=new Shipyard(r);
  const camera=new T.PerspectiveCamera(51,w/h,.14,12000);
  const sky=data['Sky.hdr'];firmament(scene,sky,illuminate(r,sky));
  for(const n of ['metal','gold','cloth','wood','glass'])yard.parts[n]={base:data[n+'.png'],normal:data[n+'_N.png'],orm:data[n+'_M.png']};
  const model=data['Market.glb'],actor=data['Captain.glb'];
  model.scale.x=-1;market.rotation.x=-.05;
  market.add(model,actor);scene.add(market);
  market.traverse(o=>{if(o.isMesh){o.castShadow=o.receiveShadow=true;yard.finish(o.material,o.material.userData.finish,true);}});
  orient(market,market,1,true);
  const sun=new T.DirectionalLight(0xfff0dc,3.1),rim=new T.DirectionalLight(0xadcaff,1.37);
  sun.position.copy(sunward).multiplyScalar(117);rim.position.set(-28,29,15);
  sun.castShadow=true;sun.shadow.mapSize.set(2048,2048);sun.shadow.normalBias=.025;
  Object.assign(sun.shadow.camera,{left:-28,right:28,top:28,bottom:-28,near:.1,far:240});sun.shadow.camera.updateProjectionMatrix();
  scene.add(sun,sun.target,rim,rim.target,new T.HemisphereLight(0xbbddff,0x93b6ee,1.02));
  const post=new Optics(r);post.size(w,h,1);
  const walk={camera,market,hand:{room:5,id:1},s:{id:1},packet:{ui:{}},people:new Map([[1,actor]]),cabin:{visible:false},
    fleet:new Map([[1,{root:market}]]),pose:new T.Quaternion(),look:new T.Matrix4(),post};
  function view(x,z){
    actor.position.set(-x,0,z);walk.lastRoom=-1;
    Ocean.prototype.observe.call(walk,1/60,false);
    for(let sample=0;sample<4;sample++)post.draw(scene,camera,1/60);
  }
  view(0,0);r.info.reset();r.render(scene,camera);const base=r.info.render.calls;
  const kit=attachStallSigns(market);
  r.info.reset();r.render(scene,camera);
  const info={extraDraws:r.info.render.calls-base,entryEye:market.worldToLocal(camera.position.clone()).toArray(),fov:camera.fov,hdr:post.hdr};
  view(0,0);
  const jpg=src=>src.toDataURL('image/jpeg',.91),images={'Moonside-entry':jpg(r.domElement)};
  const crop=document.createElement('canvas');crop.width=1200;crop.height=528;
  const ctx=crop.getContext('2d');
  for(const [i,x] of [-7,0,7].entries()){
    view(x,2.55);ctx.drawImage(r.domElement,600,92,400,528,400*i,0,400,528);
  }
  images['Moonside-approach']=jpg(crop);kit.dispose();
  return {images,info};
};
