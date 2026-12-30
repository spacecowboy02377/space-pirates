import * as T from 'three';

// Same stamped parts and linear palette as Client/Manometer.cs. Dimensions in mm;
// the dial looks aft (-Z). Mirror the complete instrument once, not the scale.
const ink=0,iron=1,umber=2,bronze=3,brass=4,edge=5,bone=6,sea=7,ember=8,signal=9;
const rad=Math.PI/180,low=28,bearing=kpa=>2.5*kpa-125;
const polar=(r,a,lift)=>[r*Math.sin(a*rad),r*Math.cos(a*rad),-lift];
function finish(){
 const map=new T.DataTexture(new Uint8Array([
  1,3,6,255, 7,14,21,255, 34,12,3,255, 104,46,10,255, 194,98,19,255,
  255,182,58,255, 222,210,151,255, 5,150,141,255, 184,28,6,255, 255,33,4,255
 ]),10,1);map.needsUpdate=true;
 return new T.MeshBasicMaterial({map});
}
class Die {
 constructor(){this.xyz=[];this.uv=[];this.faces=[];}
 cut(c,...points){
  const start=this.xyz.length/3;
  for(const [x,y,z] of points){
   const i=this.xyz.length/3;
   this.xyz.push(.001*x,.001*y,.001*z);this.uv.push((c+.5)/10,.5);
   if(i>=start+2)this.faces.push(start,i-1,i);
  }
 }
 disk(c,r,lift,n,x=0,y=0){
  const rim=[];
  for(let i=0;i<n;i++){
   const [u,v,z]=polar(r,360*i/n,lift);rim.push([u+x,v+y,z]);
  }
  this.cut(c,...rim);
 }
 arc(c,r1,r2,lift,start,end,n){
  for(let i=0;i<n;i++){
   const a=start+(end-start)*i/n,b=start+(end-start)*(i+1)/n;
   this.cut(c,polar(r1,a,lift),polar(r2,a,lift),polar(r2,b,lift),polar(r1,b,lift));
  }
 }
 // Straight bronze unions meet the existing pressure-door lintel at z=16.698.
 rail(c,x1,x2,r,front){
  const p=(x,y,z)=>[x,.8*y+.6*z,-.6*y+.8*z];
  this.cut(c,p(x1,-r,front),p(x1,r,front),p(x2,r,front),p(x2,-r,front));
  this.cut(c+1,p(x1,r,front),p(x1,r,336),p(x2,r,336),p(x2,r,front));
  for(const x of [x1,x2]){
   const a=x===x1?r:-r;
   this.cut(iron,p(x,a,front),p(x,-a,front),p(x,-a,336),p(x,a,336));
  }
 }
 face(){
  this.rail(umber,-685,685,43,124);
  for(const s of [-1,1])this.rail(bronze,590*s-41,590*s+41,67,109);
  for(let i=0;i<40;i++){
   const a=i*9,b=a+9,shade=i<6||i>=30?brass:i<12||i>=24?bronze:umber;
   this.cut(iron,polar(500,a,-14),polar(500,a,-136),polar(500,b,-136),polar(500,b,-14));
   this.cut(shade,polar(475,a,12),polar(500,a,-14),polar(500,b,-14),polar(475,b,12));
   this.cut(shade+1,polar(418,a,12),polar(475,a,12),polar(475,b,12),polar(418,b,12));
   this.cut(bronze,polar(403,a,0),polar(418,a,12),polar(418,b,12),polar(403,b,0));
  }
  this.disk(ink,404,0,40);
  for(let i=0;i<8;i++){
   const [x,y]=polar(447,22.5+45*i,0);
   this.disk(iron,24,15,6,x,y);this.disk(edge,12,18,6,x,y);
  }
  // The broken sector and long 28 kPa index still read without colour.
  for(let i=0;i<4;i++)this.arc(ember,324,381,5,bearing(7*i),bearing(7*i+5.5),3);
  this.arc(sea,336,381,5,bearing(low)+3,bearing(100),24);
  for(let i=0;i<=20;i++){
   const a=bearing(i*5),major=i%5===0,d=major?3:1.8;
   this.arc(major?bone:brass,major?239:277,312,6,a-d,a+d,1);
  }
  this.arc(bone,303,390,9,bearing(low)-2,bearing(low)+2,1);
  this.arc(bronze,365,380,5,145,215,10);
 }
 pointer(){
  // A counterweight and a two-facet spear, with an ink keyline over the arcs.
  this.disk(bronze,47,14,10,0,-95);
  this.cut(ink,[-46,-86,-17],[-52,264,-17],[0,392,-17],[52,264,-17],[46,-86,-17]);
  this.cut(edge,[-29,-85,-21],[-35,254,-21],[0,362,-21],[0,-85,-21]);
  this.cut(brass,[0,-85,-21],[0,362,-21],[35,254,-21],[29,-85,-21]);
  this.disk(umber,79,24,16);this.disk(edge,61,28,16);this.disk(iron,32,32,10);
 }
 flag(){
  for(let i=0;i<2;i++)for(const s of [-1,1]){
   const y=-136-93*i,x=s*143;
   const side=[[0,y-62,-12],[x,y,-12],[x,y-62,-12],[0,y-124,-12]];
   this.cut(i===0?signal:edge,...(s===1?side:side.reverse()));
  }
 }
 strike(root,mat,name){
  const g=new T.BufferGeometry();g.setIndex(this.faces);
  g.setAttribute('position',new T.Float32BufferAttribute(this.xyz,3));
  g.setAttribute('uv',new T.Float32BufferAttribute(this.uv,2));
  const part=new T.Mesh(g,mat);part.name=name;root.add(part);
  this.xyz=[];this.uv=[];this.faces=[];return part;
 }
}
export class Manometer {
 constructor(cabin){
  const root=this.root=new T.Group(),die=new Die(),mat=finish();
  root.name='Fore lock / manometer';root.position.set(0,3.177,16.362);
  root.rotation.x=Math.atan2(3,4);root.scale.x=-1;root.visible=false;
  die.face();die.strike(root,mat,'Lock / turned bezel');
  die.pointer();this.needle=die.strike(root,mat,'Lock / brass hand');
  die.flag();this.flag=die.strike(root,mat,'Lock / low pressure');
  cabin.add(root);
 }
 draw(ship,hand){
  if(!this.root)return;
  const kpa=ship.pressure;
  if(hand.room!==0||ship.id!==(hand.aboard||hand.ship)||ship.mode===3||ship.mode===4||!Number.isFinite(kpa)){
   this.reset();return;
  }
  this.root.visible=true;
  // Absolute position: neither a room change nor a new hull inherits a stale reading.
  if(this.last===kpa)return;
  this.last=kpa;this.needle.rotation.z=-bearing(Math.max(0,Math.min(kpa,100)))*rad;
  this.flag.visible=kpa<=low;
 }
 reset(){if(this.root)this.root.visible=false;this.last=undefined;}
 dispose(){
  if(!this.root)return;
  this.reset();this.root.removeFromParent();
  for(const part of this.root.children)part.geometry.dispose();
  const mat=this.needle.material;mat.map.dispose();mat.dispose();
  this.root=this.needle=this.flag=null;
 }
}
