// Read the actual displayed bevels / two barrel rings, not the socket calculation.
import {Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
const tips=[[1.067035,.708783,.724199],[1.014278,.585547,.724199],[1.092727,.818759,.724199]];
const muzzles=[null,[-.457165,1.082422,.565678],[-.449632,.919924,.563924]];
const bores=[null,[-.245652,-.226195,.942598],[-.196155,-.511853,.836379]];
const cache=new WeakMap();
export function marker(o,rank,gun,rear=false){
 const key=`${rank}:${gun}:${rear}`,pt=new Vector3();
 const center=new Vector3(...(gun?muzzles:tips)[rank]),axis=gun?new Vector3(...bores[rank]):null;
 if(rear&&gun)center.addScaledVector(axis,-.103);
 const set=new Map();
 o.traverseVisible(m=>{
  if(!m.isMesh||m.name==='Livery')return;
  const data=m.geometry.attributes.position;
  if(!cache.has(data))cache.set(data,new Map());
  const byKey=cache.get(data);
  if(!byKey.has(key)){
   const found=[];
   for(let i=0;i<data.count;i++){
    const v=pt.fromBufferAttribute(data,i).sub(center);
    if(gun?v.length()<.041&&Math.abs(v.dot(axis))<2e-6:v.length()<.0121)found.push(i);
   }
   byKey.set(key,found);
  }
  for(const i of byKey.get(key))set.set(pt.fromBufferAttribute(data,i).toArray().join(','),m.getVertexPosition(i,new Vector3()).applyMatrix4(m.matrixWorld));
 });
 if(set.size<(gun?10:2))throw Error(`lost mesh ring ${key}, got ${set.size}`);
 pt.setScalar(0);for(const p of set.values())pt.add(p);
 return pt.divideScalar(set.size).applyMatrix4(o.parent.matrixWorld.clone().invert());
}
export function centerline(trail,gun){
 if(!trail?.visible)return [];
 if(!gun&&trail.geometry.drawRange.count===36)return []; // existing six impact quads only
 const a=trail.geometry.attributes.position,n=gun?6:12;
 if(trail.geometry.drawRange.count<n*24)throw Error('missing pulse');
 return Array.from({length:n+1},(_,i)=>{
  const j=i===n?(n-1)*24+5:i*24;
  return new Vector3().fromBufferAttribute(a,j+6).lerp(new Vector3().fromBufferAttribute(a,j+18),.5);
 });
}
export function grip(o,rank,gun){
 const p=gun?new Vector3(-.368,rank===2?.982:1.044,.254):new Vector3(.394,.924,.247);
 const m=o.getObjectByName('PoseRig');
 if(m?.visible)p.applyMatrix4(m.skeleton.bones[gun?9:12].matrixWorld);
 return p.applyMatrix4(o.matrix);
}
