import {Quaternion} from 'three';
import {v,group,part,box,orb,lit} from './assets.js';

const zAxis=v(0,0,1),limit=32; // One slot per deposit, not per hand.
const place=(out,p)=>out.set(-p.x,p.y,p.z);
const square=(a,b)=>{const x=a.x-b.x,y=a.y-b.y,z=a.z-b.z;return x*x+y*y+z*z;};

// Segment/box separation in a displayed ship's frame, including the end caps.
function crosses(m,d,x,y,z,cy,cz){
  const u=m.y-cy,w=m.z-cz,a=Math.abs(d.x),b=Math.abs(d.y),c=Math.abs(d.z);
  return Math.abs(m.x)<=x+a&&Math.abs(u)<=y+b&&Math.abs(w)<=z+c&&
    Math.abs(u*d.z-w*d.y)<=y*c+z*b&&Math.abs(w*d.x-m.x*d.z)<=z*a+x*c&&Math.abs(m.x*d.y-u*d.x)<=x*b+y*a;
}
class Pose {
  constructor(){this.center=v();this.right=v();this.forward=v();this.up=v();this.mid=v();this.half=v();}
  set(s,root){
    const {center,right,forward,up}=this;
    // World X is reflected; the ship's starboard axis is local -X in Three.
    if(root){
      center.copy(root.position);right.set(-1,0,0).applyQuaternion(root.quaternion);
      up.set(0,1,0).applyQuaternion(root.quaternion);forward.set(0,0,1).applyQuaternion(root.quaternion);
    }else{
      place(center,s.p);up.copy(center).normalize();place(forward,s.f).normalize();
      right.crossVectors(forward,up).normalize();
    }
  }
  blocks(a,b,design){
    const {mid:m,half:d,right,up,forward,center}=this;
    m.addVectors(a,b).multiplyScalar(.5).sub(center);d.subVectors(a,b).multiplyScalar(.5);
    m.set(m.dot(right),m.dot(up),m.dot(forward));d.set(d.dot(right),d.dot(up),d.dot(forward));
    if(Math.abs(m.x)>6.65+Math.abs(d.x))return false;
    // Measured station envelopes: transom, stern, waist, narrowing bow and ram.
    return crosses(m,d,5.55,9.9,.7,4.1,-21.5)||crosses(m,d,6.65,9.9,7.1,4.1,-14)||
      crosses(m,d,6.25,4.45,7.2,-.8,0)||crosses(m,d,5.55,4.8,2.7,.1,9.5)||
      crosses(m,d,4.85,4.8,2.2,.1,14)||crosses(m,d,3.95,4.8,1.2,.1,17)||
      crosses(m,d,2.8,5.5,5,2.6,23)||(design===10&&crosses(m,d,5,5,3.4,6.3,31));
  }
}

// A thin hot lance disappears into a wider sleeve of coolant. The moving
// boundary is driven only by the replicated fraction, never by elapsed time.
class Rig {
  constructor(parent){
    const root=this.root=group(parent),stream=this.stream=group(root);
    const make=(name,shape,material)=>{const mesh=part(stream,shape,material,v(),v(1,1,1));mesh.name=name;return mesh;};
    this.arm=part(root,box,lit(0x304657,.15),v(),v(.29,.37,3.6));
    this.iron=lit(0x71ceff,2.8);this.gold=lit(0xffb83b,3.1);
    const white=lit(0xffefbf,4.2),cold=lit(0x3deae1,2.25);
    this.beam=make('Cutter',box,lit(0xff7b2e,3.7));
    this.sleeve=make('Quench',box,cold);
    this.front=make('Cooling front',orb,white);
    this.tip=make('Contact',orb,white);
    this.eye=make('Collector',orb,cold);
    this.motes=[];for(let i=0;i<4;i++)this.motes.push(make('Ore',box,this.iron));
  }
  draw(start,axis,length,right,side,n,clock){
    const {root,stream,arm,beam,sleeve,front,tip,eye}=this;
    root.visible=true;root.position.copy(start);stream.quaternion.setFromUnitVectors(zAxis,axis);
    arm.position.copy(right).multiplyScalar(-side*1.8);arm.quaternion.setFromUnitVectors(zAxis,right);
    const fraction=n.progress/n.duration,cooled=length*fraction,phase=(clock+(n.id%29)*.137)%1;
    const beat=.5+.5*Math.sin(phase*6*Math.PI),width=.12+.035*beat,glow=.81+.49*fraction+.26*beat;
    beam.position.z=length*.5;beam.scale.set(width,width,length);
    sleeve.position.z=cooled*.5;sleeve.scale.set(.2,.2,cooled);
    front.position.z=cooled;front.scale.set(.46,.46,Math.min(.9,length*.16));
    tip.position.z=length;tip.scale.set(glow,glow,glow*1.57);
    eye.scale.set(.74-.13*beat,.74-.13*beat,.86);
    // Parametric return paths instead of free particles: no tails on cancel or retarget.
    for(let i=0;i<4;i++){
      const m=this.motes[i],u=(phase+i*.25)%1,arc=Math.sin(Math.PI*u),angle=i*2.4+u*5.1;
      const r=Math.min(.93,length*.08)*arc,size=(.18+.065*fraction)*arc;
      m.material=n.gold?this.gold:this.iron;
      m.position.set(-Math.cos(angle)*r,Math.sin(angle)*r,length*(.98-.96*u));
      m.scale.set(size,size*.77,size*2.7);
    }
  }
}

// Exchange.Extract uses the sustain speed (<9), not the start speed (<=8).
// The mine command clears the hand before the next step clears ownership.
function miner(w,s,n,range){
  if(!n.id||!n.owner||n.cool!==0||!(n.progress>0&&n.progress<n.duration))return;
  for(let i=0;i<w.ships.length;i++){
    const a=w.ships[i];if(a.id!==n.owner)continue;
    if(a.docked||a.mode!==0||!(square(n.p,a.p)<=54*54&&square(a.p,s.p)<=range*range))return;
    const u=a.v;if(!(u.x*u.x+u.y*u.y+u.z*u.z<81))return;
    for(let j=0;j<w.people.length;j++){
      const h=w.people[j];if(h.ship===a.id&&h.mine===n.id&&h.hp>0)return a;
    }
    return;
  }
}

export class Cutter {
  constructor(scene){
    this.root=group(scene);this.resolve=null;this.lode=null;this.pool=[];this.used=0;this.clock=0;
    this.inverse=new Quaternion();
    this.ship=new Pose();this.other=new Pose();
    this.start=v();this.target=v();this.axis=v();
  }
  trim(count){
    for(let i=count;i<this.used;i++)this.pool[i].root.visible=false;
    this.used=count;
  }
  reset(){this.trim(0);this.clock=0;}
  draw(w,s,h,dt){
    if(h.room===0||h.room===5){this.reset();return;}
    this.clock=(this.clock+Math.min(.1,Math.max(0,dt))*.75)%1;
    // A bound fleet already excludes culled hulls, including low-detail ones.
    const range=this.resolve?1000:640,hideSelf=h.room===3||h.room===4;
    let count=0;
    for(let i=0;i<w.nodes.length&&count<limit;i++){
      const n=w.nodes[i],a=miner(w,s,n,range);if(!a||hideSelf&&a.id===s.id)continue;
      const root=this.resolve?.(a.id);if(this.resolve&&!root?.visible)continue;
      const rock=this.lode?.(n.id);if(this.lode&&!rock?.visible)continue;
      if(this.cut(w,a,n,root,rock,count))count++;
    }
    this.trim(count);
  }
  // A lode's scale describes its longest spike, not its surface. Pick the
  // support vertex in the requested direction, following the rotating seam.
  contact(rock){
    const p=rock.children[0].geometry.attributes.position.array;
    const d=this.axis.subVectors(this.target,rock.position).applyQuaternion(this.inverse.copy(rock.quaternion).invert());
    let max=-Infinity,best=0;
    for(let i=0;i<p.length;i+=3){
      const score=p[i]*d.x+p[i+1]*d.y+p[i+2]*d.z;
      if(score>max){max=score;best=i;}
    }
    this.target.fromArray(p,best).multiply(rock.scale).applyQuaternion(rock.quaternion).add(rock.position);
  }
  cut(w,s,n,root,rock,index){
    const {ship,other,start,target,axis}=this;ship.set(s,root);
    const {center,right,forward,up}=ship;
    if(rock)target.copy(rock.position);else place(target,n.p);
    axis.subVectors(target,center);
    const radius=rock?rock.scale.x:(5+.15*n.duration)*(1-.24*n.progress/n.duration);
    const x=axis.dot(right),side=x<0?-1:1,z=axis.dot(forward),y=axis.dot(up);
    const lift=Math.min(1,Math.max(0,(Math.abs(y)-8)/12)),rail=6.85+.65*lift,height=1.35+(y<0?-3:1)*lift;
    // For axial approaches, cut the exposed shoulder instead of aiming through
    // the keel. Run aft along the rail to clear the broad transom on stern cuts.
    const offset=Math.min(radius*.93,Math.max(0,rail-Math.abs(x)));
    const aft=Math.min(1,offset/4)*Math.min(1,Math.max(0,(-z-14)/10));
    // Slide clear if the near rail would be buried in a large overlapping lode.
    const gap=Math.sqrt(Math.max(0,(radius+1.5)**2-(Math.abs(x)-rail)**2-(y-height)**2));
    let station=Math.max(-7,Math.min(7,.3*z))-14.4*aft;
    station=z<0?Math.max(station,z+gap):Math.min(station,z-gap);
    start.copy(center).addScaledVector(right,side*rail).addScaledVector(up,height).addScaledVector(forward,station);
    axis.subVectors(target,start);if(!(axis.lengthSq()>radius*radius))return false;
    if(offset>0){
      axis.addScaledVector(right,-axis.dot(right)).normalize();
      target.addScaledVector(right,side*offset).addScaledVector(axis,-Math.sqrt(radius*radius-offset*offset));
    }else target.addScaledVector(axis.normalize(),-radius);
    if(rock){
      this.contact(rock);
      if(ship.blocks(start,target,s.design)){
        target.copy(rock.position).addScaledVector(right,side);
        this.contact(rock);
      }
    }
    if(ship.blocks(start,target,s.design))return false;
    for(let i=0;i<w.ships.length;i++){
      const a=w.ships[i];if(a.id===s.id||square(a.p,s.p)>110*110)continue;
      const t=this.resolve?.(a.id);if(this.resolve&&!t?.visible)continue;
      other.set(a,t);if(other.blocks(start,target,a.design))return false;
    }
    axis.subVectors(target,start);const length=axis.length();if(!(length>.3))return false;
    axis.divideScalar(length);
    const rig=this.pool[index]??=new Rig(this.root);
    rig.draw(start,axis,length,right,side,n,this.clock);
    return true;
  }
}
