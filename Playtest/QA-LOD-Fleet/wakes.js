import * as T from 'three';
import fleet from '../../Art/Anchors/fleet.json' with {type:'json'};

// Mirror the measured positions AND normals once. Keep the bank in its own damage root.
const local=([x,y,z])=>new T.Vector3(-x,y,z);
const forward=new T.Vector3(0,0,1);
const clamp=x=>Math.max(0,Math.min(1,x));
const size=64, maps=new Map();

// Three linear-light tiles: a feathered throat, a longitudinal falloff and the
// luminous face of a chamfered slit. Transparent colour (rather than adding pure
// red to the existing blue glass) keeps the Ghost violet even looking straight aft.
function atlas(ghost){
 if(maps.has(ghost))return maps.get(ghost);
 const rgba=new Uint8Array(size*size*3*4);
 for(let tile=0,k=0;tile<3;tile++)for(let j=0;j<size;j++)for(let i=0;i<size;i++){
  const x=Math.abs(2*i/(size-1)-1),t=j/(size-1),y=Math.abs(2*t-1);
  let a,heat;
  if(tile===0){
   const r=x*x+y*y;a=.44*clamp(1-r)**3;heat=.55*clamp(1-4*r);
  }else if(tile===1){
   const core=Math.exp(-14*x*x),edge=clamp(1-x*x)**3;
   a=(.52*core+.23*edge)*(1-t)**1.75;heat=core*(1-t)**3;
  }else{
   a=.995*clamp((1-x-.11*y)*32)*clamp((1-y)*10);heat=.16+.84*(1-y*y)**3*(1-x**4);
  }
  rgba[k++]=255*(ghost ? .16+.14*heat : .025+.56*heat);
  rgba[k++]=255*(ghost ? .015+.083*heat : .35+.56*heat);
  rgba[k++]=255;rgba[k++]=255*a;
 }
 const map=new T.DataTexture(rgba,size,3*size);
 map.magFilter=map.minFilter=T.LinearFilter;map.needsUpdate=true;maps.set(ghost,map);return map;
}

// Intersect feathered sheets instead of enclosing a solid surface. All three
// slits of a transom bank share one draw; scaling Z never moves their mouths.
function plume(a){
 const pos=[],uv=[],indices=[];
 function quad(tile,p,q,r,s){
  const k=pos.length/3;pos.push(...p,...q,...r,...s);indices.push(k,k+1,k+2,k,k+2,k+3);
  const pad=.5/size,lo=(tile+pad)/3,hi=(tile+1-pad)/3;
  uv.push(pad,lo,1-pad,lo,1-pad,hi,pad,hi);
 }
 function face(tile,y,w,h){
  const z=.005;
  quad(tile,[-w,y-h,z],[w,y-h,z],[w,y+h,z],[-w,y+h,z]);
 }
 function trail(x,y,w,h,l){
  quad(1,[x-w,y-h,0],[x+w,y+h,0],[.5*x+.68*w,y+.68*h,l],[.5*x-.68*w,y-.68*h,l]);
 }
 if(a.slats){
  for(const slit of a.slats){
   const y=slit.center[1]-a.center[1],w=.5*slit.size[0],h=.5*slit.size[1],l=y===0?1:.86;
   face(2,y,w,h);face(0,y,w*1.35,h*2.9);
   trail(0,y,w*1.12,0,l);
   for(const dx of [-.56,0,.56])trail(w*dx,y,0,h*2.15,l*(1-.32*Math.abs(dx)));
  }
 }else{
  const radius=a.coreRadius??a.size[0]*.29;
  face(0,0,2.2*radius,2.2*radius);
  for(let j=0;j<3;j++)trail(0,0,1.85*radius*Math.cos(j*Math.PI/3),1.85*radius*Math.sin(j*Math.PI/3),1);
 }
 const geo=new T.BufferGeometry();geo.setIndex(indices);
 geo.setAttribute('position',new T.Float32BufferAttribute(pos,3));geo.setAttribute('uv',new T.Float32BufferAttribute(uv,2));
 return geo;
}

export class IonWake {
 constructor(model,ship){
  const hull=fleet[String(ship.design).padStart(2,'0')];
  this.time=0;
  this.jets=[...hull.drives,...hull.trim].map((a,i)=>{
   const m=new T.MeshBasicMaterial({map:atlas(ship.design===24),transparent:true,depthWrite:false,side:T.DoubleSide});
   m.forceSinglePass=true;
   const mesh=new T.Mesh(plume(a),m);
   mesh.name=a.exit?'Trim pulse':'Ion wake';mesh.renderOrder=3;mesh.visible=false;
   mesh.position.copy(local(a.exit??a.center));
   mesh.quaternion.setFromUnitVectors(forward,local(a.direction).normalize());
   model.getObjectByName(a.group).add(mesh);
   return {a,mesh,phase:ship.id*1.37+i*2.11};
  });
 }
 mount(model){for(const {a,mesh} of this.jets)model.getObjectByName(a.group).add(mesh);}
 draw(s,dt){
  // Integrate render time, not the 10 Hz network snapshots. A positive mixer
  // selects diagonal pairs for turns and the bow/stern pair for lift/descent.
  this.time+=dt;
  const live=!s.docked&&s.mode===0;
  for(const {a,mesh,phase} of this.jets){
   const input=a.exit?a.yaw*(s.yaw??0)+a.pitch*(s.pitch??0):Math.abs(s.throttle??0);
   mesh.visible=live&&input>.04;if(!mesh.visible)continue;
   const power=clamp((input-.04)/.96),t=this.time,m=mesh.material;
   if(a.exit){
    const pulse=(.5+.5*Math.sin(21*t+phase))**2;
    mesh.scale.z=(.35+power)*(.58+.42*pulse);
    m.opacity=(.28+.72*power)*(.33+.67*pulse);m.color.setScalar(3.9);
   }else{
    const ripple=.065*Math.sin(18*t+phase)+.034*Math.sin(31*t-phase);
    mesh.scale.z=(a.slats?4.2:7.2)*(.24+.76*power)*(1+ripple);
    m.opacity=Math.min(1,power*12)*(a.slats ? .94+.06*power : .68+.32*power);
    m.color.setScalar((1.52+1.16*power)*(1+ripple));
   }
  }
 }
 dispose(){
  for(const {mesh} of this.jets){mesh.removeFromParent();mesh.geometry.dispose();mesh.material.dispose();}
 }
}
