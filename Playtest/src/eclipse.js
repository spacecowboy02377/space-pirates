import * as T from 'three';
import {sunward} from './firmament.js';
import {EARTH_RADIUS} from './globe-pose.js';

// The ship's shadow camera spans its rigging, not the 1,930 m globe. Evaluate the
// occultation per receiver, even on the economy tier or on a different vessel.
const halfAngle=.533*Math.PI/360;
const solar=`uniform vec3 orbitSun;
float visibleSun(vec3 p){
 const float radius=${EARTH_RADIUS.toFixed(1)};
 const float sine=${Math.sin(halfAngle).toFixed(10)};
 float behind=-dot(p,orbitSun);
 if(behind<=0.)return 1.;
 float rho=length(p+behind*orbitSun);
 // Fast path for the fully lit and fully eclipsed cones.
 float edge=rho*${Math.cos(halfAngle).toFixed(10)}-radius;
 if(abs(edge)>=behind*sine)return step(0.,edge);
 // Sine of the separation between sun centre and apparent limb, divided
 // by solar angular radius. Rationalise to avoid cancellation near tangency.
 float gap=(rho-radius)*(rho+radius);
 float x=clamp(gap/(sine*(rho*sqrt(max(0.,behind*behind+gap))+behind*radius)),-1.,1.);
 return .5+(asin(x)+x*sqrt(max(0.,1.-x*x)))*.318309886;
}
`;
const direct='getDirectionalLightInfo( directionalLight, directLight );';
const fragment=T.ShaderChunk.lights_fragment_begin;
if(!fragment.includes(direct))throw Error('Directional lighting shader has changed');
// Three can reorder the directional lights when local shadow quality changes.
const lighting=fragment.replace(direct,`${direct}
  if(dot(directLight.direction,mat3(viewMatrix)*orbitSun)>.9999)
   directLight.color*=visibleSun(cameraPosition+transpose(mat3(viewMatrix))*geometryPosition);`);
export function shadeSun(mat){
 const apply=mat.onBeforeCompile;
 mat.onBeforeCompile=function(shader,renderer){
  apply.call(this,shader,renderer);
  shader.uniforms.orbitSun={value:sunward};
  shader.fragmentShader=solar+shader.fragmentShader.replace('#include <lights_fragment_begin>',lighting);
 };
 return mat;
}
export const standard=options=>shadeSun(new T.MeshStandardMaterial(options));
