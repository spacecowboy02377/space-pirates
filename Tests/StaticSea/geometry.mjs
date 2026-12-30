import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {v,point} from '../../Playtest/src/assets.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {rad,angle} from './sky.mjs';

const W=1920,H=1080;
export const diff=(a,b)=>a.clone().sub(b);
export const unit=a=>a.clone().normalize();
const cross=(a,b)=>v().crossVectors(a,b).normalize();
export const altitude=(axis,up)=>Math.asin(Math.min(1,Math.max(-1,axis.dot(up))))/rad;
export const shadow=(axis,up)=>axis.clone().negate().projectOnPlane(up).normalize();
export const bearing=(dir,right,fwd)=>Math.atan2(dir.dot(right),dir.dot(fwd))/rad;
export const dist=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y);
export const matrix=(b,i)=>new T.Matrix3().fromArray(b,i);

// Independent, top-origin pinhole. Never use Three's projection matrix to compute both sides.
export function view(eye,forward,right,fov,vertical=cross(forward,right)){
  const axis=unit(forward),side=unit(right),up=unit(vertical),focal=H/2/Math.tan(fov*rad/2);
  assert(angle(cross(axis,side),up)<.0001 && Math.abs(axis.dot(side))<1e-6,'invalid view basis');
  const project=ray=>{
    const d=axis.dot(ray),x=W/2+focal*side.dot(ray)/d,y=H/2-focal*up.dot(ray)/d;
    return {x,y,visible:d>0&&x>=0&&x<W&&y>=0&&y<H};
  };
  return {eye,axis,side,up,fov,project,focal};
}

export function flightView(system){
  const canvas=Object.assign(new EventTarget(),{setPointerCapture(){}}),scope={getContext:()=>({setTransform(){}})};
  const o=new Ocean(canvas,scope,1);o.reset();
  o.system=system;
  const tiers=[0,2,1].map(tier=>{
    o.quality(tier);
    return {tier,frame:o.r.shadowMap.enabled,caster:system.sun.castShadow,rim:system.rim.castShadow,
            resolution:system.sun.shadow.mapSize.toArray()};
  });
  const camera=o.camera,defaults=[o.az,o.el,o.zoom];
  const limits=[];
  canvas.onpointerdown({button:2,clientX:0,clientY:0});
  for(const i of [0,1]){
    const delta=i?10000:-10000;
    canvas.onpointermove({clientX:0,clientY:delta});
    canvas.onwheel({deltaY:delta,preventDefault(){}});
    limits[i]=o.el;limits[i+2]=o.zoom;
  }
  canvas.onpointerup();o.reset();
  const vessel=()=>Object.assign(Object.create(Vessel.prototype),{next:v(),axis:new T.Matrix4(),rotation:new T.Quaternion(),root:new T.Group(),dispose(){}});
  const boat=vessel(),other=vessel();
  o.fleet.set(1,boat);o.hand={room:1,id:1,slot:0};o.market={visible:false};o.cabin={visible:false};
  // Observe the supplied roll hint before Three computes a basis; never replace its math.
  let rollHint;
  const lookAt=o.look.lookAt;
  o.look.lookAt=function(eye,at,up){rollHint=point(up);return lookAt.call(this,eye,at,up);};
  function settle(craft){
    craft.root.position.copy(craft.next);craft.root.quaternion.copy(craft.rotation);
  }
  function snap(s,packet){
    boat.snap(s);settle(boat);o.packet=packet;o.s=s;
  }
  function tracked({home,other:target,ui,slot}){
    // Empty hulls avoid art loading. Let Ocean.snapshot decide which roots survive culling.
    boat.design=home.design;other.design=target.design;o.fleet.set(target.id,other);
    o.hand.slot=slot;o.hand.room=ui.room;o.fx={sync(){}};
    o.snapshot({ui,world:{ships:[home,target],people:[]}},home,o.hand);
    for(const craft of o.fleet.values())settle(craft);
    return {drawn:o.fleet.has(target.id),goal:point(o.targetPoint(ui.room!==1))};
  }
  function observe([az,el,zoom]=defaults,track=false,room=1,settle=true){
    if(settle)o.lastRoom=-1;
    o.hand.room=room;o.az=az;o.el=el;if(zoom!==undefined)o.zoom=zoom;
    o.observe(1/30,track);
    const dir=(x,y,z)=>point(v(x,y,z).applyQuaternion(camera.quaternion));
    const result=view(point(camera.position),dir(0,0,-1),dir(1,0,0),camera.fov,dir(0,1,0));
    result.zoom=o.zoom;result.rollHint=rollHint;
    // Freeze the real matrix while the next view reuses the same camera.
    const clip=camera.projectionMatrix.clone().multiply(camera.matrixWorldInverse);
    result.projectWorld=p=>{
      const a=point(p).applyMatrix4(clip);
      return {x:W/2*(1+a.x),y:H/2*(1-a.y),visible:Math.abs(a.x)<1&&Math.abs(a.y)<1&&Math.abs(a.z)<1};
    };
    return result;
  }
  return {snap,tracked,observe,boat,camera,defaults,limits,tiers};
}

export function horizon(camera,r){
  const {eye,axis,up,focal}=camera;
  const dip=Math.acos(r/eye.length())/rad;
  const tilt=Math.atan2(-axis.dot(eye),up.dot(eye))/rad;
  const vertical=tilt-dip;
  const tangent=unit(axis.clone().addScaledVector(up,Math.tan(vertical*rad)));
  assert(Math.abs(v().crossVectors(eye,tangent).length()-r)<.001,'reconstructed horizon must graze Earth');
  return {dip,tilt,y:H/2-focal*Math.tan(vertical*rad)};
}
export function hit(eye,ray,r){
  const b=eye.dot(ray),disc=b*b-eye.lengthSq()+r*r;
  return b<0&&disc>=0?-b-Math.sqrt(disc):Infinity;
}
export function skySeen(cam,dir,earth,moon,lunarRadius){
  const screen=cam.project(dir);
  screen.visible=screen.visible&&hit(cam.eye,dir,earth)===Infinity&&hit(diff(cam.eye,moon),dir,lunarRadius)===Infinity;
  return screen;
}
export function moonSeen(cam,moon,earth){
  const delta=diff(moon,cam.eye),dir=unit(delta),screen=cam.project(delta);
  screen.visible=screen.visible&&hit(cam.eye,dir,earth)>delta.length();
  return screen;
}

// Independent bisection of the boom, not the runtime's quadratic or a copied camera expression.
export function floorBound(orbit,limits,shell){
  const [low,high,,zoom]=limits,base=orbit.floor+3.9,safe=shell+.5;
  const radius=z=>Math.hypot(base+z*Math.sin(low*rad),z*Math.cos(low*rad));
  assert(low>-90&&high<90&&-base*Math.sin(low*rad)>zoom&&radius(zoom)<orbit.earth,'floor stress no longer reaches Earth');
  let lo=0,hi=zoom;
  for(let i=0;i<48;i++){
    const z=(lo+hi)/2;
    if(radius(z)>safe)lo=z;else hi=z;
  }
  return {safe,boom:lo,unclamped:radius(zoom),restored:zoom};
}

// Use the emitted arrays, never reconstruct the Unity mesh from its intended formula.
export function globes(mesh,geometry){
  const {position,uv,normal}=geometry.attributes;
  const markers=[[0,.5],[.25,1],[.25,.5],[.5,.5],[.75,.5],[1,.5],[.375,.75],[.625,.25]];
  function inspect(count,vertex){
    let maxUV=0,maxNormal=0;
    const points=Array(markers.length).fill(null);
    for(let i=0;i<count;i++){
      const [p,n,u,t]=vertex(i);
      assert(u>=-.01&&u<=1.01&&t>=0&&t<=1&&Math.abs(p.length()-1)<1e-5,'invalid globe');
      const a=2*Math.PI*u,b=(t-.5)*Math.PI;
      maxUV=Math.max(maxUV,angle(p,v(Math.cos(a)*Math.cos(b),Math.sin(b),Math.sin(a)*Math.cos(b))));
      maxNormal=Math.max(maxNormal,angle(p,n));
      for(const [j,[x,y]] of markers.entries())if(t===y&&(u===x||t===1))points[j]=p;
    }
    assert(points.every(Boolean),'globe landmarks unavailable');
    return {count,maxUV,maxNormal,points};
  }
  const unity=inspect(mesh.length/8,i=>[v().fromArray(mesh,i*8),v().fromArray(mesh,i*8+3),mesh[i*8+6],mesh[i*8+7]]);
  const flight=inspect(position.count,i=>[point(v().fromBufferAttribute(position,i)),point(v().fromBufferAttribute(normal,i)),uv.getX(i),uv.getY(i)]);
  return {unity,flight};
}
export const parity=m=>Math.sign(cross(m[0],m[1]).dot(m[2]));
export const unityFeatures=(mesh,m)=>mesh.unity.points.map(x=>x.clone().applyMatrix3(m));
export const flightFeatures=(mesh,q)=>mesh.flight.points.map(x=>point(point(x).applyQuaternion(q)));

// Per-pose matrix and ray consistency. Independent shader taps are measured in GlobeFit/reflection.
export function reflection(boat,camera,system,shine,up,f,r,impact){
  const p=boat.root.position,uv=shine.uniforms,ratio=impact*r/p.length();
  const wanted=point(up).multiplyScalar(-Math.sqrt(1-ratio*ratio)).addScaledVector(point(f),ratio);
  const incident=unit(diff(p,camera.position)),n=unit(diff(wanted,incident));
  const ray=incident.transformDirection(camera.matrixWorldInverse).reflect(n.transformDirection(camera.matrixWorldInverse))
    .transformDirection(camera.matrixWorld);
  const ground=unit(p.clone().addScaledVector(ray,hit(p,ray,r)));
  const weather=unit(p.clone().addScaledVector(ray,hit(p,ray,system.clouds.scale.x)));
  const recover=(x,basis,body)=>x.clone().applyMatrix3(basis.value).applyQuaternion(body.quaternion);
  return {direction:angle(wanted,ray),ground:angle(ground,recover(ground,uv.terraAxis,system.earth)),
    cloud:angle(weather,recover(weather,uv.weatherAxis,system.clouds)),oldHit:angle(weather,ground),
    hit:point(ground).multiplyScalar(r),lightError:Math.abs(uv.lightAxis.value.dot(ground)-unit(diff(system.sun.position,system.sun.target.position)).dot(ground))};
}
