// Sample both actual generated cable spines in ship space for the SCF2/GLB sweep.
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Grapnels} from '../../Playtest/src/grapnels.js';
const scene=new T.Scene(),fx=new Grapnels(scene);
const a={id:61,mode:0},b={id:96,mode:1},h={ship:61,hp:240,aboard:96,room:6};
const w={frame:22,ships:[a,b],people:[h]};
function pose(s,x,y,z,yaw){
 const up=new T.Vector3(x,y,z).normalize(),f=new T.Vector3(Math.sin(yaw),0,Math.cos(yaw)).projectOnPlane(up).normalize();
 s.p={x,y,z};s.f={x:f.x,y:f.y,z:f.z};
 const right=new T.Vector3().crossVectors(up,f).normalize();
 return new T.Matrix4().makeBasis(right,up,f).setPosition(x,y,z).invert();
}
const angles=[0,12,30,60,90,120,150,168,180,210,270,325];
const variants=[2,5,10,24];
for(const [distance,rise] of [[48,0],[32,0],[55,7],[44,-6],[24,0]])for(let i=0;i<angles.length;i++)for(let j=0;j<angles.length;j++){
 const k=(i+j)%4;a.design=variants[k];b.design=variants[(k+1+j%3)%4];
 const A=pose(a,0,1250,0,angles[i]*Math.PI/180),B=pose(b,0,Math.sqrt(1250**2-distance**2)+rise,distance,angles[j]*Math.PI/180);
 fx.draw(w,b,h,0);
 if(!scene.children[0]?.visible){console.log(JSON.stringify({distance,rise,i:angles[i],j:angles[j],skip:true}));continue;}
 const g=scene.children[0].geometry,xyz=g.attributes.position,lines=[];
 const rods=g.drawRange.count/48,steps=rods-16; // Four source and twelve target fittings; no pulse at t=0.
 function mid(l,r){
   const point=new T.Vector3().fromBufferAttribute(xyz,l).lerp(new T.Vector3().fromBufferAttribute(xyz,r),.5);point.x*=-1;return point;
 }
 for(let lane=0;lane<2;lane++){
   const line=[];
   for(let p=0;p<steps;p++){
     const index=(lane*rods+p)*24;
     if(!p)line.push(mid(index,index+12));
     line.push(mid(index+5,index+17));
   }
   for(const [s,t] of [[a,A],[b,B]]){
     const points=line.map(pt=>pt.clone().applyMatrix4(t).toArray());
     if(s===b)points.reverse();
     lines.push({hull:s.design,points});
   }
 }
 console.log(JSON.stringify({distance,rise,i:angles[i],j:angles[j],lines}));
}
fx.reset();
