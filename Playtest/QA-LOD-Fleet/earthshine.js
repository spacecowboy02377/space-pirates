import * as T from 'three';
import {sunward} from './firmament.js';
import {EARTH_RADIUS,CLOUD_RADIUS} from './globe-pose.js';
// Punctual sun + distant HDR probe miss the large, close indirect source below us.
// Apply an analytic sphere intersection to the reflection ray and project the hit onto
// the same spinning Earth/cloud layers used in the world. No extra scene capture.
const basis=new T.Matrix3(),cloud=new T.Matrix3(),rot=new T.Matrix4();
const enabled={value:1};
export function orient(earth,weather,quality,indoors){
 basis.setFromMatrix4(rot.makeRotationFromQuaternion(earth.quaternion)).transpose();
 cloud.setFromMatrix4(rot.makeRotationFromQuaternion(weather.quaternion)).transpose();
 enabled.value=indoors||!quality?0:1;
}
const uniforms=`uniform mat3 terraAxis,weatherAxis;
uniform sampler2D terraDay,terraWeather;
uniform vec3 lightAxis; uniform float reflectionPower;
const float terraR2=${(EARTH_RADIUS**2).toFixed(1)},weatherR2=${(CLOUD_RADIUS**2).toFixed(1)};
vec2 terraUV(vec3 dir){
 float u=dir.x==0.&&dir.z==0.?0.:fract(atan(dir.z,-dir.x)*.159154943);
 return vec2(u,.5+asin(clamp(dir.y,-1.,1.))*.318309886);
}
vec3 terraRadiance(vec3 color,vec3 ray,vec3 hit){
 float light=clamp(dot(hit,lightAxis),0.,1.);
 float rim=pow(1.-clamp(dot(-ray,hit),0.,1.),2.);
 return (color+vec3(.035,.14,.39)*rim)*(.063+1.21*light);
}
`;
const bounce=`if(reflectionPower>0.){
 mat3 toWorld=transpose(mat3(viewMatrix));
 vec3 surface=cameraPosition-toWorld*vViewPosition;
 vec3 localUp=normalize(surface);
 vec3 ray=toWorld*reflect(-normalize(vViewPosition),normal);
 float radius2=dot(surface,surface),b=dot(surface,ray);
 float impact2=radius2-b*b,disc=terraR2-impact2,cloudDisc=weatherR2-impact2;
 float rough=material.roughness;
 if(b<0. && cloudDisc>0.){
  float lod=clamp(1.35+rough*8.3,0.,10.),edge=.005+rough*.22;
  vec3 radiance=vec3(0.);
  if(disc>0.){
   vec3 hit=normalize(surface+ray*(-b-sqrt(disc)));
   vec3 ground=textureLod(terraDay,terraUV(terraAxis*hit),lod).rgb;
   radiance=terraRadiance(ground,ray,hit)*smoothstep(0.,edge,disc/terraR2);
  }
  // The nearer cloud shell can still be visible when the ray misses the ground.
  vec3 cloudHit=normalize(surface+ray*(-b-sqrt(cloudDisc)));
  vec4 vapour=textureLod(terraWeather,terraUV(weatherAxis*cloudHit),lod);
  float coverage=vapour.a*.79*smoothstep(0.,edge,cloudDisc/weatherR2);
  radiance=mix(radiance,terraRadiance(vapour.rgb,ray,cloudHit),coverage);
  outgoingLight+=radiance*EnvironmentBRDF(normal,normalize(vViewPosition),material.specularColor,material.specularF90,rough);
 }
 // Diffuse bounce is weighted by the surface's projected solid angle of the lit globe.
 float falloff=terraR2/max(terraR2,radius2);
 float wash=clamp(.37-dot(toWorld*normal,localUp),0.,1.);
 outgoingLight+=material.diffuseColor*vec3(.13,.25,.45)*wash*falloff*(.14+max(0.,dot(localUp,lightAxis)));
}
#include <opaque_fragment>`;
export function earthshine(mat,tex){
 const apply=mat.onBeforeCompile;
 mat.onBeforeCompile=function(shader,renderer){
  apply.call(this,shader,renderer);
  Object.assign(shader.uniforms,{terraAxis:{value:basis},weatherAxis:{value:cloud},terraDay:{value:tex.Earth},terraWeather:{value:tex.Clouds},lightAxis:{value:sunward},reflectionPower:enabled});
  shader.fragmentShader=uniforms+shader.fragmentShader.replace('#include <opaque_fragment>',bounce);
 };
 mat.customProgramCacheKey=()=> 'earthshine-v2';
}
