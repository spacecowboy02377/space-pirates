import * as T from 'three';

const {sin,cos,sqrt,abs,floor,min,max}=Math;
const GRAINS=24;
function ease(x){x=min(1,max(0,x));return x*x*(3-2*x);}
const PORT=new T.Vector3(0,1312*cos(-.05),1312*sin(-.05)); // Orbit.Port()
function openWater(w,s,h){
 if(h.room!==1||h.rank!==2||h.hp<=0||h.ship!==s.id||s.docked||s.mode!==0||h.exiled||h.aboard||h.mine)return 0;
 const fade=ease((PORT.distanceTo(s.p)-99)/42);
 let nearest=84*84;
 for(let i=0;i<w.nodes.length;i++){
  const n=w.nodes[i];if(n.cool>0)continue;
  const x=n.p.x-s.p.x,y=n.p.y-s.p.y,z=n.p.z-s.p.z;nearest=min(nearest,x*x+y*y+z*z);
 }
 return fade*ease((sqrt(nearest)-54)/30);
}

// Simulation/Space.cs: Orbit.Wind(s.p, w.Time()). Evaluate the cross product
// in simulation axes, reflecting only the result for Flight's right-handed view.
function current(p,t,out){
 const inv=1/sqrt(p.x*p.x+p.y*p.y+p.z*p.z),x=p.x*inv,y=p.y*inv,z=p.z*inv;
 out.set(-(.65*(.28*z-.13*y)+.62*sin(t*.14+z*4)),
   .65*(.13*x-z)+.36*cos(t*.09),.65*(y-.28*x)+.55*cos(x*5+t*.08));
 return out.lengthSq()<1e-10?out.set(0,0,0):out.normalize();
}
function palette(){
 const pixels=new Uint8Array(16*4*4);
 for(let y=0;y<4;y++)for(let x=0;x<16;x++){
  const i=(16*y+x)*4;
  pixels.set(y<2?[145,193,207]:[226,171,103],i);
  pixels[i+3]=y%2*255*ease(1-abs(2*x/15-1));
 }
 const map=new T.DataTexture(pixels,16,4);map.minFilter=map.magFilter=T.LinearFilter;map.needsUpdate=true;return map;
}

// Expand only across the wind, using the active view rather than last frame's
// camera. Projected length and foreshortening remain entirely in world space.
const vertexShader=`
 attribute float span;
 uniform vec3 flow;
 varying vec2 pigment;
 void main(){
  vec3 eye=(modelViewMatrix*vec4(position,1.)).xyz;
  vec3 side=cross(mat3(modelViewMatrix)*flow,eye);
  float depth=-eye.z;
  float clear=smoothstep(24.,50.,depth)*smoothstep(.10,.25,length(eye.xy)/max(1.,depth));
  float transparent=floor(uv.y*2.)*.5+.125;
  pigment=vec2(uv.x,mix(transparent,uv.y,clear));
  float width=span*clamp(depth/85.,.5,1.65);
  eye+=side*(width*inversesqrt(max(.000001,dot(side,side))));
  gl_Position=projectionMatrix*vec4(eye,1.);
 }`;
const fragmentShader=`
 uniform sampler2D metal;
 varying vec2 pigment;
 void main(){
  gl_FragColor=texture2D(metal,pigment);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
 }`;

export class Slipstream {
 constructor(scene){
  this.flow=new T.Vector3();this.head=new T.Vector3();this.target=new T.Vector3();this.frame=-1;
  const material=new T.ShaderMaterial({vertexShader,fragmentShader,transparent:true,depthWrite:false,side:T.DoubleSide,
   uniforms:{metal:{value:palette()},flow:{value:this.flow}}});
  material.forceSinglePass=true;
  const geometry=new T.BufferGeometry(),index=new Uint16Array(GRAINS*18);
  for(let i=0,j=0;i<GRAINS*8;i+=8)for(let k=i;k<i+6;k+=2){
   index[j++]=k;index[j++]=k+1;index[j++]=k+2;index[j++]=k+2;index[j++]=k+1;index[j++]=k+3;
  }
  this.data=new T.InterleavedBuffer(new Float32Array(GRAINS*8*6),6).setUsage(T.DynamicDrawUsage);
  geometry.setIndex(new T.BufferAttribute(index,1));
  geometry.setAttribute('position',new T.InterleavedBufferAttribute(this.data,3,0));
  geometry.setAttribute('uv',new T.InterleavedBufferAttribute(this.data,2,3));
  geometry.setAttribute('span',new T.InterleavedBufferAttribute(this.data,1,5));
  geometry.boundingSphere=new T.Sphere(new T.Vector3(),90);
  const mesh=this.mesh=new T.Mesh(geometry,material);mesh.name='Solar wind / metallic dust';
  mesh.renderOrder=3;mesh.visible=false;scene.add(mesh);
 }
 pair(distance,width,alpha){
  const {head,flow}=this,a=this.data.array;
  const x=head.x-flow.x*distance,y=head.y-flow.y*distance,z=head.z-flow.z*distance,v=(this.ink+.5+alpha)*.25;
  let j=this.cursor;
  a[j++]=x;a[j++]=y;a[j++]=z;a[j++]=.5/16;a[j++]=v;a[j++]=-width;
  a[j++]=x;a[j++]=y;a[j++]=z;a[j++]=15.5/16;a[j++]=v;a[j++]=width;
  this.cursor=j;
 }
 draw(w,s,h,dt){
  const {mesh,head,flow,target}=this;if(!mesh)return;
  const clear=openWater(w,s,h);
  if(!(clear>0)||!(current(s.p,w.frame/30,flow).lengthSq()>.5)){this.reset();return;}
  // Match the local Vessel's translation, including its capped extrapolation.
  // Interpolate phase for at most one 10 Hz snapshot. Wind itself is authoritative.
  target.set(-s.p.x,s.p.y,s.p.z);
  const cut=this.frame<0||w.frame<this.frame||w.frame-this.frame>9||this.holder!==s.id||target.distanceToSquared(mesh.position)>62*62;
  this.tick=cut?w.frame:min(w.frame+3,max(w.frame,this.tick+max(0,dt)*30));
  this.extra=!cut&&w.frame===this.frame?min(.09,this.extra+max(0,dt)):0;
  target.x-=s.v.x*this.extra;target.y+=s.v.y*this.extra;target.z+=s.v.z*this.extra;
  mesh.position.lerp(target,cut?1:1-Math.exp(-26*dt));
  this.frame=w.frame;this.holder=s.id;mesh.visible=true;this.cursor=0;
  for(let i=0;i<GRAINS;i++){
   const life=81+i*29%46,age=(this.tick+37*i+13)/life,phase=age-floor(age);
   const y=(i+.5)*(2/GRAINS)-1,r=sqrt(1-y*y),a=2.399963*i+.48*sin(i*1.71+floor(age)*1.34);
   head.set(-r*cos(a),y,r*sin(a)).multiplyScalar(44+i*17%25).addScaledVector(flow,(phase-.5)*(24+i*13%8));
   const gleam=.5+.5*cos(phase*10+i*2.13);
   const alpha=clear*ease((head.length()-35)/8)*ease(phase*5)*ease((1-phase)*5)*(.40+.25*gleam**4);
   const width=.14+.012*(i*5%7),length=1.43+.16*(i*7%9);
   this.ink=i%4===0?2:0;
   this.pair(length,width*.16,0);this.pair(length*.25,width*.68,alpha*.48);
   this.pair(.18,width,alpha);this.pair(0,width*.06,0);
  }
  this.data.needsUpdate=true;
 }
 reset(){this.frame=-1;if(this.mesh)this.mesh.visible=false;}
 dispose(){
  const {mesh}=this;if(!mesh)return;
  this.reset();mesh.removeFromParent();mesh.geometry.dispose();
  mesh.material.uniforms.metal.value.dispose();mesh.material.dispose();
  this.mesh=this.data=null;
 }
}
