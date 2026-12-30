import * as T from 'three';
import {illuminate} from './firmament.js';
import {earthshine} from './earthshine.js';
import {shadeSun,standard} from './eclipse.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { RGBELoader } from 'three/examples/jsm/loaders/RGBELoader.js';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
export const v=(x=0,y=0,z=0)=>new T.Vector3(x,y,z);
export const point=p=>v(-p.x,p.y,p.z);
export const unit=(p)=>point(p).normalize();
export const skin=(o,m)=>Object.assign(o,m);
export const box=new T.BoxGeometry(1,1,1),orb=new T.SphereGeometry(.5,16,10),tube=new T.CylinderGeometry(.5,.5,1,16);
const mats=new Map();
export const lit=(c,glow=1)=>{let k=c+'_'+glow;if(!mats.has(k))mats.set(k,standard({color:c,emissive:c,emissiveIntensity:glow,metalness:.22,roughness:.35}));return mats.get(k);};
export function part(parent,shape,mat,pos,size,shadow=false){let mesh=new T.Mesh(shape,mat);mesh.position.copy(pos);mesh.scale.copy(size);mesh.castShadow=mesh.receiveShadow=shadow;parent.add(mesh);return mesh;}
export function group(parent){let g=new T.Group();parent?.add(g);return g;}
const planetFiles=['Earth','Clouds','Night','Moon'];
const finishes=['cloth','metal','gold','wood','glass','rock'];
const designs=['02','05','10','24'];
const hulls=[...designs,'Officer','Captain','Crew','Port','Market'];
function packed(mask){
 const img=mask.image;const c=document.createElement('canvas');c.width=img.width;c.height=img.height;const p=c.getContext('2d',{willReadFrequently:true});p.drawImage(img,0,0);
 const a=p.getImageData(0,0,c.width,c.height);const b=a.data;
 for(let i=0;i<b.length;i+=4){let metal=b[i],ao=b[i+1];b[i]=ao;b[i+1]=255-b[i+3];b[i+2]=metal;b[i+3]=255;}
 p.putImageData(a,0,0);const map=new T.CanvasTexture(c);map.wrapS=map.wrapT=T.RepeatWrapping;map.anisotropy=4;mask.dispose();return map;
}
async function skyTexture(){
 // Three r174's DataTextureLoader falls through after a parse exception. Parse in our
 // promise instead so a corrupt sky produces one recoverable failure, not a page error.
 try{
  const r=await fetch('surface/Sky.hdr');if(!r.ok)throw new Error(`HTTP ${r.status}`);
  const {data,width,height,type}=new RGBELoader().parse(await r.arrayBuffer());
  if(!(width>0&&height>0&&data?.length===width*height*4))throw new Error('Incomplete sky');
  const sky=new T.DataTexture(data,width,height,T.RGBAFormat,type);
  sky.colorSpace=T.LinearSRGBColorSpace;sky.magFilter=sky.minFilter=T.LinearFilter;
  sky.flipY=true;sky.generateMipmaps=false;sky.mapping=T.EquirectangularReflectionMapping;sky.needsUpdate=true;
  return sky;
 }catch(cause){throw Object.assign(new Error('Sky data unavailable',{cause}),{asset:'Sky.hdr'});}
}
export class Shipyard {
 constructor(renderer){this.r=renderer;this.models={};this.lods=new Map();this.tex={};this.parts={};this.materials=new Map();this.images=new T.TextureLoader();this.glb=new GLTFLoader();}
 async load(notify,{lod=false}={}){
  // Near-only sites need not serve or even probe the optional hull/lod directory.
  const variants=lod?designs:[],lods=new Map();
  // Failed requests can outlive a retry. Keep partial decodes local to their attempt.
  const batch={tex:{},parts:{},models:{}};
  let count=0,total=planetFiles.length+finishes.length+hulls.length+variants.length+4;
  const advance=name=>notify(`Fitting out • ${++count} / ${total}   /   ${name}`);
  const image=async(key,colors=true)=>{let map=await this.images.loadAsync('surface/'+key+'.png');if(colors)map.colorSpace=T.SRGBColorSpace;map.wrapS=map.wrapT=T.RepeatWrapping;map.anisotropy=4;return map;};
  await Promise.all([
   ...planetFiles.map(async key=>{batch.tex[key]=await image(key);advance(key);}),
   ...finishes.map(async key=>{const [base,normal,mask]=await Promise.all([image(key),image(key+'_N',false),image(key+'_M',false)]);const orm=packed(mask);batch.parts[key]={base,normal,orm};advance(key+' finish');}),
   ...hulls.map(async id=>{const obj=await this.glb.loadAsync(`hull/${id}.glb`);batch.models[id]=obj.scene;advance(id);}),
   ...variants.map(async id=>{
    const key='lod/'+id;
    try{const obj=await this.glb.loadAsync(`hull/${key}.glb`);lods.set(key,obj.scene);}
    catch(error){if(error?.response?.status!==404)console.warn(`Skipping optional ${key}`,error);}
    advance(key);
   }),
   ...['cabin','deck','robot'].map(async name=>{const r=await fetch(`hull/${name}.json`);if(!r.ok)throw new Error(name+' data unavailable');batch[name]=await r.json();advance('Fittings • '+name);}),
   skyTexture().then(sky=>{batch.sky=sky;advance('Light probe');})
  ]).finally(()=>{notify=()=>{};});
  Object.assign(this,batch);
  // Shipyard exports V'=1-V. Harbor keeps bottom-origin UVs like the procedural fittings.
  const ships=new Set([...designs.map(id=>this.models[id]),...lods.values()]);
  for(const m of [...Object.values(this.models),...lods.values()]){
   const ship=ships.has(m);
   m.traverse(o=>{if(!o.isMesh)return;o.castShadow=o.receiveShadow=true;
    const shade=mat=>{
     if(!mat?.isMeshStandardMaterial)return mat;
     if(!mat.userData.finished){
      const test=`${mat.name} ${o.name}`.toLowerCase();
      let family=finishes.includes(mat.userData.finish)?mat.userData.finish:finishes.find(a=>test.includes(a));
      if(!family)family=/sail|flag|canvas|curtain|coat|cape/.test(test)?'cloth':/brass|filigree|trim/.test(test)?'gold':/window|light|plasma|glow/.test(test)?'glass':/oak|plank|deck/.test(test)?'wood':'metal';
      if(o.geometry.attributes.uv){
       // Shipyard's explicit bitangent follows increasing file row; shared +Y normals point up.
       const addNormal=ship&&!mat.normalMap;
       this.finish(mat,family,ship);
       if(addNormal&&mat.normalMap)mat.normalScale.y*=-1;
      }else shadeSun(mat);
      mat.userData.finished=family;
      if(family==='cloth')mat.side=T.FrontSide;
     }return mat;
    };
    o.material=Array.isArray(o.material)?o.material.map(shade):shade(o.material);
   });
  }
  this.lods=lods;this.ibl=illuminate(this.r,this.sky);
 }
 finish(mat,family,gltf=false){
  const data=this.parts[family];if(!data)return;
  const get=name=>{
   const key=name+'_glb',t=data[name];
   // One upload per Source: Shipyard keeps exported V; Harbor and fittings repeat at -V.
   if(!data[key]){
    t.flipY=false;data[key]=t.clone();t.repeat.y=-1;
    for(const map of [t,data[key]]){map.updateMatrix();map.matrixAutoUpdate=false;}
   }
   return gltf?data[key]:t;
  };
  if(!mat.map)mat.map=get('base');if(!mat.normalMap){
   mat.normalMap=get('normal');mat.normalScale.setScalar(family==='cloth'?.35:.62);
   if(!gltf)mat.normalScale.y*=-1; // -V also reverses the derivative bitangent on boxes/pipes.
  }
  if(!mat.roughnessMap){mat.roughnessMap=get('orm');mat.roughness=Math.min(1,Math.max(.4,mat.roughness*1.4));}
  if(!mat.metalnessMap&&mat.metalness>.2){mat.metalnessMap=get('orm');}
  if(!mat.aoMap){mat.aoMap=get('orm');mat.aoMapIntensity=.45;}
  shadeSun(mat);earthshine(mat,this.tex);mat.envMapIntensity=1.07;mat.needsUpdate=true;
 }
 surface(family,hex,power=0){
  const k=family+hex+'_'+power;if(!this.materials.has(k)){
   const c=new T.Color('#'+hex);const mat=new T.MeshStandardMaterial({color:c,emissive:c,emissiveIntensity:power,roughness:family==='gold'?.39:family==='wood'?.78:.59,metalness:family==='gold'?.88:family==='metal'?.81:.065});
   this.finish(mat,family);this.materials.set(k,mat);
  }return this.materials.get(k);
 }
 hasLOD(design){return this.lods.has('lod/'+String(design).padStart(2,'0'));}
 clone(name){const model=this.models[name]??this.lods.get(name);if(!model)throw new Error('Missing '+name);return model.clone(true);}
 interior(layer='cabin'){
  const cabin=group();const groups=new Map();
  for(const t of this[layer]){const material=this.surface(t.surface,t.hex,t.glow);let bank=groups.get(material);if(!bank){bank=[];groups.set(material,bank);}
   // The rail glass merges with the trim. Keep its light on the same deck transform.
   if(layer==='deck'&&t.tag==='lantern'){
    const l=new T.PointLight(0xffca8a,16,8.4,2);l.position.set(-t.x,t.y,t.z);cabin.add(l);
   }
   const g=(t.pipe?tube:box).clone();g.scale(t.w,t.h,t.d);g.rotateZ(-t.bank*Math.PI/180);g.rotateY(-t.yaw*Math.PI/180);g.translate(-t.x,t.y,t.z);bank.push(g);
  }
  for(const [m,bank] of groups){const item=new T.Mesh(mergeGeometries(bank),m);item.castShadow=item.receiveShadow=true;cabin.add(item);bank.forEach(g=>g.dispose());}
  if(layer==='cabin')for(let z=-12;z<=12;z+=8){const l=new T.PointLight(0xffc382,55,10,2);l.position.set(0,4.7,z);cabin.add(l);}
  return cabin;
 }
}
