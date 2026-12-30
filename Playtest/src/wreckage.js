import * as T from 'three';

// Debris owns the flash. Sections and joint plates use the same release sample.
// Use simulation axes (X starboard) all the way to the vertex upload.
const BANKS=3,PIECES=20,QUADS=BANKS*PIECES*19,WIDTH=256,HEIGHT=32,GAIN=4,RANGE=510;
const {min,max,sin,cos,abs}=Math;
const sat=x=>min(1,max(0,x));
const vec=()=>new T.Vector3();
const sun=new T.Vector3(-.407844,.835583,-.368054);
const distance2=(a,b)=>(a.x-b.x)**2+(a.y-b.y)**2+(a.z-b.z)**2;

// Navigate clears velocity on the tick AFTER a split. Prefer the hit sample
// (even a true stop), otherwise use only this hull's recent live velocity.
function release(w,s,prior,after=0){
  const events=w.events??[];
  let start=-1;
  for(let i=events.length-1;i>=0;i--){
    const e=events[i];
    if(e.ship===s.id&&e.kind==='explosion'){if(e.id>after)start=e.frame;break;}
  }
  // A full signal ring may have evicted the event. Step already subtracted
  // one wreck tick on the hit frame. Never replay a cold viewer's old blast.
  if(start<0&&prior&&events.length===24)start=w.frame-max(0,Math.round((30-s.wreck)*30)-1);
  if(start<0||start>w.frame||w.frame-start>12)return null;
  const v=s.v;
  return {start,velocity:prior&&start<w.frame&&!v.x&&!v.y&&!v.z?prior:v};
}
const advance=(age,dt,elapsed)=>max(age+max(0,dt),elapsed);

// This clock outlives all three short-lived plate slots and every rig swap.
// It owns no scene handles. The navigation/camera root must not follow it.
export class WreckWitness {
  constructor(s){
    this.id=s.id;this.design=s.design;this.frame=this.live=this.start=-1;
    this.velocity=vec();this.center=vec();this.cuts={holes:[]};
  }
  // OnLoss clears jobs. Keep only witnessed sail contacts, never workers,
  // geometry or tier-specific anchors. A repair removes its contact.
  remember(w){
    const holes=this.cuts.holes;let i=0;
    for(const b of w.holes)if(b.ship===this.id&&b.zone>=5){
      if(holes[i]?.id!==b.id)holes[i]={id:b.id,ship:this.id,zone:b.zone,loss:b.loss,at:{...b.at}};
      i++;
    }
    holes.length=i;
  }
  sample(w,s,dt){
    this.frame=w.frame;
    if(s.mode!==3||s.wreck<=0){
      this.start=-1;this.live=s.mode===3||s.mode===4?-1:w.frame;
      if(this.live>=0){this.velocity.copy(s.v);this.remember(w);}
      else if(s.wreck<=0)this.cuts.holes.length=0;
      return null;
    }
    if(this.start<0){
      const recent=this.live>=0&&w.frame>=this.live&&w.frame-this.live<=12;
      const hit=release(w,s,recent?this.velocity:null);
      this.start=hit?.start??w.frame;this.age=(w.frame-this.start)/30;
      if(hit)this.velocity.copy(hit.velocity);else this.velocity.setScalar(0);
    }else{
      const elapsed=(w.frame-this.start)/30;
      // Bridge one 10 Hz packet, not an unbounded disconnect.
      this.age=min(elapsed+.1,advance(this.age,dt,elapsed));
    }
    return this.center.copy(s.p).addScaledVector(this.velocity,this.age);
  }
}

// Steel, brass, cooling cut and the four shell paints along U. V is opacity.
function palette(){
  const rgba=new Uint8Array(WIDTH*HEIGHT*4);
  const paint=[[.888,.791,.701],[.095,.082,.150],[.009,.053,.127],[.558,.008,.037]];
  for(let x=0;x<WIDTH;x++){
    const t=(x%32)/31,h=(x-64)/63;
    const [r,g,b]=x>=128?paint[(x-128)>>5].map((v,i)=>v*t+(i===2?.024:.016)):
      x<32?[.016+.25*t,.016+.34*t,.032+.49*t]:
      x<64?[.075+1.23*t,.034+.61*t,.016+.16*t]:
      [.035+3.96*sat(h*1.5),.016+2.15*h*h*h,.012+.83*h**7];
    for(let y=0;y<HEIGHT;y++){
      let n=(y*WIDTH+x)*4;
      rgba[n++]=255*r/GAIN;rgba[n++]=255*g/GAIN;rgba[n++]=255*b/GAIN;rgba[n]=255*y/(HEIGHT-1);
    }
  }
  const map=new T.DataTexture(rgba,WIDTH,HEIGHT);
  map.magFilter=map.minFilter=T.LinearFilter;map.needsUpdate=true;return map;
}

class HullBreak {
  constructor(){
    this.ship=0;this.bow=vec();this.center=vec();this.side=vec();this.up=vec();
    this.parts=Array.from({length:PIECES},()=>({origin:vec(),velocity:vec(),axis:vec(),tangent:vec(),outward:vec()}));
  }
  release(s,inherited,start,now){
    this.ship=s.id;this.frame=start;this.age=(now-start)/30;
    const center=this.center.copy(s.p),bow=this.bow.copy(s.f),up=this.up.copy(center).normalize();
    const side=this.side.crossVectors(up,bow).normalize(),phase=(s.id%113)*.61+(start%103)*.19;
    // Paired impulses conserve momentum. Skin and stringers start on the
    // actual bow and stern joints (z=+/-7 m), not in a ball at the origin.
    for(let i=0;i<PIECES;i++){
      const p=this.parts[i],k=i>>1,plate=k<4,rib=k>=4&&k<7;
      const sign=i%2?-1:1,a=phase+k*2.39996,c=cos(a)*sign,d=sin(a)*sign;
      const q=.5+.5*sin(phase+5.13*k),seam=k%2?-1:1;
      const n=p.outward.copy(side).multiplyScalar(c).addScaledVector(up,d);
      const t=p.tangent.copy(up).multiplyScalar(c).addScaledVector(side,-d);
      const speed=plate?4.3+2.3*q:rib?6+3*q:10+5*q;
      p.origin.copy(center).addScaledVector(side,c*4.5).addScaledVector(up,d*3.45-.47).addScaledVector(bow,7*seam);
      p.velocity.copy(n).addScaledVector(t,.32*sin(2*a)).addScaledVector(bow,sign*(.61*q-.33)).multiplyScalar(speed).add(inherited);
      p.axis.copy(t).multiplyScalar(.67+.25*q).addScaledVector(bow,cos(i*3.4)).addScaledVector(n,sin(i*2.7)).normalize();
      p.spin=sign*(plate?.87+.8*q:rib?1.7+1.3*q:3.5+2*q);
      p.width=plate?.78+.5*q:rib?.19+.09*q:.23+.18*q;
      p.length=plate?1.3+.53*q:rib?1.56+.64*q:.38+.44*q;
      p.life=plate?3.68+.72*q:rib?2.82+.7*q:1.56+.95*q;
      p.burn=plate?1.96+.7*q:rib?1.52+.76*q:1.15+.62*q;
      p.tear=.42*sin(phase+1.92*i);
      p.paint=plate?(s.design===2?128:s.design===5?160:s.design===10?192:224):0;
    }
  }
}

export class Wreckage {
  constructor(scene){
    this.witnesses=new Map();
    this.pool=Array.from({length:BANKS},()=>new HullBreak());
    this.previous=Array.from({length:12},()=>({id:0,velocity:vec()})); // World.HasFreeHull
    this.center=vec();this.x=vec();this.y=vec();this.z=vec();this.plume=vec();this.cross=vec();
    this.corners=Array.from({length:12},vec);
    this.positions={start:0,count:0};this.coords={start:0,count:0};
    const g=new T.BufferGeometry(),idx=new Uint16Array(QUADS*6);
    this.pos=new T.BufferAttribute(new Float32Array(QUADS*12),3).setUsage(T.DynamicDrawUsage);
    this.uv=new T.BufferAttribute(new Float32Array(QUADS*8),2).setUsage(T.DynamicDrawUsage);
    for(let i=0,j=0;i<QUADS*4;i+=4){idx[j++]=i;idx[j++]=i+1;idx[j++]=i+2;idx[j++]=i;idx[j++]=i+2;idx[j++]=i+3;}
    g.setAttribute('position',this.pos);g.setAttribute('uv',this.uv);g.setIndex(new T.BufferAttribute(idx,1));
    const m=new T.MeshBasicMaterial({map:palette(),transparent:true,depthWrite:false,side:T.DoubleSide});
    m.forceSinglePass=true;m.color.setScalar(GAIN);
    this.mesh=new T.Mesh(g,m);this.mesh.name='Wreckage / frame joints';this.mesh.renderOrder=4;
    this.mesh.frustumCulled=false;scene.add(this.mesh);this.reset();
  }
  reset(){
    this.witnesses.clear();
    this.frame=-1;this.count=this.lastEvent=this.samples=0;
    for(const b of this.pool)b.ship=0;
    this.mesh.visible=false;this.mesh.geometry.setDrawRange(0,0);
  }
  dispose(){
    this.reset();this.mesh.removeFromParent();this.mesh.geometry.dispose();
    this.mesh.material.map.dispose();this.mesh.material.dispose();
  }
  // A full range cull destroys Vessel and all GPU resources. A return is
  // not a new launch: keep just the per-voyage contact and release numbers.
  witness(s){
    let h=this.witnesses.get(s.id);
    if(h?.design!==s.design)this.witnesses.set(s.id,h=new WreckWitness(s));
    return h;
  }
  observe(w,viewer,exterior){
    const tail=w.events.length?w.events[w.events.length-1].id:0;
    if(w.frame<this.frame||w.frame===this.frame&&tail<=this.lastEvent)return;
    for(const h of this.witnesses.values()){
      let hull;for(const s of w.ships)if(s.id===h.id){hull=s;break;}
      if(!hull||hull.design!==h.design||(hull.mode===3||hull.mode===4)&&hull.wreck<=0)this.witnesses.delete(h.id);
      else if(h.frame!==w.frame)h.sample(w,hull,0);
    }
    for(const s of w.ships){
      if(!exterior||s.mode!==3||s.wreck<29.5||distance2(s.p,viewer.p)>RANGE*RANGE)continue;
      let prior=null;
      if(w.frame-this.frame<=12)for(let i=0;i<this.samples;i++)if(this.previous[i].id===s.id){
        prior=this.previous[i].velocity;break;
      }
      const hit=release(w,s,prior,this.lastEvent);if(!hit)continue;
      let slot=null;
      for(const b of this.pool){
        if(!b.ship){slot=b;break;}
        if(b.ship!==viewer.id&&(!slot||b.age>slot.age))slot=b;
      }
      slot?.release(s,hit.velocity,hit.start,w.frame);
    }
    this.frame=w.frame;this.lastEvent=max(this.lastEvent,tail);this.samples=0;
    for(const s of w.ships)if(s.mode!==3&&s.mode!==4&&this.samples<this.previous.length){
      const prior=this.previous[this.samples++];prior.id=s.id;prior.velocity.copy(s.v);
    }
  }
  rotate(out,v,axis,c,d){
    return out.copy(v).multiplyScalar(c).addScaledVector(this.cross.crossVectors(axis,v),d).addScaledVector(axis,axis.dot(v)*(1-c));
  }
  at(out,a,b,c){
    return out.copy(this.center).addScaledVector(this.x,a).addScaledVector(this.y,b).addScaledVector(this.z,c);
  }
  put(p,key,alpha){
    this.pos.setXYZ(this.count,-p.x,p.y,p.z);
    this.uv.setXY(this.count++,(key+.5)/WIDTH,(alpha*(HEIGHT-1)+.5)/HEIGHT);
  }
  quad(a,b,c,d,k,l,opacity,end){
    this.put(a,k,opacity);this.put(b,k,opacity);this.put(c,l,end);this.put(d,l,end);
  }
  piece(p,bow,age){
    const angle=p.spin*age,c=cos(angle),d=sin(angle);
    this.center.copy(p.origin).addScaledVector(p.velocity,age);
    const x=this.rotate(this.x,p.tangent,p.axis,c,d).multiplyScalar(p.width);
    const y=this.rotate(this.y,bow,p.axis,c,d).multiplyScalar(p.length);
    const z=this.rotate(this.z,p.outward,p.axis,c,d),light=abs(z.dot(sun));z.multiplyScalar(p.width);
    const glint=light**3,alpha=sat((p.life-age)*1.36),heat=sat(1-age/p.burn),crease=p.tear;
    const [a,l,b,e,f,k,g,j,u,v,r,t]=this.corners;
    // Folded metal, rolled rails, surviving paint and three rivet heads.
    this.at(a,-.74+crease,-1,0);this.at(l,-.48,-.91,.19);
    this.at(b,.38,-1+crease,.15);this.at(e,1,-.57,-.08);
    this.at(f,-1,.73+crease,-.16);this.at(k,-.55,.39-crease*.31,.28);
    this.at(g,.18+crease,.98,.17);this.at(j,.81,.55-crease,.02);
    this.quad(a,l,k,f,13+17*glint,1+3*light,alpha,alpha);
    this.quad(l,b,g,k,p.paint+4+23*glint,p.paint+1+5*light,alpha,alpha);
    this.quad(b,e,j,g,2+13*light,1+3*glint,alpha,alpha);
    this.quad(a,f,u.copy(f).addScaledVector(z,-.14),v.copy(a).addScaledVector(z,-.14),11+18*light,2,alpha,alpha);
    this.quad(e,j,u.copy(j).addScaledVector(z,-.18),v.copy(e).addScaledVector(z,-.18),33+14*glint,32,alpha,alpha);
    this.quad(u.copy(l).addScaledVector(x,-.08),v.copy(l).addScaledVector(x,.08),
      r.copy(k).addScaledVector(x,.08),t.copy(k).addScaledVector(x,-.08),36+16*glint,33,alpha,alpha);
    this.quad(u.copy(b).addScaledVector(x,-.027),v.copy(b).addScaledVector(x,.027),
      r.copy(g).addScaledVector(x,.027),t.copy(g).addScaledVector(x,-.027),48+14*glint,35,alpha,alpha);
    if(p.paint)for(let i=0;i<3;i++){
      const stud=this.cross.lerpVectors(l,k,.15+.27*i);
      this.quad(u.copy(stud).addScaledVector(x,-.057).addScaledVector(y,-.036),v.copy(stud).addScaledVector(x,.057).addScaledVector(y,-.036),
        r.copy(stud).addScaledVector(x,.057).addScaledVector(y,.036),t.copy(stud).addScaledVector(x,-.057).addScaledVector(y,.036),1,19+11*light,alpha,alpha);
    }
    // Follow each tooth, not a straight line across the missing metal.
    this.plume.copy(y).multiplyScalar(.34).addScaledVector(p.outward,-.55-p.width).multiplyScalar(heat);
    this.cut(f,k,heat,alpha,.47);this.cut(k,g,heat*.83,alpha,1);this.cut(g,j,heat,alpha,.61);
  }
  cut(a,b,heat,alpha,reach){
    const rim=.048+.072*heat,hot=64+63*heat,u=this.corners[8],v=this.corners[9];
    this.quad(u.copy(a).addScaledVector(this.y,-rim),v.copy(b).addScaledVector(this.y,-rim*.53),b,a,64,hot,alpha,alpha);
    this.quad(a,b,u.copy(b).addScaledVector(this.z,-.12),v.copy(a).addScaledVector(this.z,-.12),hot,64+14*heat,alpha,alpha);
    if(heat>0)this.quad(a,b,u.copy(b).addScaledVector(this.plume,reach),v.copy(a).addScaledVector(this.plume,reach*.29),hot,68,alpha*heat*.67,0);
  }
  draw(w,s,h,dt){
    this.count=0;const exterior=h.room!==0&&h.room!==5;
    for(const b of this.pool)if(b.ship){
      b.age=advance(b.age,dt,(w.frame-b.frame)/30);
      if(b.age>=4.4)b.ship=0;
    }
    this.observe(w,s,exterior);
    if(exterior)for(const b of this.pool){
      if(!b.ship||distance2(b.center,s.p)>RANGE*RANGE)continue;
      for(const p of b.parts)if(b.age<p.life)this.piece(p,b.bow,b.age);
    }
    this.mesh.visible=!!this.count;this.mesh.geometry.setDrawRange(0,this.count/4*6);
    if(!this.count)return;
    this.positions.count=this.count*3;this.coords.count=this.count*2;
    this.pos.updateRanges[0]=this.positions;this.uv.updateRanges[0]=this.coords;
    this.pos.needsUpdate=this.uv.needsUpdate=true;
  }
}