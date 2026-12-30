import * as T from 'three';
import {sunward} from './firmament.js';

// Shipyard rail centres: x at z=.5 and 7.5, height, alternate x at z=-5.
const rails={2:[4.493,4.163,2.87,4.492],5:[4.072,3.796,2.77,4.201],10:[4.836,4.35,3.05,4.961],24:[4.71,4.433,3.22,4.757]};
const v=()=>new T.Vector3();
const cable=new T.Color(.05,1.05,.93),brass=new T.Color(.88,.38,.085),iron=new T.Color(.039,.066,.098);
const fire=new T.Color(2.2,.79,.085),spark=new T.Color(2.55,1.92,.95);
const segments=18;
// Match the managed float clock at pulse start/end, including long surrenders.
const f32=Math.fround,period=f32(2.45),travel=f32(.78),lag=f32(.075);
function ship(w,id){for(const s of w.ships)if(s.id===id)return s;}
function crossing(w,s,h){
  for(const p of w.people){
    if(!p.aboard||p.exiled||!(p.hp>0)||(p.ship!==s.id&&p.aboard!==s.id))continue;
    if(h.aboard&&(p.ship!==h.ship||p.aboard!==h.aboard))continue;
    const a=ship(w,p.ship),b=ship(w,p.aboard);
    if(!a||!b||a.docked||b.docked||a.mode!==0||!(b.mode===1||b.mode===2)||b.protection>0||(a.leader||a.id)===(b.leader||b.id))continue;
    const x=a.p.x-b.p.x,y=a.p.y-b.p.y,z=a.p.z-b.p.z;
    if(x*x+y*y+z*z<64*64)return p;
  }
}
class Pose {
  constructor(){this.center=v();this.right=v();this.up=v();this.forward=v();this.foot=v();this.eye=v();this.out=v();}
  set(s,resolve){
    const {center,right,up,forward}=this;
    this.design=s.design;this.rail=rails[s.design];
    if(resolve){
      const root=resolve(s.id);if(!root?.visible)return false;
      center.copy(root.position);right.set(-1,0,0).applyQuaternion(root.quaternion);
      up.set(0,1,0).applyQuaternion(root.quaternion);forward.set(0,0,1).applyQuaternion(root.quaternion);
    }else{
      center.set(-s.p.x,s.p.y,s.p.z);up.copy(center).normalize();forward.set(-s.f.x,s.f.y,s.f.z).normalize();
      right.crossVectors(forward,up).normalize(); // Starboard is local -X in Three.
    }
    return !!this.rail&&right.lengthSq()>.9;
  }
  mount(ray,lane,layout){
    // End-on, split across the bow or stream either side of the raised stern.
    // Broadside, the two mounts straddle the z=4 boarding position.
    const x=this.right.dot(ray),z=this.forward.dot(ray),axial=Math.abs(x)<(layout===2?3:10.5);
    const side=axial?lane*(z<0?-1:1):(x<0?-1:1),fore=axial?z>0:side*lane<0;
    const aft=axial&&!fore,wide=layout>0&&!axial&&!fore;
    this.out.copy(this.right).multiplyScalar(side);
    this.foot.copy(this.center).addScaledVector(this.up,this.rail[2])
      .addScaledVector(this.forward,fore?7.5:wide?-5:.5).addScaledVector(this.out,this.rail[fore?1:wide?3:0]);
    this.eye.copy(this.foot).addScaledVector(this.up,.19).addScaledVector(this.out,aft?1.52:1.11);
  }
  // Fit one smooth quadratic, not a kink at every obstacle. Each sample's lateral
  // shortfall divided by its parabolic weight is a lower bound on the bow needed.
  clearance(start,span,bend,scratch){
    scratch.subVectors(start,this.center);
    const x=this.out.dot(scratch),z=this.forward.dot(scratch),y=this.up.dot(scratch);
    const dx=this.out.dot(span),dz=this.forward.dot(span),dy=this.up.dot(span);
    const bx=this.out.dot(bend),bz=this.forward.dot(bend),by=this.up.dot(bend);
    let need=0;
    for(let i=0;i<=segments;i++){
      const t=i/segments,u=4*t*(1-t),station=z+dz*t+bz*u;
      if(station < -23 || station > (this.design===10?35:28))continue;
      const height=y+dy*t+by*u;
      let width=station< -9?6.72:this.rail[0]+.76-.101*Math.max(0,station-4);
      if(station>18)width=this.design===10?4.87:station>22?1.35:3.1;
      else if(height>4.25)width=8.4;
      else if(height<-.98&&this.design===2)width=11.45;
      else if(height<2.12)width=Math.max(width,6.55-.114*Math.max(0,station));
      need=Math.max(need,(width-(x+dx*t+bx*u))/Math.max(.001,u));
    }
    return need;
  }
}
class Batch {
  constructor(scene){
    const g=new T.BufferGeometry();
    for(const name of ['position','color'])g.setAttribute(name,new T.BufferAttribute(new Float32Array(2048*3),3).setUsage(T.DynamicDrawUsage));
    this.mesh=new T.Mesh(g,new T.MeshBasicMaterial({vertexColors:true}));
    this.mesh.name='Boarding / grapnels';this.mesh.frustumCulled=false;scene.add(this.mesh);
    this.radial=v();this.normal=v();this.x=[v(),v(),v(),v()];this.y=[v(),v(),v(),v()];
    this.start=v();this.end=v();this.pin=v();this.bend=v();this.span=v();
  }
  rod(a,b,up,r,s,tint){
    const {radial,normal,x,y}=this;
    normal.subVectors(b,a);radial.crossVectors(up,normal).normalize();normal.crossVectors(normal,radial).normalize();
    for(let k=0;k<4;k++){
      const n=k%2?normal:radial,sign=k<2?1:-1;
      x[k].copy(a).addScaledVector(n,sign*r);y[k].copy(b).addScaledVector(n,sign*s);
    }
    // Light the metal from the same solar disk as the hulls. Keep a cool floor
    // on the shadowed side of the cord so it reads even over the night sky.
    const {position,color}=this.mesh.geometry.attributes;
    const east=radial.dot(sunward),north=normal.dot(sunward);
    for(let k=0;k<4;k++){
      const j=(k+1)%4,i=this.count;
      const lit=Math.max(0,((k===0||k===3?east:-east)+(k<2?north:-north))*Math.SQRT1_2);
      const gain=tint===cable?.4+.78*lit:tint===brass||tint===iron?.115+1.32*lit: .84+.2*lit;
      x[k].toArray(position.array,3*i);x[j].toArray(position.array,3*i+3);y[j].toArray(position.array,3*i+6);
      x[k].toArray(position.array,3*i+9);y[j].toArray(position.array,3*i+12);y[k].toArray(position.array,3*i+15);
      for(let n=i;n<i+6;n++)color.setXYZ(n,tint.r*gain,tint.g*gain,tint.b*gain);
      this.count+=6;
    }
  }
  fitting(p,hook){
    const {start:a,end:b,pin}=this,{foot,eye,forward,up,out}=p;
    // Tapered iron sheave, two brass collars and a small running light.
    this.rod(foot,eye,up,.28,.14,iron);
    this.rod(a.lerpVectors(foot,eye,.07),b.lerpVectors(foot,eye,.29),up,.31,.29,brass);
    this.rod(a.lerpVectors(foot,eye,.59),b.lerpVectors(foot,eye,.77),up,.245,.22,cable);
    this.rod(a.lerpVectors(foot,eye,.84),b.copy(eye).addScaledVector(out,.12),up,.225,.095,brass);
    if(!hook)return;
    // Flukes fold back over the prize's gunwale, leaving the walking lane clear.
    for(let side=-1;side<=1;side+=2){
      a.copy(foot).addScaledVector(forward,.43*side).addScaledVector(up,.22);
      this.rod(eye,a,up,.085,.135,brass);
      b.copy(a).addScaledVector(out,-.31).addScaledVector(up,-.43).addScaledVector(forward,-.1*side);
      this.rod(a,b,forward,.155,0,brass);
      pin.copy(a).addScaledVector(up,.13);
      this.rod(b.copy(a).addScaledVector(up,-.12),pin,forward,.196,.183,iron);
      this.rod(pin,b.copy(a).addScaledVector(up,.222),forward,.183,0,brass);
    }
  }
  point(out,a,t){return out.copy(a.eye).addScaledVector(this.span,t).addScaledVector(this.bend,4*t*(1-t));}
  line(a,b,phase){
    const {span,bend,start,end}=this;span.subVectors(b.eye,a.eye);const length=span.length();
    bend.copy(a.up).multiplyScalar(-Math.min(.94,length*.031));
    for(let pass=0;pass<2;pass++){
      const left=a.clearance(a.eye,span,bend,start),right=b.clearance(a.eye,span,bend,start);
      if(left+right<.001)break;
      bend.addScaledVector(a.out,left).addScaledVector(b.out,right);
      if(bend.lengthSq()>49)return false;
    }
    if(a.clearance(a.eye,span,bend,start)+b.clearance(a.eye,span,bend,start)>.02)return false;
    start.copy(a.eye);
    for(let i=1;i<=segments;i++){
      this.point(end,a,i/segments);this.rod(start,end,a.up,.102,.102,cable);start.copy(end);
    }
    this.fitting(a,false);this.fitting(b,true);
    if(phase<=0||phase>=1)return true;
    // A short, gold, spear-shaped packet. Its tail and point stay on the same curve.
    const unit=Math.min(.06,1/length),t=2*unit+(1-4*unit)*phase;
    const r=.37*Math.min(1,phase*9,(1-phase)*9);
    this.point(start,a,t-1.95*unit);this.point(end,a,t-.6*unit);this.rod(start,end,a.up,.09,r*.53,fire);
    this.point(start,a,t-.38*unit);this.point(end,a,t);this.rod(start,end,a.up,.1,r,spark);
    this.point(start,a,t+unit);this.rod(end,start,a.up,r,.085,fire);
    return true;
  }
  flush(){
    const g=this.mesh.geometry;this.mesh.visible=this.count>0;g.setDrawRange(0,this.count);
    for(const attr of [g.attributes.position,g.attributes.color]){
      attr.clearUpdateRanges();attr.addUpdateRange(0,this.count*3);attr.needsUpdate=true;
    }
  }
  hide(){this.count=0;this.mesh.visible=false;this.mesh.geometry.setDrawRange(0,0);}
  dispose(){this.hide();this.mesh.removeFromParent();this.mesh.geometry.dispose();this.mesh.material.dispose();}
}
export class Grapnels {
  constructor(scene){
    this.scene=scene;this.resolve=null;this.batch=null;this.a=new Pose();this.b=new Pose();this.delta=v();this.up=v();
    this.from=this.to=this.clock=0;
  }
  reset(){this.batch?.dispose();this.batch=null;this.from=this.to=this.clock=0;}
  draw(w,s,h,dt){
    const {a,b,delta,up}=this;
    const p=!s.docked&&h.hp>0&&!h.exiled&&(h.room===1||h.room===2||h.room===6)&&crossing(w,s,h);
    if(!p||!a.set(ship(w,p.ship),this.resolve)||!b.set(ship(w,p.aboard),this.resolve)||
      !(delta.subVectors(b.center,a.center).lengthSq()>20*20&&delta.lengthSq()<70*70&&
        Math.abs(delta.dot(up.addVectors(a.up,b.up).normalize()))<delta.length()*.45)){
      this.batch?.hide();
      this.from=this.to=this.clock=0;return;
    }
    if(this.from!==p.ship||this.to!==p.aboard)this.clock=0;
    this.from=p.ship;this.to=p.aboard;
    const step=f32(Math.min(.15,Math.max(0,dt)));
    this.clock=f32(f32(this.clock+step)%period);
    const batch=this.batch??=new Batch(this.scene);
    // Try the wider set of rail sockets for oblique approaches. Never draw a
    // partial pair or thread a line through overlapping ships.
    for(let layout=0;layout<3;layout++){
      batch.count=0;
      for(let lane=-1;lane<=1;lane+=2){
        delta.subVectors(b.center,a.center);a.mount(delta,lane,layout);b.mount(delta.negate(),-lane,layout);
        const phase=f32(f32(this.clock-(lane>0?lag:0))/travel);
        if(!batch.line(a,b,phase))break;
        if(lane>0){batch.flush();return;}
      }
    }
    batch.hide();
  }
}
