import {DynamicDrawUsage,Vector3} from 'three';
import fleet from '../../Art/Anchors/fleet.json' with {type:'json'};

const {sin,cos,abs,min,max,sqrt,fround:f32}=Math;
const LIMIT=.18;
const sat=x=>max(0,min(1,x));
function smooth(x){x=sat(x);return x*x*(3-2*x);}

// Simulation/Space.cs Orbit.Wind at this craft (not the helm's HUD sample).
// Reflect X once, after resolving into starboard / radial / bow.
function solar(s,frame,out){
 const {p,f}=s,inv=1/sqrt(p.x*p.x+p.y*p.y+p.z*p.z);
 const x=p.x*inv,y=p.y*inv,z=p.z*inv;
 // Orbit.Wind uses World.Time() and MathF, including at a late join.
 const t=f32(f32(frame)*f32(1/30));
 const wx=.65*(.28*z-.13*y)+.62*sin(f32(f32(t*f32(.14))+f32(z*4)));
 const wy=.65*(.13*x-z)+.36*cos(f32(t*f32(.09)));
 const wz=.65*(y-.28*x)+.55*cos(f32(f32(x*5)+f32(t*f32(.08))));
 const rx=y*f.z-z*f.y,ry=z*f.x-x*f.z,rz=x*f.y-y*f.x;
 const r=sqrt(rx*rx+ry*ry+rz*rz),w=sqrt(wx*wx+wy*wy+wz*wz);
 if(!(w>1e-5&&r>1e-5))return out.set(0,0,0);
 return out.set(-(wx*rx+wy*ry+wz*rz)/(w*r),(wx*x+wy*y+wz*z)/w,(wx*f.x+wy*f.y+wz*f.z)/w);
}

// The rig.py battens can run BETWEEN knots. Hold both sides of each sewn line.
const guard=(value,line,steps)=>smooth((abs(value-line)-1/steps)*9);
function weight(name,u,v){
 let w=smooth(min(u,1-u)*5)*smooth(min(v,1-v)*4);
 if(name.startsWith('Curtain_Wing'))return w*guard(u,.53,15)*guard(v,.46,12);
 if(/^Curtain_(Moonwake|Topsail|Royals)$/.test(name))return w*guard(min(u,1-u),.19,24);
 if(/^Curtain_(PixelSkull|StaticCrown|Violet|Flash|Afterimage)$/.test(name))return w*guard(min(u,1-u),.075,40);
 const torn=name==='Curtain_AmberKnife'||name==='Curtain_SunShred',steps=torn?33:24;
 w*=guard(u,.455,steps)*guard(u,.72,steps);
 return torn?w*guard(v,.32,28)*guard(v,.672,28):w;
}

// Fix the extents in 26 axial/diagonal directions. A convex jib's
// outermost point may be an interior knot, not a topological edge.
function silhouette(p,n,axis,m){
 for(let code=0;code<13;code++){
  const x=code%3-1,y=Math.floor(code/3)%3-1,z=Math.floor(code/9)-1;
  let lo=Infinity,hi=-Infinity;
  for(let i=0;i<3*n;i+=3){
   const h=x*p[i]+y*p[i+1]+z*p[i+2];lo=min(lo,h);hi=max(hi,h);
  }
  const travel=max(.00001,LIMIT*abs(x*axis.x+y*axis.y+z*axis.z));
  for(let i=0;i<n;i++){
   const h=x*p[3*i]+y*p[3*i+1]+z*p[3*i+2];
   m[5*i]=min(m[5*i],max(0,(min(h-lo,hi-h)-.00001)/travel));
  }
 }
}

// All three knots displace along one axis. The change in projected area is
// linear: use the sum of absolute corner bounds, including on narrow jibs.
function protectFaces(p,f,end,axis,m){
 const a=new Vector3(),ab=new Vector3(),ac=new Vector3(),n=new Vector3(),t=new Vector3();
 for(let i=0;i<end;i+=3){
  const x=f[i],y=f[i+1],z=f[i+2];
  a.fromArray(p,3*x);ab.fromArray(p,3*y).sub(a);ac.fromArray(p,3*z).sub(a);
  n.crossVectors(ab,ac);t.crossVectors(n,axis);
  const u=t.dot(ac),v=t.dot(ab),allowed=.48*n.lengthSq();
  const worst=LIMIT*(abs(u-v)*m[5*x]+abs(u)*m[5*y]+abs(v)*m[5*z]);
  if(worst<=allowed)continue;
  const k=allowed/worst;
  m[5*x]*=k;m[5*y]*=k;m[5*z]*=k;
 }
}

class Panel {
 constructor(mesh,zone,layout){
  this.mesh=mesh;this.zone=zone;this.rest=mesh.geometry;
  const {position,normal,uv}=this.rest.attributes;
  // The primary patch is followed by its reversed skin. Shearwater also
  // carries seven independent streamers at the tail: never fold them over.
  const p=position.array,f=this.rest.index.array;
  let n=1;
  while(n<position.count&&(p[3*n]!==p[0]||p[3*n+1]!==p[1]||p[3*n+2]!==p[2]))n++;
  if(2*n>position.count)return;
  for(let i=0;i<3*n;i++)if(p[i]!==p[3*n+i])return;
  this.count=n;
  const incidence=new Uint8Array(n),span=this.span=new Float32Array(n);
  this.pins=new Float32Array(n).fill(1);
  let end=0;
  for(;end<f.length&&f[end]<n;end++){
   const j=end;
   const a=f[j],b=f[j%3===2?j-2:j+1];incidence[a]++;
   const x=p[3*a]-p[3*b],y=p[3*a+1]-p[3*b+1],z=p[3*a+2]-p[3*b+2];
   const length=sqrt(x*x+y*y+z*z);span[a]=max(span[a],length);span[b]=max(span[b],length);
  }
  const axis=this.axis=new Vector3(),m=this.modes=new Float32Array(n*5);
  for(let i=0;i<n;i++){
   axis.x+=normal.getX(i);axis.y+=normal.getY(i);axis.z+=normal.getZ(i);
   if(incidence[i]!==6)continue; // actual perimeter, including missing cells
   const u=uv.getX(i),v=1-uv.getY(i),k=i*5;
   const a=6.3*u+3.48*v+.17*p[3*i+2],b=11.45*u-8.37*v+.12*p[3*i+1];
   m[k]=weight(mesh.name,u,v);m[k+1]=sin(a);m[k+2]=cos(a);m[k+3]=sin(b);m[k+4]=cos(b);
  }
  this.end=end;
  // Each sailHits target is already a measured upper sail. Taper exactly once.
  for(const mark of layout.sails){
   if(mark.mesh!==mesh.name||mark.triangle*3+2>=end)continue;
   const j=mark.triangle*3,a=3*f[j],b=3*f[j+1],c=3*f[j+2];
   const x=(p[a]+p[b]+p[c])/3,y=(p[a+1]+p[b+1]+p[c+1])/3,z=(p[a+2]+p[b+2]+p[c+2])/3;
   const distance=i=>sqrt((p[i]-x)**2+(p[i+1]-y)**2+(p[i+2]-z)**2);
   const r=max(distance(a),distance(b),distance(c))+.001;
   for(let i=0;i<n;i++)m[5*i]*=smooth(distance(3*i)-r);
  }
  axis.normalize();silhouette(p,n,axis,m);protectFaces(p,f,end,axis,m);
  this.phase=.23*p[2]+.12*p[1]-.15*p[0];
  const live=this.live=this.rest.clone();
  live.attributes.position.setUsage(DynamicDrawUsage);
  live.attributes.normal.setUsage(DynamicDrawUsage);
  if(!live.boundingBox)live.computeBoundingBox();live.boundingBox.expandByScalar(LIMIT);
  if(!live.boundingSphere)live.computeBoundingSphere();live.boundingSphere.radius+=LIMIT;
 }
 tension(world,id,anchors){
  const p=this.rest.attributes.position.array;
  this.pins.fill(1);let loss=0;
  for(let j=0;j<world.holes.length;j++){
   const b=world.holes[j];if(b.ship!==id||b.zone!==this.zone)continue;
   loss+=b.loss;
   const c=anchors.get(b.id);if(!c)continue;
   // Hold entire triangles around the cut: .86 radius + .192 ragged
   // edge + .23 red rim + .18 travel, rounded up, plus this knot's reach.
   const radius=1.48+.044*b.loss;
   for(let i=0;i<this.count;i++){
    const x=p[3*i]-c.x,y=p[3*i+1]-c.y,z=p[3*i+2]-c.z;
    this.pins[i]=min(this.pins[i],smooth(sqrt(x*x+y*y+z*z)-radius-this.span[i]));
   }
  }
  this.loss=sat(loss/55);
 }
 sample(t,seed,wind,scale,loss){
  const n=this.count,axis=this.axis,p=this.rest.attributes.position.array;
  const pos=this.live.attributes.position,q=pos.array,m=this.modes;
  const phase=seed+this.phase,pressure=max(-1,min(1,axis.dot(wind)));
  const load=pressure*(.22+.22*sin(1.33*t-phase))*(1-.8*loss);
  const roll=(.27+.12*abs(pressure))*(1-.6*loss),flutter=.16+.28*loss;
  const a=3.8*t+phase,b=8.7*t-1.7*phase;
  const sa=roll*sin(a),ca=roll*cos(a),sb=flutter*sin(b),cb=flutter*cos(b);
  for(let i=0;i<n;i++){
   const k=5*i,j=3*i;
   const d=scale*this.pins[i]*m[k]*(load+sa*m[k+2]-ca*m[k+1]+sb*m[k+4]-cb*m[k+3]);
   q[j+3*n]=q[j]=p[j]+axis.x*d;q[j+3*n+1]=q[j+1]=p[j+1]+axis.y*d;q[j+3*n+2]=q[j+2]=p[j+2]+axis.z*d;
  }
  pos.needsUpdate=true;this.shade(q);
 }
 // Only the primary front grid needs an area-weighted lighting solve.
 // The reverse skin has identical positions and exactly opposite normals.
 shade(q){
  const normal=this.live.attributes.normal,r=normal.array,f=this.rest.index.array,n=3*this.count;
  r.fill(0,0,n);
  for(let j=0;j<this.end;j+=3){
   const a=3*f[j],b=3*f[j+1],c=3*f[j+2];
   const x=q[b]-q[a],y=q[b+1]-q[a+1],z=q[b+2]-q[a+2];
   const u=q[c]-q[a],v=q[c+1]-q[a+1],w=q[c+2]-q[a+2];
   const nx=y*w-z*v,ny=z*u-x*w,nz=x*v-y*u;
   r[a]+=nx;r[a+1]+=ny;r[a+2]+=nz;r[b]+=nx;r[b+1]+=ny;r[b+2]+=nz;r[c]+=nx;r[c+1]+=ny;r[c+2]+=nz;
  }
  for(let i=0;i<n;i+=3){
   const x=r[i],y=r[i+1],z=r[i+2],k=1/sqrt(x*x+y*y+z*z);
   r[i]=x*k;r[i+1]=y*k;r[i+2]=z*k;
   r[i+n]=-r[i];r[i+n+1]=-r[i+1];r[i+n+2]=-r[i+2];
  }
  normal.needsUpdate=true;
 }
}

// Construct after Damage. The caller still owns Damage and disposes it last.
export class CanvasWind {
 constructor(model,damage){
  this.model=model;this.damage=damage;this.panels=[];this.wind=new Vector3();this.revision=null;
  this.frame=this.observed=-1;this.bridge=this.elapsed=0;
 }
 bind(design){
  const layout=fleet[String(design).padStart(2,'0')];if(!layout)return;
  for(const zone of [5,6])this.model.getObjectByName(zone===5?'ForeSail':'AftSail')?.traverse(mesh=>{
   if(!mesh.isMesh||!mesh.name.startsWith('Curtain_')||!mesh.geometry.index||!mesh.geometry.attributes.uv||!mesh.geometry.attributes.normal)return;
   const panel=new Panel(mesh,zone,layout);if(panel.live)this.panels.push(panel);
  });
 }
 update(world,s,metres,dt=0){
  if(!this.model)return;
  const panels=this.panels,active=metres<180&&s.mode!==3&&s.mode!==4;
  // pointOnCloth must always see clean positions, even on the first hit
  // following a previous gust. These are reference swaps, not uploads.
  if(!active||world.holes.length)for(let i=0;i<panels.length;i++){
   const p=panels[i];if(p.mesh.geometry===p.live)p.mesh.geometry=p.rest;
  }
  this.damage.update(world,s.id);
  if(!active){
   this.frame=this.observed=-1;
   if(panels.length&&(metres>220||s.mode===3||s.mode===4))this.release();
   return;
  }
  if(!panels.length)this.bind(s.design);
  const changed=this.revision!==this.damage.rev;
  // A 10 Hz peer can fill two missing cloth ticks, never run past the
  // predicted packet or enqueue catch-up uploads after a stall.
  const fresh=this.observed!==world.frame;
  if(fresh){
   this.bridge=this.observed<0?0:max(0,min(2,world.frame-this.observed-1));
   this.observed=world.frame;this.elapsed=0;
  }else if(dt>0)this.elapsed=min(this.bridge,this.elapsed+dt*30);
  const frame=this.observed+Math.floor(this.elapsed+.0001),draw=fresh||this.frame!==frame||changed;
  if(draw)solar(s,frame,this.wind);
  const scale=LIMIT*smooth((180-metres)/80)*(.85+.15*sat(abs(s.throttle??0)));
  for(let i=0;i<panels.length;i++){
   const p=panels[i];if(p.mesh.geometry!==p.rest&&p.mesh.geometry!==p.live)continue;
   if(changed)p.tension(world,s.id,this.damage.anchor);
   if(draw)p.sample(frame/30,(s.id%101)*.73,this.wind,scale,p.loss);
   p.mesh.geometry=p.live;
  }
  this.frame=frame;this.revision=this.damage.rev;
 }
 release(){
  for(const p of this.panels){if(p.mesh.geometry===p.live)p.mesh.geometry=p.rest;p.live.dispose();}
  this.panels.length=0;this.revision=null;this.frame=this.observed=-1;
 }
 dispose(){this.release();this.model=this.damage=null;}
}
