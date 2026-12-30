import * as T from 'three';

// Unit tip radius, position/rotation/scale owned by Orrery. Only immutable buffers
// and finishes are retained; neither the deposit id nor the scene enters the cache.
const geometries=new Array(16), finishes=new Array(2);
const vec=(x=0,y=0,z=0)=>new T.Vector3(x,y,z);
const mul=(p,k)=>p.clone().multiplyScalar(k);
const mix=(a,b,t)=>a.clone().lerp(b,t);
const prism=[[-1,0],[-.46,-.84],[.53,-.84],[1,0],[.46,.84],[-.53,.84]];
const chisel=[[-1,-.52],[.75,-.52],[1,-.33],[1,.52],[-.75,.52],[-1,.33]];

function strata(r,variant){
  // Turn the joints BEFORE shearing the stone; the beds follow the new faults.
  const yaw=(variant-1)*2.4,co=Math.cos(yaw),si=Math.sin(yaw);
  const phase=6.28*r()+yaw,sx=1.01+.2*r(),sy=.75+.18*r(),sz=.8+.16*r();
  const points=[];
  for(let i=0;i<Joints.length;i+=3){
    const a=Joints[i]*.001,b=Joints[i+1]*.001,c=Joints[i+2]*.001;
    const x=co*a+si*c,y=variant&2?si*a-co*c:b,z=variant&2?b:co*c-si*a;
    const d=.93+.095*Math.sin(4*x+2*z+phase)+.072*Math.cos(6*y-3*z-phase)
      +.044*Math.sin(11*x-8*y+7*z+phase)+.087*(r()-.5);
    points.push(vec(sx*x+.16*y+.105*y*z,sy*y-.053*x*z,sz*z+.093*x*y).multiplyScalar(d));
  }
  return points;
}

function plates(parts,points,r){
  const stone=parts[0];
  for(let k=0;k<Rings.length;){
    const count=Rings[k++],bed=[],toe=[],rim=[],center=vec();
    for(let i=0;i<count;i++){
      const p=points[Math.abs(Rings[k+i])-1];
      bed.push(p);center.add(p);
    }
    center.divideScalar(count);
    const h=.012+.105*r()**2;
    const crown=mul(center,1+h+.065*r());
    for(let i=0;i<count;i++){
      const w=.026+.097*r()**2;
      toe.push(mix(bed[i],center,w));
      rim.push(mix(bed[i],center,w+.048+.14*r()).multiplyScalar(1+h*(.5+r())));
    }
    for(let i=0;i<count;i++){
      const j=(i+1)%count;
      // The vein IS the recessed floor of the fracture, not a coplanar decal.
      const floor=parts[Rings[k+i]<0?2:0];
      floor.push(bed[i],bed[j],toe[j],bed[i],toe[j],toe[i]);
      stone.push(toe[i],toe[j],rim[j],toe[i],rim[j],rim[i],rim[i],rim[j],crown);
    }
    k+=count;
  }
}

function fan(ore,at,height,count,gold,r){
  const normal=at.clone().normalize(),east=vec().crossVectors(normal,vec(0,1,0)).normalize();
  const north=vec().crossVectors(normal,east),spin=6.28*r();
  const section=gold?prism:chisel;
  for(let q=0;q<count;q++){
    const angle=spin+q*2.4,radial=mul(east,Math.cos(angle)).addScaledVector(north,Math.sin(angle));
    const scale=height*(q===0?1:.42+.43*r());
    const axis=normal.clone().addScaledVector(radial,q===0?.19:.43+.54*r()).normalize();
    const side=vec().crossVectors(axis,radial).normalize(),across=vec().crossVectors(axis,side);
    const width=scale*(gold?.096:.143)*(.91+.36*r());
    const root=mul(at,.77).addScaledVector(radial,q===0?0:.043*height);
    // Short splinters need clearance above the highest lip on their fault.
    const tip=at.clone().addScaledVector(normal,height<.5 ? .044 : 0)
      .addScaledVector(axis,(gold ? .56 : .44)*scale).addScaledVector(radial,q===0 ? 0 : .105*height);
    const shoulder=mix(root,tip,gold?.73:.86),base=[],neck=[],cap=[];
    for(const [x,y] of section){
      const offset=mul(side,width*x).addScaledVector(across,width*y);
      base.push(root.clone().addScaledVector(offset,.76));
      neck.push(shoulder.clone().add(offset).addScaledVector(axis,width*(.25*x+.16*y)));
      cap.push(tip.clone().addScaledVector(offset,gold?.32:.79).addScaledVector(axis,width*(.29*x+.12*y)));
    }
    const peak=tip.clone().addScaledVector(axis,width*(gold?.44:.05)).addScaledVector(side,.11*width);
    for(let i=0;i<6;i++){
      const j=(i+1)%6;
      ore.push(root,base[j],base[i],base[i],base[j],neck[j],base[i],neck[j],neck[i],
        neck[i],neck[j],cap[j],neck[i],cap[j],cap[i],cap[i],cap[j],peak);
    }
  }
}

function fracture(gold,variant){
  let state=variant+9247;
  const r=()=>{state=(Math.imul(state,1664525)+1013904223)>>>0;return (state>>>8)/16777216;};
  const points=strata(r,variant),parts=[[],[],[]];
  plates(parts,points,r);
  for(let i=0;i<Beds.length;i+=3) fan(parts[1],points[Beds[i]],Beds[i+1]*.01,Beds[i+2],gold,r);
  const mesh=new T.BufferGeometry(),positions=[],uv=[];
  let radius=0;
  for(const part of parts) for(const p of part) radius=Math.max(radius,p.length());
  for(const [slot,part] of parts.entries()){
    mesh.addGroup(positions.length/3,part.length,slot);
    for(let i=0;i<part.length;i+=3){
      const a=part[i],b=part[i+1],c=part[i+2];
      const n=vec().crossVectors(vec().subVectors(b,a),vec().subVectors(c,a));
      const x=Math.abs(n.x),y=Math.abs(n.y),z=Math.abs(n.z);
      // Flight reflects X relative to Unity. Reverse winding, not the texture.
      for(const j of [i,i+2,i+1]){
        const p=part[j];
        positions.push(-p.x/radius,p.y/radius,p.z/radius);
        if(slot===1){
          const [u,v]=panel[j%panel.length];
          uv.push((Math.floor(j/panel.length)%6+u)/6,v);
        }else uv.push(x>y&&x>z?p.z:p.x,y>=x&&y>z?p.z:p.y);
      }
    }
  }
  mesh.setAttribute('position',new T.Float32BufferAttribute(positions,3));
  mesh.setAttribute('uv',new T.Float32BufferAttribute(uv,2));
  mesh.computeVertexNormals();mesh.boundingSphere=new T.Sphere(vec(),1);
  return mesh;
}

// Six triangles per crystal face. Map the base, shaft, bevel and peak onto
// one strip of a six-column atlas so the cleavage follows the growth axis.
const panel=[
  [.5,.01],[1,.04],[0,.04], [0,.04],[1,.04],[1,.72], [0,.04],[1,.72],[0,.72],
  [0,.72],[1,.72],[1,.91], [0,.72],[1,.91],[0,.91], [0,.91],[1,.91],[.5,.99]
];
let stoneMap,crystalMap;
function tile(w,h,sample){
  const rgba=new Uint8Array(w*h*4);
  for(let i=0;i<w*h;i++){
    const tone=T.MathUtils.clamp(sample(i%w,Math.floor(i/w)),0,255);
    rgba[i*4]=rgba[i*4+1]=rgba[i*4+2]=tone;rgba[i*4+3]=255;
  }
  const map=new T.DataTexture(rgba,w,h);
  map.wrapS=map.wrapT=T.RepeatWrapping;
  map.magFilter=T.LinearFilter;map.minFilter=T.LinearMipmapLinearFilter;
  map.generateMipmaps=map.needsUpdate=true;
  return map;
}

function cleavage(){
  const shine=[93,44,72,108,54,79];
  return tile(192,128,(x,y)=>{
    const level=26+((y*y*211)>>14),groove=(x*37)%17-8;
    const face=Math.floor(level*shine[x>>5]/100);
    return (y>115?221:face)+groove+(x%32<2?67:0)+(y===92?53:0);
  });
}

// Periodic stone grain. Same tile supplies albedo and relief; no image loader.
function breccia(){
  let state=7719;
  const random=()=>{state=(Math.imul(state,1664525)+1013904223)>>>0;return state/4294967296;};
  const field=Float32Array.from({length:256*256},random);
  function noise(x,y,n){
    const u=x*n/256,v=y*n/256,i=Math.floor(u),j=Math.floor(v);
    const a=i%n,b=(i+1)%n,c=j%n*256,d=(j+1)%n*256;
    return T.MathUtils.lerp(T.MathUtils.lerp(field[c+a],field[c+b],u-i),
      T.MathUtils.lerp(field[d+a],field[d+b],u-i),v-j);
  }
  return tile(256,256,(x,y)=>{
    const grain=field[256*y+x],slip=noise(x,y,8);
    const line=Math.abs(noise(x,(y+x)%256,16)-.5);
    const band=Math.sin(.19635*(x+y)+12*slip);
    return 38+68*slip+54*noise(x,y,32)+54*noise(x,y,96)+55*grain+19*band
      -(line<.035?60:0)+(grain>.981?55:0);
  });
}

function minerals(gold){
  const color=gold?0xffb532:0x77d6ed;
  stoneMap??=breccia();crystalMap??=cleavage();
  return [
    new T.MeshStandardMaterial({name:'Breccia',color:gold?0x886956:0x6d7c91,metalness:.08,roughness:.88,
      map:stoneMap,bumpMap:stoneMap,bumpScale:.026}),
    new T.MeshStandardMaterial({name:gold?'Electrum':'Hematite',color,metalness:.72,roughness:.24,
      map:crystalMap,emissiveMap:crystalMap,emissive:color,emissiveIntensity:.29}),
    new T.MeshStandardMaterial({name:'Fissure',color,metalness:.32,roughness:.46,
      emissive:gold?new T.Color(2.1,.46,.018):new T.Color(.018,.78,1.56)})
  ];
}

export function makeLode(gold,seed){
  const type=gold?1:0,variant=seed&7,key=variant+8*type;
  const root=new T.Group();root.name=gold?'Gold lode':'Iron lode';
  const mesh=new T.Mesh(geometries[key]??=fracture(gold,variant),finishes[type]??=minerals(gold));
  mesh.castShadow=mesh.receiveShadow=true;
  root.add(mesh);
  return root;
}

// Only for final renderer teardown. On a world reset remove the roots and reuse the cache.
export function disposeLodes(){
  for(const geo of geometries) geo?.dispose();
  for(const set of finishes) if(set) for(const m of set) m.dispose();
  stoneMap?.dispose();crystalMap?.dispose();stoneMap=crystalMap=null;
  geometries.fill(null);finishes.fill(null);
}

// Generated by Tools/Lodes/forge.py. Joints in thousandths; negative outgoing
// edges carry ore; beds are (joint, height percent, shard count).
// BEGIN shared fracture tables
const Joints = [
    969,-106,-224,991,-112,72,969,176,-174,978,159,133,-123,-566,815,-324,-780,536,251,-656,712,39,-922,385,
    220,-562,797,-94,-936,339,143,782,606,-170,803,571,227,937,264,-30,983,183,-564,-718,408,-632,-615,471,
    -189,-423,886,-506,-330,797,828,-339,447,886,-265,381,941,-295,168,869,-495,5,725,-614,313,-507,253,-824,
    -362,-36,-932,-648,240,-723,-440,-263,-859,-596,-277,-754,-738,-58,-672,517,833,196,647,756,-98,858,481,179,
    788,605,-110,647,658,385,-622,-756,-205,-848,-526,55,-530,-830,-175,-797,-505,333,-498,-865,64,-603,698,-386,
    -373,709,-599,-155,751,-642,-43,832,-554,-126,992,-6,10,972,-234,-592,769,-241,-253,967,17,402,-612,681,
    553,-748,368,498,-845,194,391,-899,196,722,-231,652,741,160,652,925,154,347,447,-156,881,408,173,897,
    100,-100,990,149,150,977,299,-251,921,-880,269,-392,-969,197,-149,-882,-28,-471,-979,-43,-200,-70,-997,31,
    -259,-931,-257,132,-981,-141,-83,-932,-352,485,-27,-874,511,-224,-830,58,-326,-944,37,-36,-999,297,106,-949,
    334,-412,-848,437,-371,-820,-422,366,-830,-142,70,-987,-161,312,-936,755,171,-633,837,-164,-522,-769,408,-493,
    649,-280,707,674,262,691,450,272,850,347,923,163,294,932,-212,453,825,-336,357,870,-339,-893,443,74,
    -970,243,-21,-805,339,487,-977,67,202,-837,211,504,-300,665,684,-41,463,885,-286,761,583,244,591,769,
    283,665,691,901,-225,-371,830,-501,-245,-650,-633,-420,-931,-353,-93,-840,-400,-368,-737,-510,-444,-215,243,946,
    -60,318,946,-491,509,707,-404,302,864,-386,-618,-685,-262,-733,-627,-339,-885,-318,44,-717,-695,-12,-766,-643,
    252,-871,-422,395,-749,-532,285,-668,-687,36,-848,-528,-251,-9,968,-76,-159,984,-38,433,-901,301,630,-716,
    115,797,-593,214,411,-886,-628,736,253,-455,839,299,-688,478,546,-747,665,6,844,418,-335,946,233,224,
    -343,-402,-849,-43,-428,-903,-976,-213,-52,-975,-114,190,-876,-251,412,-535,-135,834,-599,-48,800,-849,-103,-519,
    -146,-973,179,712,324,-624,320,300,-898,605,616,505,733,421,-534,245,-953,-176,326,-937,-125,655,-666,-356,
    610,-632,-478,725,-633,-272,-770,-33,638,503,649,-570,
];
const Rings = [
    4,3,4,-2,1,6,7,9,5,-6,-10,8,4,-13,14,12,-11,6,17,18,-16,-15,6,5,
    5,-21,-20,-19,23,22,6,26,24,25,-27,-28,29,5,31,30,34,32,33,7,-16,38,36,35,
    37,39,-15,8,47,-44,-45,-43,-42,41,40,46,6,49,48,7,-8,-51,-50,5,54,53,-52,-19,
    20,5,56,58,-57,-59,55,4,-61,-60,62,63,4,65,67,-66,64,7,-71,72,68,69,74,73,
    -70,5,24,75,77,76,25,4,68,-78,79,69,6,40,41,75,24,26,80,7,53,82,83,56,
    -55,-81,52,6,87,85,84,30,31,86,5,90,88,-89,-91,92,7,-96,-97,11,12,95,93,-94,
    6,-98,-1,-2,21,22,99,6,36,101,102,103,100,35,6,94,93,106,107,-104,-105,6,100,108,
    109,110,37,35,6,-19,-52,81,48,-49,-23,6,112,-111,-115,-114,113,116,6,58,-105,-104,-117,-118,
    57,6,-42,43,121,120,-122,-119,6,-45,-44,-14,13,84,85,6,93,95,124,123,125,106,5,47,
    46,126,123,124,8,88,126,46,40,80,-60,-61,89,6,-127,33,32,128,4,3,7,25,76,-71,
    -70,-130,-129,27,6,-133,132,131,101,36,-38,5,104,107,-135,-134,-117,5,123,126,88,90,125,6,
    -59,-57,118,17,5,9,6,63,-62,136,102,101,131,5,-6,15,39,-137,-10,6,-28,-27,129,108,
    100,103,5,-139,-138,78,68,-72,5,140,-97,96,83,82,8,-78,-138,-141,127,3,-1,-98,-79,6,
    2,4,128,54,-20,-21,6,-81,-55,59,9,7,48,6,60,80,26,-29,-136,-62,6,-129,-130,111,
    112,109,108,5,-136,-29,28,103,102,6,39,37,110,65,-64,137,5,-118,-117,134,18,17,6,114,
    145,144,143,-142,-113,5,-130,70,73,-115,-111,5,116,-113,-142,66,67,6,146,99,22,-23,-49,50,
    7,32,34,140,82,53,54,128,5,144,146,-50,51,143,5,-92,-91,-132,133,-147,6,-96,-94,105,
    58,56,83,8,-51,-8,-10,-137,-64,-66,142,143,5,-41,-42,119,77,75,6,109,112,116,67,65,
    110,6,-91,-89,61,63,131,-132,7,30,84,-13,-11,97,140,34,6,-14,44,47,124,95,12,7,
    107,106,125,90,-92,-147,135,8,74,69,-79,98,99,146,144,145,5,121,87,86,148,120,6,86,
    31,-33,-127,141,148,7,77,-119,-122,-139,-72,71,76,6,120,148,-141,-138,-139,122,5,45,85,87,
    121,-43,7,18,-134,-135,147,-133,-38,16,5,73,74,145,-114,115,
];
const Beds = [
    10,104,7,90,86,5,5,72,4,18,87,6,137,91,5,128,105,7,40,43,3,113,39,2,
    37,40,2,116,38,3,32,31,2,59,38,2,
];
// END shared fracture tables
