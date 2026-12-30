import * as T from 'three';
import {standard} from './eclipse.js';

// Moonside exchange punches. Authored in Market metres, +X starboard. The offline
// Tools/StallSigns/bake.mjs takes this same assembly to the HDRP client.
const ink=0, brass=1;
const stalls=[
  // Name, height and foremost face of the existing badge, light in linear RGB.
  ['SHIPWRIGHT',3.99,4.882,[.033,1.55,1.95]],
  ['ARMOURER',4.162,4.763,[2.12,.036,.39]],
  ['FACTOR',4.27,4.842,[2.15,.69,.045]],
];
const oval=(x,y,w,h=w,n=24)=>Array.from({length:n},(_,i)=>{
  const a=i*2*Math.PI/n;
  return [x+w*Math.cos(a),y+h*Math.sin(a)];
});
const tablet=(x,y,w,h,c)=>[[x-w+c,y-h],[x+w-c,y-h],[x+w,y-h+c],[x+w,y+h-c],
  [x+w-c,y+h],[x-w+c,y+h],[x-w,y+h-c],[x-w,y-h+c]];
const scale=(p,s)=>p.map(([x,y])=>[x*s,y*s]);

// A station's forehead and deck both carry its die. Partial ribs between the
// sails, a broadsword in a heater shield, and two pans hung off a balance beam.
function relief(i,stamp){
  const light=i+2;
  const gold=(points,h=1)=>stamp(brass,points,h);
  const glass=(points,h=1.2)=>stamp(light,points,h);
  if(i===0){
    gold([[-.91,-.18],[-.35,-.25],[.52,-.21],[.97,-.09],[.62,-.53],[-.59,-.53]]);
    gold([[-.13,-.28],[-.045,-.26],[-.045,.71],[-.13,.71]],.85);
    gold([[-.17,.56],[-.17,-.115],[-.77,-.08],[-.56,.12]]);
    gold([[.025,.45],[.724,.02],[.025,-.11]]);
    glass([[-.11,.72],[-.53,.62],[-.11,.49]]);
    glass([[-.54,-.015],[-.23,.355],[-.23,-.04]]);
    glass([[.1,.29],[.49,.061],[.1,-.018]]);
    for(const x of [-.42,-.14,.14,.42])glass(oval(x,-.363,.059,.059,8));
    glass([[-.48,-.615],[.57,-.615],[.36,-.71],[-.36,-.71]],.8);
  }else if(i===1){
    const shield=[[-.682,.504],[-.28,.569],[0,.69],[.28,.569],[.682,.504],[.61,-.138],[.427,-.445],[0,-.773],[-.427,-.445],[-.61,-.138]];
    gold(shield,.72);
    stamp(ink,scale(shield,.795),.81);
    for(const s of [-1,1])gold([[s*.198,.055],[s*.43,.11],[s*.366,-.153],[s*.22,-.323]],.93);
    glass([[-.12,.163],[-.119,-.305],[0,-.584],[.119,-.305],[.12,.163]]);
    gold([[-.083,.143],[-.083,.595],[.083,.595],[.083,.143]],1.04);
    glass(oval(0,.567,.118,.118,4),1.3);
    gold([[-.464,.116],[-.358,.282],[.358,.282],[.464,.116],[.188,.157],[-.188,.157]],1.27);
  }else{
    gold([[-.08,-.586],[.08,-.586],[.056,.539],[-.056,.539]],.8);
    gold([[-.461,-.679],[.461,-.679],[.396,-.57],[0,-.466],[-.396,-.57]]);
    gold([[-.692,.266],[-.584,.439],[0,.483],[.584,.439],[.692,.266],[.571,.332],[0,.31],[-.571,.332]]);
    gold(oval(0,.492,.218,.218,4),1.1);
    glass(oval(0,.492,.115,.115,4),1.24);
    for(const x of [-.531,.531]){
      for(const s of [-1,1])gold([[x,.36],[x+s*.052,.36],[x+s*.309,-.151],[x+s*.231,-.151]],.81);
      glass([[x-.359,-.129],[x+.359,-.129],[x+.26,-.292],[x+.111,-.384],[x-.111,-.384],[x-.26,-.292]]);
      gold([[x-.388,-.17],[x+.388,-.17],[x+.388,-.076],[x-.388,-.076]],1.32);
    }
  }
}

// Cut-corner capitals; counters are real holes. No canvas, font or sprite atlas.
const letters={
  A:['0,0 0,10 2,12 6,12 8,10 8,0 6,0 6,4 2,4 2,0','2,6 6,6 6,9 5,10 3,10 2,9'],
  C:['8,0 2,0 0,2 0,10 2,12 8,12 8,10 3,10 2,9 2,3 3,2 8,2'],
  E:['0,0 0,12 8,12 8,10 2,10 2,7 7,7 7,5 2,5 2,2 8,2 8,0'],
  F:['0,0 0,12 8,12 8,10 2,10 2,7 7,7 7,5 2,5 2,0'],
  G:['8,12 2,12 0,10 0,2 2,0 8,0 8,7 4,7 4,5 6,5 6,2 3,2 2,3 2,9 3,10 8,10'],
  H:['0,0 0,12 2,12 2,7 6,7 6,12 8,12 8,0 6,0 6,5 2,5 2,0'],
  I:['0,0 2,0 2,12 0,12'],
  M:['0,0 0,12 2,12 5,7 8,12 10,12 10,0 8,0 8,8 5,3 2,8 2,0'],
  O:['0,2 0,10 2,12 6,12 8,10 8,2 6,0 2,0','2,3 2,9 3,10 5,10 6,9 6,3 5,2 3,2'],
  P:['0,0 0,12 6,12 8,10 8,6 6,4 2,4 2,0','2,6 5,6 6,7 6,9 5,10 2,10'],
  R:['0,0 0,12 6,12 8,10 8,6 6,4 8,0 5.6,0 3.6,4 2,4 2,0','2,6 5,6 6,7 6,9 5,10 2,10'],
  S:['0,0 0,2 5,2 6,3 6,5 2,5 0,7 0,10 2,12 8,12 8,10 3,10 2,9 2,7 6,7 8,5 8,2 6,0'],
  T:['0,10 0,12 8,12 8,10 5,10 5,0 3,0 3,10'],
  U:['0,12 2,12 2,3 3,2 5,2 6,3 6,12 8,12 8,2 6,0 2,0 0,2'],
  W:['0,12 2,12 2,4 5,9 8,4 8,12 10,12 10,0 8,0 5,5 2,0 0,0'],
};
function legend(name,face){
  const width=c=>c==='I'?2:c==='M'||c==='W'?10:8;
  const advance=[...name].reduce((n,c)=>n+width(c)+2,0)-2;
  const pitch=Math.min(.041,2.97/advance);
  let x=-advance*pitch/2;
  for(const c of name){
    const loops=letters[c].map(s=>s.split(' ').map(pair=>{
      const [u,v]=pair.split(',').map(Number);
      return [x+u*pitch,(v-6)*.047];
    }));
    face(...loops);
    x+=(width(c)+2)*pitch;
  }
}

function station(banks,i){
  const [name,y,z]=stalls[i],cx=(i-1)*7,light=i+2;
  // A local die maps up to either +Y (counter) or +Z (approach). Keep the same
  // winding and quantise once here so the two assemblies agree to a millimetre.
  function mount(deck,origin,back=z){
    function point([u,v],h){
      const p=deck?[cx+u,h,origin+v]:[cx+u,origin+v,back-h];
      return p.map(q=>Math.round(q*1000)/1000);
    }
    return function strike(m,outline,h,base=null,taper=1,hole){
      const loop=outline.map(([x,y])=>new T.Vector2(x,y));
      if(T.ShapeUtils.isClockWise(loop))loop.reverse();
      const cuts=hole?[hole.map(([x,y])=>new T.Vector2(x,y))]:[];
      const faces=T.ShapeUtils.triangulateShape(loop,cuts);
      const center=new T.Box2().setFromPoints(loop).getCenter(new T.Vector2());
      const upper=loop.concat(...cuts).map(p=>point([center.x+(p.x-center.x)*taper,center.y+(p.y-center.y)*taper],h));
      for(const [a,b,c] of faces)banks[m].push(...upper[c],...upper[b],...upper[a]);
      if(base===null)return;
      const lower=loop.map(p=>point([p.x,p.y],base));
      for(let j=0;j<lower.length;j++){
        const k=(j+1)%lower.length;
        banks[m].push(...upper[j],...upper[k],...lower[k],...upper[j],...lower[k],...lower[j]);
      }
    };
  }
  // The existing ice ship, medical cross and compass stand proud of three
  // different cases. Only replace their faces; keep turbines, fascia and canopy.
  const cap=mount(false,y);
  const rim=i===0?tablet(0,0,1.222,.931,.33):oval(0,0,i===1?1.003:1.158);
  cap(brass,rim,.049,0,.956);
  cap(light,scale(rim,.933),.061,.049);
  cap(ink,scale(rim,.87),.085,.061,.978);
  // Keep the scale pivot just below the sagging pennants from the entry camera.
  relief(i,(m,p,h)=>{
    const die=scale(p,[.98,.96,.995][i]).map(([x,y])=>[x,i===2?y-.119:y]);
    cap(m,die,.085+h*.093,.085,m===brass?.935:1);
  });

  // At the near limit the player's boots can obscure the approach. Cap the
  // small old emblems between the desk lamps with a second, flush readout.
  const terminal=mount(false,.514,5.211);
  // The first two badge recesses are deeper than the Factor's. Keep the
  // mounting shoes inside both lips, with the glass behind the counter edge.
  if(i!==2)terminal(ink,tablet(0,0,.957,.271,.062),0,i===0?-.069:-.065);
  terminal(brass,tablet(0,0,1.093,.34,.09),.021,0,.976);
  terminal(ink,tablet(0,0,1.036,.289,.069),.025,.021);
  legend(name,(p,hole)=>terminal(light,scale(p,.651),.029,null,1,hole&&scale(hole,.651)));

  // Recessed terminal between the two lit rails. The plate covers the painted
  // chevrons, not the trigger line; a low bevel keeps the approach walkable.
  const key=mount(true,2.934),disc=mount(true,4.189);
  const plaque=tablet(0,0,1.782,.576,.191);
  key(brass,plaque,.033,.004,.968);
  key(ink,tablet(0,0,1.67,.482,.154),.041,.033);
  legend(name,(p,hole)=>key(light,p,.045,null,1,hole));
  for(const s of [-1,1])key(brass,oval(s*1.581,0,.047,.071,8),.046);
  disc(brass,oval(0,0,.93,.94),.017,.004,.958);
  disc(light,oval(0,0,.85,.872),.02,.017);
  disc(ink,oval(0,0,.797,.81),.024,.02);
  relief(i,(m,p,h)=>disc(m,scale(p,[.747,.873,.788][i]),.024+h*.011,.024));
}

const installed=new WeakMap();
export function attachStallSigns(marketGroup){
  if(installed.has(marketGroup))return installed.get(marketGroup);
  const banks=[[],[],[],[],[]];
  for(let i=0;i<3;i++)station(banks,i);
  const geo=new T.BufferGeometry();
  const positions=new Float32Array(banks.reduce((count,b)=>count+b.length,0));
  const colors=new Float32Array(positions.length);
  let start=0;
  banks.forEach((bank,i)=>{
    positions.set(bank,start);
    if(i<2)geo.addGroup(start/3,bank.length/3,i);
    else for(let n=start;n<start+bank.length;n+=3)colors.set(stalls[i-2][3],n);
    start+=bank.length;
  });
  const lit=(banks[0].length+banks[1].length)/3;
  geo.addGroup(lit,positions.length/3-lit,2);
  geo.setAttribute('position',new T.BufferAttribute(positions,3));
  geo.setAttribute('color',new T.BufferAttribute(colors,3));
  geo.computeVertexNormals();
  const materials=[
    standard({color:0x0a1524,metalness:.22,roughness:.68}),
    standard({color:0xffb84c,metalness:.65,roughness:.34,emissive:0x9f5c18,emissiveIntensity:.76}),
    new T.MeshBasicMaterial({vertexColors:true}),
  ];
  const mesh=new T.Mesh(geo,materials);
  mesh.name='Moonside / trade seals';
  // The group is normally Ocean.market, but its GLB child is already mirrored.
  mesh.scale.x=marketGroup.scale.x<0?1:-1;
  marketGroup.add(mesh);
  const handle={dispose(){
    if(installed.get(marketGroup)!==handle)return;
    installed.delete(marketGroup);
    mesh.removeFromParent();geo.dispose();materials.forEach(m=>m.dispose());
  }};
  installed.set(marketGroup,handle);
  return handle;
}
