import * as T from 'three';

// Same units as World.Fire / World.Ballistics until the final vertex write.
const speed=[151,116,295,480,222],bend=[13,10,25,48,9];
// 49 projectile + 16 muzzle quads per round and up to 24 unmatched launch signals.
const tick=1/30,limit=96,history=7,quads=limit*70;
const length=[5,7,2,2,5],radius=[.4,.5,.19,.26,.59],nose=[1.35,2.4,1.85,4.1,4.6];
const pearl=0,dart=1,wake=2,shard=3,iris=4,tile=64,size=tile*5,gain=3.8;
const sat=x=>Math.min(1,Math.max(0,x));
// One linear-light atlas. Columns are rounds, rows are optical components.
function atlas(){
 const tint=[[1,.22,.022],[1,.043,.006],[1,.52,.13],[.018,.53,1],[.54,.052,1]];
 const bytes=new Uint8Array(size*size*4);
 for(let j=0,b=0;j<size;j++)for(let i=0;i<size;i++){
  const k=Math.floor(i/tile),row=Math.floor(j/tile);
  const u=2*(i%tile)/(tile-1)-1,t=(j%tile)/(tile-1),v=2*t-1,x=Math.abs(u),y=Math.abs(v),r=x*x+y*y;
  let a,hot;
  if(row===pearl){
   a=.36*sat(1-r)**4+.92*Math.exp(-29*r);hot=Math.exp(-43*r);
  }else if(row===dart){
   a=.27*sat(1-r)**3+Math.exp(-36*x*x)*(1-y*y)**2;hot=.79*Math.exp(-58*x*x-8*y*y);
  }else if(row===wake){
   const line=Math.exp(-48*x*x),edge=(1-x*x)**4;
   const rib=k===1?.8+.2*Math.cos(37*t):k===3||k===4?1+.63*Math.cos(13*x+4*t):1;
   a=(.64*line+.17*edge*rib)*(1-t)**1.6;hot=.21*line*(1-t)**6;
  }else if(row===shard){
   a=sat((1-x-y)*3.2)*sat((1-y)*3.5);hot=.68*t*(1-x);
  }else{
   const band=Math.abs(Math.sqrt(r)-.79),facets=.52+.48*Math.cos(8*Math.atan2(v,u));
   a=(.46*Math.exp(-580*band*band)+.17*sat(1-band*5))*facets;hot=.18*facets;
  }
  for(let c=0;c<3;c++)bytes[b++]=255*(tint[k][c]*(1-hot)+hot);
  bytes[b++]=255*sat(a);
 }
 const map=new T.DataTexture(bytes,size,size);map.magFilter=map.minFilter=T.LinearFilter;map.needsUpdate=true;return map;
}
const vec=()=>new T.Vector3();
const radial=vec(),jet=new T.Vector3(1,.28,.13),push=vec(),velocity=vec(),estimate=vec(),delta=vec();
function wind(out,p,time){
 const u=radial.copy(p).normalize();
 out.crossVectors(jet,u).multiplyScalar(.65);
 out.x+=.62*Math.sin(time*.14+u.z*4);out.y+=.36*Math.cos(time*.09);out.z+=.55*Math.cos(u.x*5+time*.08);
 return out.normalize();
}
function project(out,a,v){return out.copy(a).addScaledVector(v,-a.dot(v)/v.lengthSq());}
class Track {
 constructor(){this.p=Array.from({length:history+1},vec);this.v=vec();this.accel=vec();}
 read(b,frame,old){
  const {p,v,accel}=this,kind=b.kind;
  this.id=b.id;this.owner=b.owner;this.kind=kind;this.life=b.life;v.copy(b.v);p[0].copy(b.p);
  this.age=Math.max(0,Math.round((550/speed[kind]-b.life)/tick));
  let steps=Math.min(history,this.age);
  const gap=old?this.age-old.age:history+1;
  if(gap>=0&&gap<=steps){
   steps=Math.min(steps,old.steps+gap);
   for(let i=Math.max(1,gap);i<=steps;i++)p[i].copy(old.p[i-gap]);
   // Interpolate missing ticks through both observations and the exact last step.
   if(gap>1){
    delta.subVectors(old.p[0],b.p).addScaledVector(v,tick*gap).multiplyScalar(1/(gap*(gap-1)));
    for(let k=1;k<gap;k++)p[k].copy(b.p).addScaledVector(v,-k*tick).addScaledVector(delta,k*(k-1));
   }
  }else{
   // First sighting: reverse the discrete wind kicks. Once guidance starts,
   // grow a tail from observations instead of guessing old target headings.
   if(kind===1&&b.life<4.35)steps=Math.min(steps,1);
   velocity.copy(v);
   for(let i=1;i<=steps;i++){
    p[i].copy(p[i-1]).addScaledVector(velocity,-tick);
    if(i===steps)break;
    wind(push,p[i],(frame-i+1)*tick).multiplyScalar(bend[kind]*tick);
    estimate.subVectors(velocity,project(delta,push,velocity));
    velocity.sub(project(delta,push,estimate));
   }
  }
  this.steps=steps;
  if(steps>=2)accel.subVectors(p[0],p[1]).sub(delta.subVectors(p[1],p[2])).multiplyScalar(1/(tick*tick));
  else project(accel,wind(push,b.p,frame*tick),v).multiplyScalar(bend[kind]);
 }
 at(out,back){
  if(back<=0){const t=-back*tick;return out.copy(this.p[0]).addScaledVector(this.v,t).addScaledVector(this.accel,.5*t*(t+tick));}
  const i=Math.floor(back);
  return i>=this.steps?out.copy(this.p[this.steps]):out.lerpVectors(this.p[i],this.p[i+1],back-i);
 }
}
const finite=p=>p.x*p.x+p.y*p.y+p.z*p.z<1e12;
const pool=()=>Array.from({length:limit},()=>new Track());
// Scratch is synchronous, never attached to a scene object or retained snapshot.
const x=vec(),y=vec(),n=vec(),a=vec(),b=vec(),lo=vec(),hi=vec(),head=vec();
const east=new T.Vector3(1,0,0),up=new T.Vector3(0,1,0);
const prev=vec(),shift=vec(),at=vec(),side=vec(),edge=vec(),offset=vec(),ray=vec();
function visible(eye,at){
 const d=delta.subVectors(at,eye),range=d.length();if(range>=550)return 0;
 const t=sat(-d.dot(eye)/Math.max(.001,d.lengthSq()));
 return d.multiplyScalar(t).add(eye).length()>967?sat((550-range)/35):0;
}
export class Salvos {
 constructor(scene){
  this.shots=pool();this.last=pool();
  const geometry=new T.BufferGeometry(),indices=new Uint16Array(quads*6);
  for(let i=0,k=0;i<quads*4;i+=4){indices[k++]=i;indices[k++]=i+1;indices[k++]=i+2;indices[k++]=i;indices[k++]=i+2;indices[k++]=i+3;}
  geometry.setIndex(new T.BufferAttribute(indices,1));geometry.boundingSphere=new T.Sphere(vec(),610);
  this.buffer=new T.InterleavedBuffer(new Float32Array(quads*4*5),5).setUsage(T.DynamicDrawUsage);
  this.range={start:0,count:0};
  geometry.setAttribute('position',new T.InterleavedBufferAttribute(this.buffer,3,0));
  geometry.setAttribute('uv',new T.InterleavedBufferAttribute(this.buffer,2,3));
  const material=new T.MeshBasicMaterial({map:atlas(),side:T.DoubleSide,transparent:true,depthWrite:false});
  // Lean writes to sRGB directly. Preserve spectral colour instead of crushing
  // saturated rounds to white; Optics still gets full scene-linear HDR energy.
  material.color.setScalar(gain);material.forceSinglePass=true;material.toneMapped=false;
  material.onBeforeRender=renderer=>material.color.setScalar(renderer.getRenderTarget()?gain:1.06);
  this.mesh=new T.Mesh(geometry,material);this.mesh.name='Salvos / live ordnance';this.mesh.renderOrder=4;
  scene.add(this.mesh);this.reset();
 }
 reset(){
  this.frame=-1;this.live=this.elapsed=this.count=0;
  this.mesh.visible=false;this.mesh.geometry.setDrawRange(0,0);
 }
 dispose(){
  this.reset();this.mesh.removeFromParent();this.mesh.geometry.dispose();this.mesh.material.map.dispose();this.mesh.material.dispose();
 }
 sample(w,dt){
  if(w.frame<this.frame)this.reset();
  if(w.frame===this.frame&&this.live===w.shots.length){this.elapsed+=Math.max(0,dt);return;}
  const prior=this.live;this.frame=w.frame;this.live=0;this.elapsed=0;
  const swap=this.last;this.last=this.shots;this.shots=swap;
  for(let i=0;i<w.shots.length&&this.live<limit;i++){
   const b=w.shots[i];
   if(!speed[b.kind]||!(b.life>0)||!finite(b.p)||!finite(b.v)||b.v.x*b.v.x+b.v.y*b.v.y+b.v.z*b.v.z<.001)continue;
   let old=null;
   for(let j=0;j<prior;j++){
    const a=this.last[j];if(a.id===b.id&&a.owner===b.owner&&a.kind===b.kind){old=a;break;}
   }
   this.shots[this.live++].read(b,w.frame,old);
  }
 }
 basis(k,direction){
  this.kind=k;n.copy(direction).normalize();
  x.crossVectors(Math.abs(n.y)>.98?east:up,n).normalize();y.crossVectors(n,x);
 }
 put(p,side,r,u,v){
  const a=this.buffer.array,i=5*this.count++;
  a[i]=-(p.x+side.x*r);a[i+1]=p.y+side.y*r;a[i+2]=p.z+side.z*r;a[i+3]=u;a[i+4]=v;
 }
 strip(row,a,b,side,wa,wb,t0=0,t1=1){
  const d=(tile-1)/size,u=(this.kind*tile+.5)/size,v=(row*tile+.5)/size;
  if(row===wake){
   // Split along the hot spine so it cannot drift across a diagonal UV seam.
   const mid=u+.5*d;
   this.put(a,side,-wa,u,v+t0*d);this.put(a,side,0,mid,v+t0*d);
   this.put(b,side,0,mid,v+t1*d);this.put(b,side,-wb,u,v+t1*d);
   this.put(a,side,0,mid,v+t0*d);this.put(a,side,wa,u+d,v+t0*d);
   this.put(b,side,wb,u+d,v+t1*d);this.put(b,side,0,mid,v+t1*d);
  }else{
   this.put(a,side,-wa,u+t0*d,v+t0*d);this.put(a,side,wa,u+t1*d,v+t0*d);
   this.put(b,side,wb,u+t1*d,v+t1*d);this.put(b,side,-wb,u+t0*d,v+t1*d);
  }
 }
 card(row,at,right,vertical,w,h,inset=0){
  this.strip(row,lo.copy(at).addScaledVector(vertical,-h),hi.copy(at).addScaledVector(vertical,h),right,w,w,inset,1-inset);
 }
 core(at,r,inset=0){this.card(pearl,at,x,y,r,r,inset);this.card(pearl,at,x,n,r,r,inset);this.card(pearl,at,y,n,r,r,inset);}
 round(shot,eye,scope,fade){
  if(shot.life<=this.elapsed)return;
  const phase=Math.min(.1,this.elapsed)/tick,ticks=shot.age+phase;
  shot.at(head,-phase);
  const visibility=visible(eye,head)*fade;
  if(visibility<=0)return;
  const k=shot.kind;
  this.basis(k,delta.copy(shot.v).addScaledVector(shot.accel,phase*tick));
  const start=scope?8/(tick*speed[k]):0;
  if(scope&&ticks<=start)return;
  const span=Math.min(length[k],shot.steps+phase,ticks-start),distance=head.distanceTo(eye);
  let scale=(1+distance*.0028)*visibility;
  if(scope)scale*=.19+.81*sat((ticks-start)*tick*speed[k]/35);
  const r=radius[k]*scale;
  // Magnify the distant gold centre inside the same cards. Leave the watch range,
  // muzzle, wake and raster footprint alone; the outer 8% samples transparent.
  const inset=k===2?.08*sat((distance-110)/190):0;
  this.core(head,r*2.9,inset);
  if(span<=0)return;
  b.copy(head).addScaledVector(n,-Math.min(nose[k],span*tick*speed[k]));
  this.strip(dart,head,b,x,r*1.28,r*.72);this.strip(dart,head,b,y,r*1.28,r*.72);
  const width=r*(k===1?1.7:1.16);
  let w=width,offset=0;a.copy(head);
  for(let i=1;i<=Math.ceil(span);i++){
   const back=Math.min(i,span),t=back/span,next=width*(1-.985*t);
   shot.at(b,back-phase);
   this.strip(wake,a,b,x,w,next,offset,t);this.strip(wake,a,b,y,w,next,offset,t);
   a.copy(b);w=next;offset=t;
  }
  this.accents(shot,phase,span,r);
 }
 accents(shot,phase,span,r){
  const k=shot.kind,clock=shot.age+phase,seed=(shot.id%97)*.233;
  if(k>=3){
   // Short cyan rails or a split violet helix, swept along the same curve.
   shot.at(prev,-phase);shift.set(0,0,0);edge.set(0,0,0);
   const segments=k===4?12:6,uv=(tile-1)/size,u=(k*tile+.5)/size,v=(wake*tile+.5)/size;
   for(let i=1;i<=segments;i++){
    const t=i/segments,angle=seed+(k===4?5.4*t-.34*clock:0);
    shot.at(at,t*span-phase);side.copy(x).multiplyScalar(Math.cos(angle)).addScaledVector(y,Math.sin(angle));
    offset.copy(side).multiplyScalar(r*Math.sin(Math.PI*t)*(k===4?1.5:1.07));
    // Keep the previous cross-section when turning. The two edges must meet.
    side.multiplyScalar(r*(.35-.31*t));
    const from=v+(i-1)*uv/segments,to=v+i*uv/segments;
    for(let sign=-1;sign<=1;sign+=2){
     a.copy(prev).addScaledVector(shift,sign);b.copy(at).addScaledVector(offset,sign);
     this.put(a,edge,-1,u,from);this.put(a,edge,1,u+uv,from);this.put(b,side,1,u+uv,to);this.put(b,side,-1,u,to);
    }
    edge.copy(side);prev.copy(at);shift.copy(offset);
   }
   return;
  }
  const bits=k===1?5:k===2?1:3;
  for(let j=0;j<bits;j++){
   let f=seed+.093*clock+j*.381966;f-=Math.floor(f);
   const angle=seed+j*2.39996,back=span*(.08+.74*f),c=Math.cos(angle),s=Math.sin(angle);
   side.copy(x).multiplyScalar(c).addScaledVector(y,s);edge.copy(y).multiplyScalar(c).addScaledVector(x,-s);
   shot.at(at,back-phase).addScaledVector(side,r*(.39+f*(k===1?2.1:1)));
   const w=r*Math.sin(Math.PI*f),len=Math.min(back*tick*shot.v.length(),w*(k===2?6:3));
   b.copy(at).addScaledVector(n,len).addScaledVector(side,-.32*w);
   this.strip(shard,at,b,edge,w*.15,w*.064);
  }
  if(k===1)for(let i=1;i<=2;i++){
   const d=Math.min(span,1.6)*i*.47,w=r*(1.06-.18*i);
   shot.at(at,d-phase);this.card(dart,at,x,n,w,w*2);this.card(dart,at,y,n,w,w*2);
  }
 }
 flash(k,origin,direction,age,eye){
  if(age<0||age>=.205)return;
  const scale=visible(eye,origin)*(k===4?1.44:k===3?.77:k===2?.51:1);
  if(scale<=0)return;
  this.basis(k,direction);
  const hot=sat(1-age/.15),r=scale*hot*(1.8-.8*hot);
  if(r>0){
   this.core(origin,1.8*r);
   b.copy(origin).addScaledVector(n,r*(k===4?4.2:3.1));
   this.strip(dart,origin,b,x,.91*r,.57*r);this.strip(dart,origin,b,y,.91*r,.57*r);
   const w=scale*(.48+10*age)*sat(hot*3);
   this.card(iris,b.copy(origin).addScaledVector(n,.11+age*6),x,y,w,w);
  }
  const seed=origin.x*.123+origin.y*.051-origin.z*.089,bits=k===2?4:k===3?6:10;
  for(let i=0;i<bits;i++){
   const angle=seed+i*2.39996,s=Math.sin(angle),c=Math.cos(angle),pulse=Math.sin(i*7.21+seed);
   const fade=sat(1-age/(.166+.039*pulse));if(fade<=0)continue;
   side.copy(x).multiplyScalar(c).addScaledVector(y,s);edge.copy(y).multiplyScalar(c).addScaledVector(x,-s);
   ray.copy(n).multiplyScalar(.72+.33*pulse).addScaledVector(side,.48+.32*Math.cos(i*11+seed));
   a.copy(origin).addScaledVector(ray,scale*(.065+age*(14+6*pulse)));
   b.copy(a).addScaledVector(ray,scale*fade*(1.04+.46*s));
   const width=scale*fade*(.091+.039*c);
   this.strip(shard,a,b,edge,width,width*.24);
  }
 }
 alreadyLit(e,k){
  for(let i=0;i<this.live;i++){
   const q=this.shots[i];
   if(q.owner===e.ship&&q.kind===k&&q.age<=q.steps&&q.p[q.age].distanceTo(e.at)<.05)return true;
  }
  return false;
 }
 muzzles(w,s,scope){
  for(let i=0;i<this.live;i++){
   const q=this.shots[i];
   if(q.age>q.steps||scope&&q.owner===s.id)continue;
   const point=q.p[q.age],axis=q.age===0?q.v:ray.subVectors(q.p[q.age-1],point);
   this.flash(q.kind,point,axis,q.age*tick+this.elapsed,s.p);
  }
  // Close-range impacts may leave only World.Fire's exact launch signal.
  const events=w.events;if(!events)return;
  for(let j=events.length-1;j>=Math.max(0,events.length-24);j--){
   const e=events[j],k=e.kind==='laser'?(e.text==='Storm lance'?4:3):e.kind==='bullet'?2:e.kind==='missile'?1:e.kind==='cannon'?0:-1;
   if(k<0||e.victim||this.frame-e.frame>6||scope&&e.ship===s.id||this.alreadyLit(e,k))continue;
   for(let i=0;i<w.ships.length;i++){
    const owner=w.ships[i];if(owner.id!==e.ship)continue;
    ray.crossVectors(owner.p,owner.f).normalize();
    if(k===4)ray.copy(owner.f);else if(delta.subVectors(e.at,owner.p).dot(ray)<0)ray.negate();
    this.flash(k,e.at,ray,(this.frame-e.frame)*tick+this.elapsed,s.p);break;
   }
  }
 }
 draw(w,s,h,dt){
  this.sample(w,dt);this.count=0;
  if(h.room!==0&&h.room!==5&&this.elapsed<.22){
   const scope=h.room===3||h.room===4,fade=sat((.22-this.elapsed)/.12);
   for(let i=0;i<this.live;i++)this.round(this.shots[i],s.p,scope&&this.shots[i].owner===s.id,fade);
   this.muzzles(w,s,scope);
  }
  const mesh=this.mesh;
  mesh.visible=this.count>0;mesh.geometry.setDrawRange(0,this.count/4*6);
  if(!mesh.visible)return;
  mesh.geometry.boundingSphere.center.set(-s.p.x,s.p.y,s.p.z);
  this.range.count=this.count*5;this.buffer.clearUpdateRanges();this.buffer.updateRanges.push(this.range);
  this.buffer.needsUpdate=true;
 }
}
