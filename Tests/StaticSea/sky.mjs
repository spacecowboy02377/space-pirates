// Offline only: no renderer, loader requests, image imports or editing.
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {RGBELoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/RGBELoader.js';
import {WebGLMaterials} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLMaterials.js';
import {WebGLLights} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLLights.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {earthshine} from '../../Playtest/src/earthshine.js';
import {point, v} from '../../Playtest/src/assets.js';

export const rad = Math.PI / 180;
export const angle = (a,b) => {
  assert(a.lengthSq()>0 && b.lengthSq()>0,'degenerate direction');
  return Math.atan2(v().crossVectors(a,b).length(),a.dot(b))/rad;
};
export const reflected = a => point(a); // The client map is its own inverse, checked in probe.mjs.
const polar = d => [Math.atan2(d.z,d.x)/rad,Math.asin(d.y)/rad];

// Use Flight's actual half-float decoder. Recover the disk independent of either hardcoded axis.
export function readSky(file) {
  const bytes=readFileSync(file);
  assert.match(bytes.subarray(0,90).toString('ascii'),/-Y \d+ \+X \d+/);
  const {data,width,height}=new RGBELoader().parse(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length));
  assert.equal(width,2*height);
  const lut=Float64Array.from({length:0x7c00},(_,i)=>T.DataUtils.fromHalfFloat(i));
  const lum=i=>.2126*lut[data[i]]+.7152*lut[data[i+1]]+.0722*lut[data[i+2]];
  let peak=0,at=0;
  for(let i=0;i<data.length;i+=4){const l=lum(i);if(l>peak){peak=l;at=i/4;}}
  assert(peak>8,'no bright disk above Flight IBL cap');
  const bands=[.5,.1,.01].map(f=>({fraction:f,axis:v(),pixels:0,solid:0}));
  const dx=2*Math.PI/width,dy=Math.PI/height;
  for(let i=0;i<data.length;i+=4){
    const l=lum(i);if(l<peak*.01)continue;
    const x=i/4%width,y=Math.floor(i/4/width);
    const lon=(x+.5)*dx-Math.PI,lat=Math.PI/2-(y+.5)*dy; // -Y data, RGBELoader.flipY=true
    const axis=v(Math.cos(lat)*Math.cos(lon),Math.sin(lat),Math.cos(lat)*Math.sin(lon));
    for(const b of bands)if(l>=peak*b.fraction){
      b.pixels++;b.axis.addScaledVector(axis,l*Math.cos(lat));b.solid+=dx*dy*Math.cos(lat);
    }
  }
  for(const b of bands){
    b.lonLatDeg=polar(b.axis.normalize());b.equivalentDiameterDeg=2*Math.sqrt(b.solid/Math.PI)/rad;
    delete b.solid;
  }
  return {width,height,peak,peakXY:[at%width,Math.floor(at/width)],bands};
}

// Construct the actual materials, sky & lights without invoking Shipyard.load or WebGLRenderer.
export function orrery(){
  const scene=new T.Scene(),tex=Object.fromEntries(['Earth','Moon','Clouds','Night'].map(k=>{
    const map=new T.Texture();map.name=k;map.wrapS=map.wrapT=T.RepeatWrapping;
    return [k,map];
  }));
  const pmrem=new T.Texture();pmrem.mapping=T.CubeUVReflectionMapping;
  const system=new Orrery(scene,{tex,sky:new T.DataTexture(),ibl:{texture:pmrem},clone:()=>new T.Group()});
  system.configure(1);
  const dome=scene.children.find(x=>x.material?.uniforms?.attitude);
  // Actual shader taps are evaluated on an offline CPU device by shaders.mjs.
  assert.equal(dome.material.depthWrite,false);
  assert.equal(dome.material.side,T.BackSide);
  const attitude=dome.material.uniforms.attitude.value;
  // Do not invert scene.environmentRotation by hand. Three r174 negates Euler components
  // for PMREM while refreshing uniforms; its shader multiplies the resulting mat3 by the ray.
  const mat=new T.MeshStandardMaterial(),uniforms=T.UniformsUtils.clone(T.ShaderLib.standard.uniforms);
  const props=new Map([[mat,{envMap:scene.environment,envMapRotation:scene.environmentRotation}]]);
  WebGLMaterials({},props).refreshMaterialUniforms(uniforms,mat,1,1080);
  const pmremMatrix=uniforms.envMapRotation.value;
  const shine={uniforms:{},fragmentShader:'#include <opaque_fragment>'};
  earthshine(mat,tex);mat.onBeforeCompile(shine);
  const globe={uniforms:{},vertexShader:'#include <begin_vertex>',fragmentShader:'#include <emissivemap_fragment>\n#include <opaque_fragment>'};
  system.earth.material.onBeforeCompile(globe);
  const haze=system.air.children.find(x=>x.material?.uniforms?.sun);
  const lightState=WebGLLights({}),keys=[system.sun];
  lightState.setup(keys);
  function lightAxes(camera){
    const sun=system.sun;
    sun.updateMatrixWorld();sun.target.updateMatrixWorld();sun.shadow.updateMatrices(sun);
    lightState.setupView(keys,camera);
    return {toward:point(lightState.state.directional[0].direction.clone().transformDirection(camera.matrixWorld)),
      travel:point(sun.shadow.camera.getWorldDirection(v()))};
  }
  return {system,attitude,pmremMatrix,shine,globe,haze,dome,tex,scene,lightAxes};
}

// Differential control only. The two handedness changes cancel: this is a proper rotation.
export function alignmentOracle(rotation,sky){
  const swap=new T.Matrix3().set(0,0,1, 0,1,0, 1,0,0);
  const yaw=new T.Matrix3().setFromMatrix4(new T.Matrix4().makeRotationY(rotation*rad));
  const mirror=new T.Matrix3().set(-1,0,0, 0,1,0, 0,0,1);
  const desired=swap.multiply(yaw).multiply(mirror);
  assert(Math.abs(desired.determinant()-1)<1e-9);
  const m=new T.Matrix4().setFromMatrix3(desired),q=new T.Quaternion().setFromRotationMatrix(m);
  const native=diskRays(sky,{attitude:desired,pmremMatrix:desired},rotation);
  return {columnMajor:desired.elements,quaternionXYZW:q.toArray(),diskResidualDeg:angle(native.flight,native.unity)};
}

// Source panorama -> world ray. Core's -Z seam and Three's -X seam are not interchangeable.
export function diskRays(sky,flight,rotation,candidate=sky,band=1){
  const {axis}=sky.bands[band],d=candidate.bands[band].axis;
  const cube=v(d.z,d.y,d.x);
  const unity=cube.applyAxisAngle(v(0,1,0),-rotation*rad);
  const fromFlight=m=>reflected(axis.clone().applyMatrix3(m.clone().invert()).normalize());
  return {unity,flight:fromFlight(flight.attitude),ibl:fromFlight(flight.pmremMatrix)};
}
