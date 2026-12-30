import * as T from 'three';

const {sin,cos,abs,min,max,PI}=Math;
const sat=x=>min(1,max(0,x));
const TEAL=0,BRASS=1,ICE=2,BLUE=3,GAIN=2.55,RANGE=515;
const STROKES=12*176+24*56;
const WORLD_UP=new T.Vector3(0,1,0),EAST=new T.Vector3(1,0,0);
const vec=()=>new T.Vector3();
function palette(){
  const colors=[[1,176,133],[255,105,12],[231,255,214],[52,98,237]],rgba=new Uint8Array(16*8*4);
  for(let j=0;j<8;j++)for(let i=0;i<16;i++){
    const n=4*(16*j+i),t=1-abs(2*i/15-1);
    rgba.set(colors[j>>1],n);rgba[n+3]=(j%2)*255*sat(t*t*2.3);
  }
  return rgba;
}
const inks=palette();
function ring(p,t,y,spread){return p.set((9+23*spread)*cos(t),y,(20+16*spread)*sin(t));}

// Same local geometry and pigments as InterceptField.cs. Work in simulation
// metres until the final upload, where we reflect X exactly once.
export class InterceptField {
  constructor(scene){
    this.scene=scene;this.frame=-1;this.count=this.subFrame=0;
    this.origin=vec();this.right=vec();this.up=vec();this.forward=vec();
    this.from=vec();this.to=vec();this.delta=vec();this.side=vec();this.normal=vec();
    this.p=vec();this.q=vec();this.high=vec();this.low=vec();this.end=vec();
    this.range={start:0,count:0};
    this.contacts=Array.from({length:24},()=>({id:0,frame:0,age:0,point:vec(),axis:vec()}));
    this.cursor=this.last=0;
  }
  create(){
    const map=new T.DataTexture(inks,16,8);map.magFilter=map.minFilter=T.LinearFilter;map.needsUpdate=true;
    const material=new T.MeshBasicMaterial({map,transparent:true,depthWrite:false,side:T.DoubleSide});
    material.color.setScalar(GAIN);material.forceSinglePass=true;
    const g=new T.BufferGeometry(),index=new Uint16Array(STROKES*12);
    for(let i=0,j=0;i<STROKES*8;i+=4){index[j++]=i;index[j++]=i+1;index[j++]=i+2;index[j++]=i;index[j++]=i+2;index[j++]=i+3;}
    this.data=new T.InterleavedBuffer(new Float32Array(STROKES*8*5),5).setUsage(T.DynamicDrawUsage);
    g.setIndex(new T.BufferAttribute(index,1));g.setAttribute('position',new T.InterleavedBufferAttribute(this.data,3,0));
    g.setAttribute('uv',new T.InterleavedBufferAttribute(this.data,2,3));
    this.mesh=new T.Mesh(g,material);this.mesh.name='Watch / interception';this.mesh.frustumCulled=false;
    this.mesh.renderOrder=3;this.scene.add(this.mesh);
  }
  reset(){
    this.count=this.subFrame=0;this.frame=-1;
    this.cursor=this.last=0;for(const c of this.contacts)c.id=0;
    if(!this.mesh)return;
    this.mesh.removeFromParent();this.mesh.geometry.dispose();this.mesh.material.map.dispose();this.mesh.material.dispose();
    this.data=this.mesh=null;
  }
  worldPoint(out,v){return out.copy(this.origin).addScaledVector(this.right,v.x).addScaledVector(this.up,v.y).addScaledVector(this.forward,v.z);}
  vertex(p,w,k,u,tint){
    const a=this.data.array;let i=5*this.count++;
    a[i++]=-(p.x+w.x*k);a[i++]=p.y+w.y*k;a[i++]=p.z+w.z*k;a[i++]=u;a[i]=tint;
  }
  strip(a,b,w,tint,taper){
    const u=.5/16;
    this.vertex(a,w,-1,u,tint);this.vertex(a,w,1,1-u,tint);
    this.vertex(b,w,taper,1-u,tint);this.vertex(b,w,-taper,u,tint);
  }
  line(p,q,width,ink,alpha,taper=1){
    const a=this.worldPoint(this.from,p),b=this.worldPoint(this.to,q);
    const d=this.delta.subVectors(b,a).normalize();
    const side=this.side.crossVectors(d,abs(d.y)<.9?WORLD_UP:EAST).normalize().multiplyScalar(width);
    const tint=(2*ink+.5+sat(alpha))/8;
    this.strip(a,b,side,tint,taper);this.strip(a,b,this.normal.crossVectors(d,side),tint,taper);
  }
  pose(s){
    const {origin,right,up,forward}=this;
    // Optional fleet binding follows the actual interpolated ship. Its local
    // starboard axis is -X, and its world frame is already reflected.
    if(this.fleet){
      const root=this.fleet.get(s.id)?.root;if(!root?.visible)return false;
      origin.copy(root.position);origin.x*=-1;
      right.set(-1,0,0).applyQuaternion(root.quaternion);right.x*=-1;
      up.set(0,1,0).applyQuaternion(root.quaternion);up.x*=-1;
      forward.set(0,0,1).applyQuaternion(root.quaternion);forward.x*=-1;
    }else{
      origin.copy(s.p);up.copy(s.p).normalize();forward.copy(s.f);right.crossVectors(up,forward).normalize();
    }
    return true;
  }
  grace(left,size){
    const alpha=.49*sat(left*3),y=-1.6;
    for(let x=-1;x<=1;x+=2)for(let z=-1;z<=1;z+=2){
      const p=this.p.set(9.4*x,y,16.5*z),q=this.q;
      this.line(p,q.set(9.4*x,y,11*z),.18*size,BLUE,alpha,.42);
      this.line(p,q.set(6*x,y,19.5*z),.18*size,BLUE,alpha,.42);
      this.line(p,q.set(9.4*x,y+1.4,16.5*z),.19*size,ICE,alpha,.4);
    }
  }
  screen(left,size,sparse,scoped){
    const age=max(0,3.6-left),wave=sat(age/.46),open=1-(1-wave)*(1-wave);
    const pulse=1-wave*wave,light=sat(left*3.5)*(scoped?.58:1);
    const baseY=.6,height=2.35*(.36+.64*open),spread=.86+.14*open;
    const {p,q,high,low,end}=this;
    for(let k=0;k<6;k++){
      const start=k*PI/3-.39+age*.085;
      for(let j=0;j<3;j++){
        const t=start+j*.26,beat=.5+.5*cos(8*age-2.09*j);
        ring(p,t,baseY,spread);ring(q,t+.26,baseY,spread);
        ring(high,t+.13,baseY+height,spread);ring(low,t+.13,baseY-height,spread);
        const a=light*(.42+.31*beat);
        if(!sparse||j===1){
          this.line(p,high,.108*size,TEAL,a);this.line(high,q,.108*size,TEAL,a);
          this.line(p,low,.089*size,TEAL,a*.75);this.line(low,q,.089*size,TEAL,a*.75);
          this.line(p,end.lerpVectors(p,high,.34),.185*size,BRASS,light,.55);
        }
        if(pulse<=0||sparse)continue;
        ring(p,t,baseY,open);ring(q,t+.25,baseY,open);
        this.line(p,q,.21,TEAL,light*pulse);
        this.line(p,end.lerpVectors(p,q,.24),.23,ICE,light*pulse,.4);
        const dy=3*sin(7*t)*open;
        this.line(ring(p,t,baseY+dy,open+.025),ring(q,t,baseY+dy*1.22,open+.108),.106,BRASS,light*pulse,.16);
      }
      if(!sparse)this.line(ring(p,start+.78,baseY,spread),ring(q,start+.74,baseY-height*.31,spread),.19*size,BRASS,light,.45);
    }
  }
  // The event ship is the shooter. Orient away from the nearest screen,
  // but keep the burst in world space at e.at even when that screen expires.
  outward(axis,w,e,s){
    axis.subVectors(e.at,s.p);let best=54;
    for(let i=0;i<w.ships.length;i++){
      const a=w.ships[i];
      if(a.id===e.ship){if(best===54)axis.subVectors(a.p,e.at);continue;}
      if(!(a.shield>0)||a.mode===3||a.mode===4||a.docked||a.protection>0)continue;
      const d=this.delta.subVectors(e.at,a.p),r=d.length();if(r>0&&r<best){axis.copy(d);best=r;}
    }
    if(axis.length()>.01)axis.normalize();else axis.set(0,0,1);
  }
  readSignals(w,s,hidden,dt){
    for(let i=0;i<this.contacts.length;i++){
      const c=this.contacts[i];if(!c.id)continue;
      c.age=max(c.age+max(0,dt),(w.frame-c.frame)/30);
      if(hidden||c.age>=.5||c.point.distanceTo(s.p)>=RANGE)c.id=0;
    }
    for(let i=0;i<w.events.length;i++){
      const e=w.events[i];if(e.id<=this.last||e.frame>w.frame)continue;
      this.last=e.id; // Consume hidden and distant events; don't replay later.
      if(hidden||e.kind!=='flare'||e.text!=='Shot deflected'||w.frame-e.frame>9||this.delta.subVectors(s.p,e.at).length()>=RANGE)continue;
      const c=this.contacts[this.cursor];c.id=e.id;c.frame=e.frame;c.age=(w.frame-e.frame)/30;
      c.point.copy(e.at);this.outward(c.axis,w,e,s);this.cursor=(this.cursor+1)%this.contacts.length;
    }
  }
  burst(c,distance,aim){
    const {origin,forward,right,up,p,q}=this;origin.copy(c.point);forward.copy(c.axis);
    let sky=this.normal.copy(origin).normalize();
    if(abs(sky.dot(forward))>.95)sky=abs(forward.y)<.9?WORLD_UP:EAST;
    right.crossVectors(sky,forward).normalize();up.crossVectors(forward,right);
    const f=c.age*2,ease=f*(2-f),fade=(1-f)*(aim?.39:1),width=min(3,max(1,distance/90))*(aim?.58:1);
    const radius=aim?2.3+3.7*ease:1.12+5.7*ease,z=3.8*ease,seed=(c.id%997)*.83,sides=distance>=185?12:24;
    for(let i=0;i<sides;i++){
      const t=seed+2*PI*i/sides,b=t+(i%3===2?3.15:6.29)/sides;
      // Keep the sight open: two broken caps instead of a second reticle.
      if(aim&&abs(sin((t+b)*.5))<.72)continue;
      this.line(p.set(cos(t)*radius,sin(t)*radius,z),q.set(cos(b)*radius,sin(b)*radius,z),
        .153*width,i%3===2?BRASS:TEAL,fade,i%3===2?.2:1);
    }
    for(let i=0;i<(sides===12?7:20);i++){
      const t=seed+2.39996*i,x=cos(t),y=sin(t),speed=.71+.29*sin(i*17.1);
      if(aim&&abs(y)<.72)continue;
      const r=(aim?2.2:.46)+ease*7.5*speed,dz=(.48+.46*cos(t*3))*8*ease;
      p.set(x*r,y*r,dz);q.set(x*speed,y*speed,.72).multiplyScalar(1.9-1.68*f).add(p);
      this.line(p,q,.14*width,i%4===0?ICE:BRASS,fade,.08);
    }
    if(aim||f>=.36)return;
    const hot=1-f/.36;
    for(let i=0;i<5;i++){
      const a=seed+i*PI*.4;
      this.line(p.set(0,0,z),q.set(cos(a)*2.5,sin(a)*2.5,z+1.3),.42*width,ICE,hot,.01);
    }
  }
  compose(w,s,h,dt){
    if(w.frame<this.frame)return;
    this.subFrame=w.frame===this.frame?min(.10,this.subFrame+max(0,dt)):0;this.frame=w.frame;
    const hidden=h.room===0||h.room===5||s.mode===3||s.mode===4||s.docked;
    this.readSignals(w,s,hidden,dt);if(hidden)return;
    const aim=h.room===3||h.room===4;
    for(let i=0;i<w.ships.length;i++){
      const a=w.ships[i];if(!(a.shield>0||a.protection>0)||a.mode===3||a.mode===4||a.docked||(aim&&a.id===s.id))continue;
      const distance=this.delta.subVectors(a.p,s.p).length();
      // At the simulation floor a 515 m chord remains above Earth's limb.
      if(distance>=RANGE||!this.pose(a))continue;
      if(!this.mesh)this.create();
      const size=min(3,max(1,distance/90));
      if(a.protection>0)this.grace(a.protection,size);
      if(a.shield>0)this.screen(max(0,a.shield-this.subFrame),size,distance>=185,aim);
    }
    for(let i=0;i<this.contacts.length;i++){
      const c=this.contacts[i];if(!c.id)continue;
      if(!this.mesh)this.create();this.burst(c,c.point.distanceTo(s.p),aim);
    }
  }
  draw(w,s,h,dt){
    this.count=0;this.compose(w,s,h,dt);if(!this.mesh)return;
    this.mesh.visible=!!this.count;this.mesh.geometry.setDrawRange(0,this.count/4*6);
    if(!this.count)return;
    this.range.count=this.count*5;this.data.updateRanges[0]=this.range;this.data.needsUpdate=true;
  }
}
