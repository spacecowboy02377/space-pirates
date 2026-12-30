import * as T from 'three';

// Engraver's centre lines, pairs of x/z digits, bottom up. No font or sign texture.
const type='ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_';
const die=[
 '003960 1353','000959686655056564615000','6859190801105061','00094967624000','69090060 0545',
 '000969 0545','68591908011050616434','0009 6069 0565','0969 3930 0060','196961501001',
 '0009 0369 2460','090060','0009346960','00096069','011050616859190801',
 '00095968665505','011050616859190801 3360','00095968665505 3560','685919080615556461501001','0969 3930',
 '090110506169','093069','0910345069','0960 0069','093469 3430','09690060',
 '011050616859190801 1257','173930 1050','0819596866020060','095968665564615000 5515','190464 5950',
 '690905556461501001','59190801105061645505','096920','15556668591908061504011050616455','10506168591908061565',
 '0565','0060'
];
const hues={2:'57EFFF',5:'FF89BE',10:'FF9965',24:'C899FF'};
const ink=0,gold=1,bone=2,enamel=3;

// Millimetres about the scribed centre. Keep the tread below the king-plank inlay.
function stamp(ship,who){
 const batches=[0,1,2,3].map(()=>({pos:[],uv:[],idx:[]}));
 function face(slot,lift,...points){
  const {pos,uv,idx}=batches[slot],a=pos.length/3;
  const flip=(points[2]-points[0])*(points[5]-points[1])>(points[3]-points[1])*(points[4]-points[0]);
  for(let j=0;j<points.length;j+=2){
   const x=points[j],z=points[j+1],n=pos.length/3;
   pos.push(x*.001,(Array.isArray(lift)?lift[j/2]:lift)*.001,(z+2755)*.001);uv.push(x*.0007,z*.0007);
   if(j>=4)idx.push(a,flip?n:n-1,flip?n-1:n);
  }
 }
 const rim=(w,h,r)=>[-w+r,-h,-w,-h+r,-w,h-r,-w+r,h,w-r,h,w,h-r,w,-h+r,w-r,-h];
 const edge=rim(1380,655,198),lip=rim(1332,607,172);
 for(let j=0;j<16;j+=2){
  const k=(j+2)%16;
  face(gold,[0,0,19,19],edge[j],edge[j+1],edge[k],edge[k+1],lip[k],lip[k+1],lip[j],lip[j+1]);
 }
 face(gold,19,...lip);face(ink,21,...rim(1296,572,150));
 for(const s of [-1,1]){
  for(const t of [-1,1]){
   const x=1227*s,z=403*t;
   face(gold,24,x-34,z,x,z+51,x+34,z,x,z-51);
  }
  face(gold,24,492*s,407,998*s,366,1115*s,407,998*s,448);
  face(enamel,24,371*s,407,424*s,471,477*s,407,424*s,343);
 }
 // Twin curtains, recurved knife, three tines, violet death's head.
 const crest=(...p)=>face(enamel,25,...p.map((v,i)=>i%2?407+v*1.16:-181+v*1.22));
 switch(ship.design){
  case 2:for(const s of [-1,1]){crest(0,18,s*142,121,s*91,13);crest(0,-14,s*91,-16,s*35,-113);}break;
  case 5:crest(-133,-73,-11,-72,44,-9,8,22);crest(-133,-73,-94,55,8,22);crest(-11,-72,121,71,107,118,8,22);break;
  case 10:crest(-19,-113,19,-113,19,63,0,128,-19,63);for(const s of [-1,1])crest(0,-88,s*103,-4,s*113,91,s*56,7,0,-24);break;
  case 24:crest(-107,-12,-109,55,-61,115,61,115,109,55,107,-12,56,-60,-56,-60);
   for(const s of [-1,1])face(ink,28,-181+s*14,442,-181+s*106,468,-181+s*81,386,-181+s*26,386);
   for(const x of [-41,0,41])crest(x-14,-100,x+14,-100,x+14,-46,x-14,-46);break;
 }
 function letters(text,centre,z,width,height,advance,slot){
  const sx=Math.min(advance,width/(text.length*10-4)),sy=height/11;
  let x=centre-(text.length*10-4)*sx/2;
  for(let i=0;i<text.length;i++){
   const ch=text[i];
   for(const path of die[type.indexOf(ch)]?.split(' ')||[]){
    for(let j=2;j<path.length;j+=2){
     const u=+path[j-2],v=+path[j-1],dx=path[j]-u,dz=path[j+1]-v;
     const l=Math.hypot(dx,dz),a=dx/l,b=dz/l,rx=1.02,ry=.88;
     const pt=(t,s)=>[x+(u+a*t-b*rx*s)*sx,z+(v-4.5+b*t+a*ry*s)*sy];
     face(slot===gold&&i<4?gold:bone,26,...pt(-.72,1),...pt(-.72,-1),...pt(l+.72,-1),...pt(l+.72,1));
    }
   }
   x+=10*sx;
  }
 }
 letters(String(ship.design).padStart(2,'0'),172,407,285,249,18,bone);
 letters(ship.name.toUpperCase(),0,35,2390,367,26,bone);
 letters('CAPT '+who,0,-343,2340,286,19,gold);
 return batches;
}

export class Nameboard {
 constructor(cabin,yard){
  this.yard=yard;this.root=new T.Group();this.root.name='Companionway / commission';
  this.root.scale.x=-1;this.root.visible=false;cabin.add(this.root);
 }
 draw(w,s,h){
  if(h.room!==0||s.id!==(h.aboard||h.ship)||s.mode===3||s.mode===4||!hues[s.design]){this.root.visible=false;return;}
  const p=w.people.find(v=>v.ship===s.id&&v.rank===2),name=p?.name,id=p?.id;
  this.root.visible=true;
  if(this.design===s.design&&this.name===name&&this.id===id)return;
  const who=!p?'VACANT':name&&/^[A-Za-z0-9 _-]{1,18}$/.test(name)?name.toUpperCase():(id<0?'B':'P')+Math.abs(id);
  const m=[this.yard.surface('metal','102035',.06),this.yard.surface('gold','FFBD64',.64),
           this.yard.surface('metal','FFEEC7',.56),this.yard.surface('glass',hues[s.design],.85)];
  for(const mesh of this.root.children)mesh.geometry.dispose();this.root.clear();
  stamp(s,who).forEach(({pos,uv,idx},i)=>{
   const g=new T.BufferGeometry();g.setAttribute('position',new T.Float32BufferAttribute(pos,3));
   g.setAttribute('uv',new T.Float32BufferAttribute(uv,2));g.setIndex(idx);g.computeVertexNormals();
   const mesh=new T.Mesh(g,m[i]);mesh.receiveShadow=true;this.root.add(mesh);
  });
  this.design=s.design;this.name=name;this.id=id;
 }
}
