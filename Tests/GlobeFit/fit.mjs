import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {globeMaps,poseGlobes,clampEye,clearEye,EARTH_RADIUS,CLOUD_RADIUS,HAZE_RADIUS,MOON_RADIUS}
 from '../../Playtest/src/globe-pose.js';
import {reflection} from './reflection.mjs';

const work=process.argv[2], report={};
const bin=name=>new Float32Array(Uint8Array.from(readFileSync(join(work,name))).buffer);
const v=(x,y,z)=>new T.Vector3(x,y,z);
const reflect=p=>v(-p.x,p.y,p.z);
const deg=(a,b)=>a.angleTo(b)*180/Math.PI;
const mesh=bin('mesh.bin'), flight=new T.SphereGeometry(1,192,128);
const {position,uv}=flight.attributes;
const native=i=>reflect(v().fromArray(mesh,5*i));
const vertex=i=>v().fromBufferAttribute(position,i);
// +Z viewed from outside with north up. The atlas puts east to screen right.
const j=56*225+56,k=64*193+48;
assert.ok(vertex(k+1).x>vertex(k).x && uv.getX(k+1)>uv.getX(k),'Flight mirrored longitude');
assert.ok(native(j+1).x>native(j).x && mesh[5*(j+1)+3]>mesh[5*j+3],'Unity mirrored longitude');
let maxMesh=0;
assert.equal(mesh.length,225*113*5);
for(let i=0;i<mesh.length/5;i++){
 const a=mesh[5*i+3]*2*Math.PI,b=(mesh[5*i+4]-.5)*Math.PI;
 const expected=v(-Math.cos(a)*Math.cos(b),Math.sin(b),Math.sin(a)*Math.cos(b));
 maxMesh=Math.max(maxMesh,deg(native(i),expected));
}
assert.ok(maxMesh<.0001,'Unity atlas error: '+maxMesh);
report.mesh={vertices:mesh.length/5,maxErrorDeg:maxMesh,eastRight:true};
// Shared vertices away from the poles include both seam ends and an off-equator pair.
const markers=[[0,.5],[.25,.5],[.5,.5],[.75,.5],[1,.5],[.375,.75],[.625,.25]].map(([u,t])=>{
 const a=t*112*225+u*224,b=(1-t)*128*193+u*192;
 assert.equal(mesh[5*a+3],uv.getX(b));assert.equal(mesh[5*a+4],uv.getY(b));
 return [v().fromArray(mesh,5*a),vertex(b)];
});
const tex=Object.fromEntries(['Earth','Night','Clouds','Moon'].map(name=>[name,new T.Texture()]));
for(const t of Object.values(tex))t.wrapS=t.wrapT=T.RepeatWrapping;
assert.equal(globeMaps(tex),tex);
for(const t of Object.values(tex)){
 assert.equal(t.wrapS,T.RepeatWrapping);assert.equal(t.wrapT,T.ClampToEdgeWrapping);
 assert.equal(t.flipY,true);assert.deepEqual(t.repeat.toArray(),[1,1]);
}
const poses=bin('poses.bin'),frames=new Int32Array(poses.buffer),radii=[...poses.slice(0,4)];
assert.deepEqual(radii,[965,973,992,227]);
assert.deepEqual([EARTH_RADIUS,CLOUD_RADIUS,HAZE_RADIUS,MOON_RADIUS],radii);
const system={earth:new T.Object3D(),clouds:new T.Object3D(),moon:new T.Object3D()};
const errors={earth:0,clouds:0,moon:0},axes=[v(1,0,0),v(0,1,0),v(0,0,1)];
let maxMarkerDeg=0;
for(let i=4;i<poses.length;i+=28){
 const frame=frames[i],t=frame/30;
 poseGlobes(system,frame);
 // Flight's original result is the reference, including the non-Unity Euler order.
 const old=[new T.Euler(.21,t*.002+1.65,-.51),new T.Euler(.21,t*.006+1.65,-.51),new T.Euler(0,t*.013,0)];
 for(const [n,name] of Object.keys(errors).entries()){
  const matrix=new T.Matrix3().fromArray(poses,i+1+9*n);
  assert.ok(Math.abs(matrix.determinant()-1)<1e-6);
  for(const [a,b] of markers){
   const unity=reflect(a.clone().applyMatrix3(matrix)),three=b.clone().applyQuaternion(system[name].quaternion);
   maxMarkerDeg=Math.max(maxMarkerDeg,deg(unity,three));
  }
  for(const axis of axes){
   const expected=axis.clone().applyEuler(old[n]);
   const actual=axis.clone().applyQuaternion(system[name].quaternion);
   assert.ok(actual.distanceTo(expected)<1e-10,'Flight changed: '+name+' at '+frame);
   errors[name]=Math.max(errors[name],deg(actual,reflect(reflect(axis).applyMatrix3(matrix))));
  }
 }
}
for(const [name,error] of Object.entries(errors))assert.ok(error<.0001,name+' orientation: '+error);
assert.ok(maxMarkerDeg<.0001,'mesh feature error: '+maxMarkerDeg);
report.pose={radii,frames:(poses.length-4)/28,maxAxisErrorDeg:errors,maxMarkerDeg};
const camera=bin('camera.bin'),safe=992.5;
let limited=0,corrected=0,minRadius=Infinity,maxDelta=0,maxBoomDelta=0;
for(let i=0;i<camera.length;i+=15){
 const read=n=>reflect(v().fromArray(camera,i+n));
 const at=read(0),wanted=read(3),target=read(6),mid=read(9),final=read(12);
 const eye=wanted.clone(),blend=mid.clone();
 assert.equal(clampEye(at,eye),eye);assert.equal(clearEye(blend),blend);assert.ok(at.equals(read(0)));
 maxDelta=Math.max(maxDelta,target.distanceTo(eye),final.distanceTo(blend));
 minRadius=Math.min(minRadius,target.length(),final.length(),eye.length(),blend.length());
 if(wanted.length()>=safe){assert.ok(wanted.equals(eye));assert.ok(wanted.equals(target));}
 else if(at.length()>=safe){
  limited++;
  // Independent, monotone bisection of the boom. No quadratic from either client.
  let lo=0,hi=1;
  for(let n=0;n<40;n++){
   const t=(lo+hi)/2;
   if(at.clone().lerp(wanted,t).length()>safe)lo=t;else hi=t;
  }
  const expected=at.clone().lerp(wanted,lo);
  maxBoomDelta=Math.max(maxBoomDelta,target.distanceTo(expected),eye.distanceTo(expected));
 }
 if(mid.length()<safe-.001){corrected++;assert.ok(Math.abs(blend.length()-safe)<1e-6);}
 else if(mid.length()>safe+.001){assert.ok(blend.equals(mid));assert.ok(final.equals(mid));}
}
assert.ok(maxDelta<.001 && maxBoomDelta<.001,JSON.stringify({maxDelta,maxBoomDelta}));
assert.ok(minRadius>=safe-.001 && limited>0 && corrected>0,'unsafe or untested camera');
const floor=v(0,1063.9,0),low=-53*Math.PI/180;
const maxEye=clampEye(floor,floor.clone().addScaledVector(v(0,Math.sin(low),Math.cos(low)),152));
assert.ok(Math.abs(maxEye.distanceTo(floor)-91.30871)<.00001);
// Bound every corner, even using the larger near plane at 32:9 and the widest walk FOV.
const corner=.14*Math.hypot(1,Math.tan(58*Math.PI/360)*Math.hypot(1,32/9));
const cornerMargin=minRadius-HAZE_RADIUS-corner;
assert.ok(cornerMargin>0);
report.camera={samples:camera.length/15,limited,corrected,minRadius,maxDelta,maxBoomDelta,cornerMargin,flightFloorZoom:maxEye.distanceTo(floor)};
report.reflection=await reflection();
writeFileSync(join(work,'fit.json'),JSON.stringify(report));
