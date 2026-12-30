import * as T from 'three';
import {standard} from './eclipse.js';

const sixth=Math.PI/3;
const tint={standby:[.95,.46,.13],moored:[1.5,1.08,.53],approach:[3.1,1.17,.12],clear:[.036,3.7,2.35],barred:[4.4,.055,.035]};

// Mirror World.Act / World.Dock; light is not permission to issue a command.
const atHelm=h=>h.room===1&&h.rank===2;
function read(w,s,h,port){
 if(h.room===0||h.room===5||h.aboard||h.ship!==s.id||h.hp<=0||h.exiled||s.mode===3||s.mode===4)return null;
 if(s.docked)return 'moored';
 if(s.combat>0||s.mode!==0)return 'barred';
 for(const p of w.people)if(p.aboard===s.id||p.ship===s.id&&p.aboard)return 'barred';
 if(!atHelm(h))return 'standby';
 // Match the float distance test at 99 m, including the reflected world X.
 const f=Math.fround,x=f(-f(s.p.x)-f(port.x)),y=f(f(s.p.y)-f(port.y)),z=f(f(s.p.z)-f(port.z));
 return f(Math.sqrt(f(f(f(x*x)+f(y*y))+f(z*z))))<=99?'clear':'approach';
}

class Batch {
 constructor(){this.pos=[];this.uv=[];this.indices=[];}
 face(a,b,c,d,phase=0,row=.25){
  const k=this.pos.length/3;
  this.pos.push(...a,...b,...c);this.indices.push(k,k+1,k+2);
  for(let i=0;i<(d?4:3);i++)this.uv.push(phase,row);
  if(d){this.pos.push(...d);this.indices.push(k,k+2,k+3);}
 }
 mesh(){
  const g=new T.BufferGeometry();g.setIndex(this.indices);
  g.setAttribute('position',new T.Float32BufferAttribute(this.pos,3));
  g.setAttribute('uv',new T.Float32BufferAttribute(this.uv,2));g.computeVertexNormals();return g;
 }
}

// Hard-edged, double-wick ship's lanterns. Each foot fits the actual chamfered
// brass rail cap in Art/Harbor/anchorage.py:slip, including the five reduced slips.
function furniture(){
 const blue=new Batch(),gold=new Batch(),light=new Batch();
 for(let j=0;j<6;j++)for(const side of [-1,1]){
  const a=j*sixth,ca=Math.cos(a),sa=Math.sin(a),size=j?.79:1.08;
  const x=side*7.5*(j?.79:1),y=.46-2.655*(j?.87:1),z=43.74+9.42*(j?.71:1);
  function point(i,h,r,ox,oz){
   const angle=(i+.5)*Math.PI/4,u=x+size*(ox+r*Math.sin(angle)),v=z+size*(oz+r*Math.cos(angle));
   return [ca*u+sa*v,y+size*h,ca*v-sa*u];
  }
  function band(to,low,r,high,t,ox=0,oz=0){
   for(let i=0;i<8;i++){
    const p=point(i,low,r,ox,oz),q=point(i+1,low,r,ox,oz),b=point(i+1,high,t,ox,oz),c=point(i,high,t,ox,oz);
    if(!r)to.face(p,b,c);else to.face(p,q,b,t?c:null);
   }
  }
  band(blue,0,.58,.33,.58);band(gold,.33,.58,.53,.36);band(blue,.53,.36,1.04,.24);
  band(gold,1.04,.24,1.39,.92);band(blue,1.39,.92,1.62,.92);band(gold,1.62,.92,1.7,.63);
  band(light,1.7,.63,2.04,.69);band(blue,2.04,.69,2.15,.69);band(light,2.15,.69,3.35,.59);
  for(const dx of [-.49,.49])for(const dz of [-.49,.49])band(gold,1.62,.078,3.46,.067,dx,dz);
  band(blue,3.35,.59,3.42,1);band(gold,3.42,1,3.59,1);band(blue,3.59,1,4.2,.24);
  band(gold,4.2,.24,4.43,.13);band(light,4.43,.13,4.65,.25);band(light,4.65,.25,5.09,0);
 }
 return [blue.mesh(),gold.mesh(),light.mesh()];
}

// A projected pair of crescents on the actual docking sphere. Only the light
// follows the inbound bearing. The lanterns and the six heavy slips never move.
function gate(barred){
 const batch=new Batch();
 function beam(p,q,w,t,phase){
  const d=q.clone().sub(p),u=new T.Vector3(d.y,-d.x,0).normalize();
  const v=new T.Vector3().crossVectors(u,d).setLength(.19);
  const pt=(o,width,sign)=>o.clone().addScaledVector(u,width).addScaledVector(v,sign).toArray();
  const a=pt(p,-w,1),b=pt(p,w,1),c=pt(q,t,1),e=pt(q,-t,1);
  const f=pt(p,-w,-1),g=pt(p,w,-1),h=pt(q,t,-1),k=pt(q,-t,-1);
  const face=(l,m,n,o)=>batch.face(l,m,n,o,phase,barred?.25:.75);
  face(a,b,c,e);face(g,f,k,h);face(b,g,h,c);face(f,a,e,k);face(f,g,b,a);face(e,c,h,k);
 }
 for(const side of [-1,1]){
  const sphere=(x,y)=>new T.Vector3(side*x,y,Math.sqrt(99*99-x*x-y*y));
  const arc=t=>sphere(14.3+7*Math.cos(t),4.8+16.2*Math.sin(t));
  for(let i=0;i<20;i++){
   const t=(i-9.5)*.145,power=1-Math.abs(t)/1.45;
   const width=.14+.38*power,phase=.36+.49*power;
   beam(arc(t-.063),arc(t+.063),width,width,phase);
   if(i%4===1||i%4===2){
    const x=14.3+7*Math.cos(t),y=4.8+16.2*Math.sin(t);
    beam(sphere(x+.94,y),sphere(x+1.54,y),.105,.105,phase);
   }
  }
  // Port broadside semaphore: twin inward tips or a pair of red crosses.
  for(const sign of [-1,1]){
   const far=sphere(28,4.8+sign*2.55),near=sphere(23.9,4.8-(barred?sign*2.55:0));
   beam(near,far,.48,barred?.48:.23,.88);
  }
  // Three outboard pairs. Broken tails lead IN to the gate, never on through it.
  for(let i=0;i<3;i++){
   const x=side*(20+i*2.7),z=110+i*13,phase=.26-i*.11;
   const point=(y,d=0)=>new T.Vector3(x,y,z+d);
   beam(point(-4.25),point(-2.4),.09,.83,phase);beam(point(-2.4),point(-.55),.83,.09,phase);
   beam(point(-5.75),point(-4.8),.08,.26,phase);
   if(!barred)for(const sign of [-1,1])beam(point(-2.4,1),point(-2.4+sign*1.35,5.7),.23,.08,phase-.035);
  }
 }
 const mesh=batch.mesh();
 mesh.attributes.position.setUsage(T.DynamicDrawUsage);
 mesh.userData.rest=mesh.attributes.position.array.slice();mesh.userData.opening=0;
 return mesh;
}

// Pivot both banks out for a ship lying abeam. Uniform scaling would move the
// 99 m boundary. Only update the unlit position stream on a change of heading.
function spread(mesh,angle){
 if(Math.abs(mesh.userData.opening-angle)<.001)return;
 const rest=mesh.userData.rest,p=mesh.attributes.position,c=Math.cos(angle),s=Math.sin(angle);
 for(let i=0;i<rest.length;i+=3){
  const x=rest[i],z=rest[i+2],turn=x>0?s:-s;
  p.array[i]=c*x+turn*z;p.array[i+2]=c*z-turn*x;
 }
 mesh.userData.opening=angle;p.needsUpdate=true;mesh.boundingSphere=null;
}

// A steady row for the physical glass and a revolving beam for the channel.
// Slide UVs, not geometry. No per-lantern materials, point lights or render targets.
function ramp(){
 const bytes=new Uint8Array(64*2*4);
 for(let i=0;i<128;i++){
  const v=Math.round(255*(i<64?.86:.12+.88*Math.cos((i+.5)*Math.PI/64)**10));
  bytes.set([v,v,v,255],i*4);
 }
 const tex=new T.DataTexture(bytes,64,2);tex.wrapS=T.RepeatWrapping;
 tex.minFilter=tex.magFilter=T.LinearFilter;tex.needsUpdate=true;return tex;
}
const origin=new T.Vector3(),up=new T.Vector3(0,1,0),pole=new T.Vector3(0,0,1);
export class Berth {
 constructor(portObject){
  this.port=portObject;this.root=new T.Group();this.root.name='Moonside / berth lights';this.port.add(this.root);
  this.glow=new T.MeshBasicMaterial({map:ramp()});
  const materials=[standard({color:0x273955,metalness:.62,roughness:.41}),
   standard({color:0xe59643,metalness:.72,roughness:.33}),this.glow];
  furniture().forEach((g,i)=>this.root.add(new T.Mesh(g,materials[i])));
  this.run=gate(false);this.stop=gate(true);this.gate=new T.Mesh(this.run,this.glow);this.root.add(this.gate);
  this.axis=new T.Vector3();this.right=new T.Vector3();this.aim=new T.Quaternion();this.basis=new T.Matrix4();this.reset();
 }
 reset(){this.root.visible=false;this.gate.visible=false;this.time=0;}
 draw(w,s,h,dt){
  const signal=read(w,s,h,this.port.position);
  this.root.visible=!!signal;if(!signal){this.gate.visible=false;return;}
  this.time=(this.time+dt)%100;
  const red=signal==='barred',speed=signal==='approach'?.65:signal==='clear'?.36:0;
  this.glow.map.offset.x=-this.time*speed;this.glow.color.fromArray(tint[signal]);
  if(red){
   const a=this.time*1.3*Math.PI;
   this.glow.color.multiplyScalar(.44+.56*Math.max(0,Math.cos(a),Math.cos(a-1.42))**16);
  }
  const axis=this.axis.set(-s.p.x,s.p.y,s.p.z).sub(this.port.position).applyQuaternion(this.aim.copy(this.port.quaternion).invert());
  const distance=axis.length();
  // Keep the port lanterns, not a projected approach lane, in crew sightlines.
  if(!atHelm(h)||!(red||speed)||distance<1){this.gate.visible=false;return;}
  axis.normalize();this.aim.setFromRotationMatrix(this.basis.lookAt(axis,origin,Math.abs(axis.y)>.9999?pole:up));
  const q=this.gate.quaternion;
  if(!this.gate.visible||Math.abs(q.dot(this.aim))<.98)q.copy(this.aim);else q.slerp(this.aim,1-Math.exp(-dt*16));
  this.gate.geometry=red?this.stop:this.run;this.gate.visible=true;
  const right=this.right.set(1,0,0).applyQuaternion(q).applyQuaternion(this.port.quaternion);
  const side=Math.abs(-s.f.x*right.x+s.f.y*right.y+s.f.z*right.z);
  spread(this.gate.geometry,.31*side*T.MathUtils.clamp((220-distance)/35,0,1));
 }
 dispose(){
  this.root.removeFromParent();this.gate.removeFromParent();
  this.run.dispose();this.stop.dispose();this.glow.map.dispose();
  for(const m of this.root.children){m.geometry.dispose();m.material.dispose();}
 }
}
