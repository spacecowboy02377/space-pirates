import * as T from 'three';

// The bridge carries the resolved E action, not the selected firing mount. Never
// pick a focus by distance: reach overlaps at the aft watches and at the hatch.
const cabin=['Climb to deck',...Array.from({length:8},(_,k)=>`Man ${k%2?'Starboard':'Port'} ${1+(k>>1)}`)];
const upper=['Close airlock • go below',...['Bow','Stern','Starboard','Windscreen'].map(post=>post+' lookout')];
export function stationState(world,ship,hand,ui){
 const inside=hand.room===0;
 const home=hand.aboard?world.ships.find(s=>s.id===hand.ship):ship;
 const index=(inside?cabin:upper).indexOf(ui.useLabel);
 if(!inside&&hand.room!==2&&hand.room!==6 || ship.id!==(hand.aboard||hand.ship) ||
    !home||home.mode===2||home.mode===3||home.mode===4||ship.mode===3||ship.mode===4||
    hand.hp<=0||hand.exiled||hand.job||hand.walk||ui.useLabel&&index<0)return {show:0,focus:0};
 let show=hand.aboard?1:inside?511:31;
 if(!hand.aboard)for(const other of world.people){
  if(other.ship===hand.ship&&other.hp>0&&(!other.bot||hand.bot)&&other.room===(inside?3:4))show&=~(2<<other.slot);
 }
 return {show,focus:index<0?0:show&(1<<index)};
}

// Solid, upward-facing cuts in the enamel. Coordinates are centimetres in
// ship space; heights are millimetres above the planks. No font, overlay or atlas.
const ink=0,bronze=1,brass=2,bone=3,port=4,starboard=5,glass=6,live=7;
const landing=[[0,14],[0,-8.55],[3.01,0],[0,-6.52]];
function enamel(){
 const rgba=new Uint8Array([1,3,6,255, 76,31,5,255, 188,81,12,255, 239,190,110,255,
                            240,14,4,255, 2,158,52,255, 3,112,106,255, 0,88,65,255]);
 const map=new T.DataTexture(rgba,8,1);map.needsUpdate=true;
 return new T.MeshBasicMaterial({map,color:new T.Color(2,2,2)});
}
function batch(parent,material,inside){
 const xyz=[],uv=[],faces=[],sites=[];
 let x,z,floor=inside?0:2;
 function cut(color,lift,...p){
  const first=xyz.length/3;
  const reverse=(p[2]-p[0])*(p[5]-p[1])>(p[3]-p[1])*(p[4]-p[0]);
  for(let i=0;i<p.length;i+=2){
   xyz.push(x+p[i]*.01,floor+lift*.001,z+p[i+1]*.01);uv.push((color+.5)/8,.5);
   if(i>=4){const end=first+i/2;faces.push(first,reverse?end:end-1,reverse?end-1:end);}
  }
 }
 const rect=(c,y,a,b,d,e)=>cut(c,y,a,b,a,e,d,e,d,b);
 function bevel(c,y,w,h,r){cut(c,y,-w+r,-h,-w,-h+r,-w,h-r,-w+r,h,w-r,h,w,h-r,w,-h+r,w-r,-h);}
 function tablet(w,h){bevel(bronze,91,w,h,14);bevel(brass,94,w-3,h-3,13);bevel(ink,97,w-7,h-7,11);}
 function battery(k,s){
  tablet(61,49);
  cut(s<0?port:starboard,100,52*s,-26,78*s,0,52*s,26);
  // Muzzle always points to the gun; the numeral is never reflected.
  cut(brass,101,-7*s,-3,-5*s,15,43*s,30,47*s,14,8*s,-3);
  cut(bone,104,33*s,31,42*s,34,49*s,13,40*s,10);
  cut(brass,101,-9*s,-24,-2*s,-7,22*s,-7,32*s,-24);
  cut(brass,104,0,-19,5*s,-8,16*s,-5,27*s,-10,30*s,-21,24*s,-31,12*s,-34,3*s,-29);
  cut(ink,108,6*s,-20,15*s,-11,24*s,-20,15*s,-29);
  const n=(k>>1)+1,a=-31*s;
  if(n===1){rect(bone,103,a-5,-28,a+5,28);cut(bone,103,a-14,11,a-5,13,a-5,28,a-14,21);return;}
  if(n!==4){rect(bone,103,a-14,18,a+14,28);rect(bone,103,a-14,-28,a+14,-18);}
  rect(bone,103,a-14,-5,a+14,5);
  rect(bone,103,a+4,5,a+14,n===4?28:18);
  if(n===4)rect(bone,103,a-14,5,a-4,28);
  const l=a+(n===2?-14:4);rect(bone,103,l,n===4?-28:-18,l+10,-5);
 }
 function lookout(k){
  tablet(55,49);
  cut(brass,101,-42,7,-22,24,0,29,22,24,42,7,22,-10,0,-15,-22,-10);
  cut(ink,104,-19,7,-13,20,0,25,13,20,19,7,13,-6,0,-11,-13,-6);
  cut(glass,108,-13,7,0,20,13,7,0,-6);
  cut(bone,111,-4,10,2,16,8,10,2,4);
  for(let j=0;j<=k;j++){const t=(2*j-k)*8;rect(bone,103,t-5,-34,t+5,-22);}
  if(k===2)cut(brass,100,-19,44,0,62,19,44);
  else cut(brass,100,50,-18,69,0,50,18);
 }
 function hatch(sign){
  bevel(bronze,107,50,54,14);bevel(brass,111,47,51,13);bevel(ink,116,43,47,11);
  for(const s of [-1,1])rect(glass,119,28*s,-25,36*s,25);
  cut(bone,119,-25,6*sign,0,37*sign,25,6*sign);
  rect(bone,119,-8,6*sign,8,-18*sign);rect(brass,120,-22,-25*sign,22,-35*sign);
 }
 function brackets(w,h){
  for(const a of [-1,1])for(const b of [-1,1]){
   // Broken corners leave the pad ID, tread and the centre of the rose visible.
   for(const inset of [0,3]){
    const u=w-inset,v=h-inset,t=16-2*inset,c=inset?live:ink,y=inset?118:114;
    cut(c,y,a*(w-44),b*v,a*(u-14),b*v,a*(u-14-t),b*(v-t),a*(w-44),b*(v-t));
    cut(c,y,a*(u-14),b*v,a*u,b*(v-14),a*(u-t),b*(v-14-t),a*(u-14-t),b*(v-t));
    cut(c,y,a*u,b*(v-14),a*u,b*(h-44),a*(u-t),b*(h-44),a*(u-t),b*(v-14-t));
   }
  }
 }
 for(let k=-1;k<(inside?8:4);k++){
  const start=faces.length,side=k%2?1:-1;
  const [sx,sz]=k<0?[0,0]:inside?[2.55*side,10-6*(k>>1)]:landing[k];
  if(k<0){x=0;z=inside?-.95:-1.60;hatch(inside?1:-1);}
  else if(inside){x=sx-1.29*side;z=sz;battery(k,side);}
  else {x=sx-(k===2?.33:1.27);z=sz+(k===2?-1.24:k===1?.14:0);lookout(k);}
  const idle=faces.length;x=sx;z=sz;
  if(k<0)brackets(inside?105:113,inside?159:113);
  else brackets(inside?72:62,inside?89:66);
  sites.push({start,idle,end:faces.length});
 }
 const geometry=new T.BufferGeometry();
 geometry.setAttribute('position',new T.Float32BufferAttribute(xyz,3));
 geometry.setAttribute('uv',new T.Float32BufferAttribute(uv,2));
 geometry.setIndex(new T.BufferAttribute(new Uint16Array(faces.length),1).setUsage(T.DynamicDrawUsage));
 // Direct meshes in Shipyard.interior are the static fitting batches. Keep
 // this changing instrument separate, on the same interpolated room transform.
 const mount=new T.Group(),mesh=new T.Mesh(geometry,material);
 mount.name='Companionway / signals';mesh.name='Signal enamel';
 mesh.scale.x=-1;mesh.visible=false;mount.add(mesh);parent.add(mount);
 let lastShow=0,lastFocus=0;
 return {mesh,mount,display(show,focus){
  mesh.visible=show!==0;
  if(!show||show===lastShow&&focus===lastFocus)return;
  lastShow=show;lastFocus=focus;
  let count=0;
  for(let i=0;i<sites.length;i++)if(show&(1<<i)){
   const s=sites[i],stop=focus&(1<<i)?s.end:s.idle;
   for(let j=s.start;j<stop;j++)geometry.index.array[count++]=faces[j];
  }
  geometry.setDrawRange(0,count);geometry.index.needsUpdate=true;
 }};
}
export class Stations {
 constructor(cabin,weather){
  this.material=enamel();this.lower=batch(cabin,this.material,true);this.upper=batch(weather,this.material,false);
 }
 draw(world,ship,hand,ui){
  if(!this.material)return;
  const {show,focus}=stationState(world,ship,hand,ui);
  this.lower.display(hand.room===0?show:0,focus);this.upper.display(hand.room===0?0:show,focus);
 }
 reset(){this.lower.mesh.visible=this.upper.mesh.visible=false;}
 dispose(){
  if(!this.material)return;
  this.reset();
  for(const {mesh,mount} of [this.lower,this.upper]){mount.removeFromParent();mesh.geometry.dispose();}
  this.material.map.dispose();this.material.dispose();this.material=null;
 }
}
