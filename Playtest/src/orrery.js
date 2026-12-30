import * as T from 'three';
import {v,group,point,part} from './assets.js';
import {makeLode} from './lodes.js';
const PI=Math.PI;
import {firmament,sunward} from './firmament.js';
import {orient} from './earthshine.js';
import {globeMaps,poseGlobes,EARTH_RADIUS,CLOUD_RADIUS,HAZE_RADIUS,MOON_RADIUS} from './globe-pose.js';
function haze(radius,light){
 const vs=`varying vec3 n;varying vec3 eye;
 void main(){vec4 p=modelMatrix*vec4(position,1.);n=normalize(mat3(modelMatrix)*normal);eye=cameraPosition-p.xyz;gl_Position=projectionMatrix*viewMatrix*p;}`;
 const fs=`varying vec3 n;varying vec3 eye;uniform vec3 sun;
 void main(){vec3 dir=normalize(n);float d=clamp(dot(dir,normalize(eye)),0.,1.);float l=dot(dir,sun);
 float rim=pow(1.-d,4.6)*smoothstep(0.,.085,d);float day=smoothstep(-.19,.49,l);
 vec3 band=mix(vec3(.025,.118,.53),vec3(.078,.52,1.24),day);
 band+=vec3(.89,.36,.12)*pow(1.-abs(l),8.);
 gl_FragColor=vec4(band*rim*1.72,1.);
 #include <tonemapping_fragment>
 #include <colorspace_fragment>
 }`;
 return new T.Mesh(new T.SphereGeometry(radius,144,88),new T.ShaderMaterial({vertexShader:vs,fragmentShader:fs,transparent:true,depthWrite:false,blending:T.AdditiveBlending,uniforms:{sun:{value:light}}}));
}
export class Orrery {
 constructor(scene,yard){
  this.scene=scene;this.yard=yard;this.nodes=new Map();this.air=group(scene);
  firmament(scene,yard.sky,yard.ibl);
  const key=this.sun=new T.DirectionalLight(0xfff0dc,3.1);scene.add(key,key.target);
  key.castShadow=true;key.shadow.bias=-.00018;key.shadow.normalBias=.029;key.shadow.mapSize.set(2048,2048);
  Object.assign(key.shadow.camera,{left:-43,right:43,top:43,bottom:-43,near:10,far:228});key.shadow.camera.updateProjectionMatrix();key.shadow.radius=2;
  const fill=new T.HemisphereLight(0xbbddff,0x93b6ee,1.02);scene.add(fill);
  const rim=this.rim=new T.DirectionalLight(0xadcaff,1.37);scene.add(rim,rim.target);
  const sphere=new T.SphereGeometry(1,192,128),tex=globeMaps(yard.tex);
  const earth=new T.MeshStandardMaterial({map:tex.Earth,emissive:0xffffff,emissiveIntensity:.72,emissiveMap:tex.Night,metalness:.035,roughness:.64,envMapIntensity:.35});
  earth.onBeforeCompile=s=>{
   s.vertexShader='varying vec3 worldN;\n'+s.vertexShader.replace('#include <begin_vertex>','#include <begin_vertex>\nworldN=normalize(mat3(modelMatrix)*normal);');
   s.fragmentShader='varying vec3 worldN;\nuniform vec3 sunAxis;\n'+s.fragmentShader.replace('#include <emissivemap_fragment>',`#include <emissivemap_fragment>
    float solar=dot(normalize(worldN),sunAxis);totalEmissiveRadiance*=1.-smoothstep(-.26,.22,solar);`).replace('#include <opaque_fragment>',`float glancing=1.-max(dot(normalize(vViewPosition),normal),.0);outgoingLight*=.77;outgoingLight+=vec3(.049,.215,.43)*pow(glancing,2.)*(.2+smoothstep(-.2,.4,solar));
    #include <opaque_fragment>`);s.uniforms.sunAxis={value:sunward};
  };
  this.earth=part(this.air,sphere,earth,v(),v().setScalar(EARTH_RADIUS));
  const clouds=new T.MeshStandardMaterial({map:tex.Clouds,transparent:true,depthWrite:false,opacity:.79,roughness:.98,envMapIntensity:.21});
  this.clouds=part(this.air,sphere,clouds,v(),v().setScalar(CLOUD_RADIUS));this.clouds.renderOrder=1;
  const glow=haze(HAZE_RADIUS,sunward);glow.renderOrder=2;this.air.add(glow);
  const moonSurface=new T.MeshStandardMaterial({map:tex.Moon,bumpMap:tex.Moon,bumpScale:.24,roughness:.96,metalness:.015,envMapIntensity:.33,color:0xe1eaff});
  this.moon=part(this.air,sphere,moonSurface,v(),v().setScalar(MOON_RADIUS));
  this.home=yard.clone('Port');scene.add(this.home);
  const stars=[],intensities=[];let seed=147;
  function random(){seed=(seed*16807)%2147483647;return seed/2147483647;}
  for(let i=0;i<7400;i++){
   const a=random()*2*PI,p=2*random()-1,d=Math.sqrt(1-p*p)*8300;stars.push(d*Math.cos(a),8300*p,d*Math.sin(a));const br=.16+Math.pow(random(),6)*1.82;intensities.push(br*.8,br*.85,br);
  }
  const constellations=new T.BufferGeometry();constellations.setAttribute('position',new T.Float32BufferAttribute(stars,3));constellations.setAttribute('color',new T.Float32BufferAttribute(intensities,3));
  this.stars=new T.Points(constellations,new T.PointsMaterial({size:1.34,transparent:true,opacity:.7,vertexColors:true,sizeAttenuation:false,depthWrite:false,blending:T.AdditiveBlending}));scene.add(this.stars);
 }
 configure(quality){this.quality=quality;const k=this.sun;k.castShadow=quality>0;let n=quality===2?3072:1536;if(k.shadow.mapSize.x!==n){k.shadow.map?.dispose();k.shadow.map=null;k.shadow.mapSize.set(n,n);}}
 frame(packet,s,target,camera,interior){
  const w=packet.world,t=w.frame/30;
  this.sun.position.copy(target).addScaledVector(sunward,117);this.sun.target.position.copy(target);
  this.rim.position.copy(target).add(v(-28,29,15));this.rim.target.position.copy(target);
  this.moon.position.copy(point(packet.ui.moon));
  poseGlobes(this,w.frame);
  orient(this.earth,this.clouds,this.quality,interior);
  this.home.position.copy(point(packet.ui.port));this.home.rotation.x=-.05;this.home.visible=!interior&&this.home.position.distanceTo(target)<1400;
  if(this.home.visible){
   const line=target.clone().sub(camera.position),rel=this.home.position.clone().sub(camera.position);
   const f=T.MathUtils.clamp(rel.dot(line)/Math.max(.001,line.lengthSq()),0,1);
   if(f<.89&&rel.addScaledVector(line,-f).lengthSq()<43*43)this.home.visible=false;
  }
  this.stars.position.copy(camera.position);
  for(const n of w.nodes){let p=point(n.p);let visible=!interior&&n.cool<=0&&p.distanceTo(target)<1150;
   let node=this.nodes.get(n.id);if(!node&&visible){node=makeLode(n.gold,n.id);this.scene.add(node);this.nodes.set(n.id,node);}
   if(!node)continue;node.visible=visible;if(!visible)continue;node.position.copy(p);node.rotation.set(n.id*.73,t*.035+n.id,.15);node.scale.setScalar((5+n.duration*.15)*(1-.24*n.progress/n.duration));
  }
 }
 clear(){for(const n of this.nodes.values())n.removeFromParent();this.nodes.clear();}
}
