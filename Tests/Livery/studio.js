// A fitting room, not a replacement for the stage. Real asset loader, PBR finishes,
// environment, walking camera, rigid actor animation and resolve. No HUD or overlays.
import * as T from 'three';
import {Ocean} from '../../Playtest/src/stage.js';
import {Orrery} from '../../Playtest/src/orrery.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {preview} from './hbr.js';
import {fitLivery,removeLivery,clearLiveryCache} from '../../Playtest/src/livery.js';

const canvas=document.querySelector('canvas');
const app=new Ocean(canvas,document.createElement('canvas'),0);
const {r,scene,yard,camera,post,fencing,people}=app, gl=r.getContext();
const v=(...p)=>new T.Vector3(...p);
const ship={id:1,design:2,leader:0,mode:0,p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1},v:{x:0,y:0,z:0},pitch:0,yaw:0,throttle:0};
const root=new T.Group(); root.position.y=1250; scene.add(root);
app.fleet.set(1,{root}); app.s=ship;
const world={ships:[ship],people:[],events:[],nodes:[],holes:[],frame:60};
app.packet={world,ui:{moon:{x:0,y:0,z:6200},port:{x:0,y:-1250,z:0}}};
const actors=[], byRank=['Crew','Officer','Captain'];
let sky, deck, shots, boat;
const rows=[[0,0],[1.85,0],[-1.85,0]];
for(let z=1;z<=3;z++) for(const x of [1,0,-1]) rows.push([x*1.85,z*2]);

window.prepare=async roster=>{
  await yard.load(()=>{});
  sky=new Orrery(scene,yard); sky.configure(0);
  // Preserve the real image-based lighting but isolate the actors against deep ink.
  sky.home.visible=sky.stars.visible=sky.air.visible=false;
  scene.getObjectByName('Solar curtain / deep field').visible=false;
  scene.background=new T.Color('#070d1a');
  app.cabin=yard.interior(); deck=yard.interior('deck');
  boat=new Vessel(scene,yard,ship);
  scene.add(app.cabin,deck); app.cabin.position.copy(root.position); deck.position.copy(root.position);
  app.market=new T.Group(); app.market.visible=false;
  for(const entry of roster){
    const h={...entry,room:0,slot:0,aboard:0,z:0,x:0};
    const o=yard.clone(byRank[h.rank]); root.add(o);
    fitLivery(o,h,ship);
    actors.push({o,h,kit:o.getObjectByName('Livery')});
  }
  shots={
    aft:[1980,900,3],fore:[1980,900,3],watch:[1840,1500,12],houses:[1664,540,4],
    'cabin-720':[1280,720,12],'deck-720':[1280,720,12],'cabin-1080':[1920,1080,12],'cabin-hdr':[1440,810,12]
  };
  return {webgl:gl.getParameter(gl.VERSION),hdr:post.hdr,roster:actors.map(({h})=>h.name)};
};

function portrait(shot,width,height,n){
  const front=shot==='fore', grid=shot==='watch', columns=grid||shot==='houses'?4:3;
  const pitch=front?.48:shot==='aft'?.84:1.01;
  const span=columns*1.84, view=span*height/width;
  const lens=new T.OrthographicCamera(-span/2,span/2,view/2,-view/2,.14,12000);
  const eye=front?1:-1, center=root.position.clone().add(v(.26,front?1.04:1.11,0));
  lens.position.copy(center).add(v(0,Math.sin(pitch)*6,eye*Math.cos(pitch)*6));
  lens.lookAt(center); lens.updateMatrixWorld();
  for(let i=0;i<n;i++) {
    const {o,h}=actors[i];
    const x=((i%columns)-(columns-1)/2)*span/columns;
    const y=grid?(1-Math.floor(i/columns))*view/3:0;
    o.position.set(x*eye,0,-eye*y/Math.sin(pitch));
    o.rotation.set(0,front?.16:0,0);
    if(shot==='houses') fitLivery(o,{...h,ship:i+1},{id:i+1});
  }
  return lens;
}

function walking(n,upper){
  // Deliberately arrange a muster (the actual spawn disperses to different rooms).
  // The scale, field of view, actor sockets and camera follow come from Ocean.
  for (let i=0;i<n;i++) {
    const {o,h}=actors[i]; h.room=upper?2:0; h.z=rows[i][1]; h.x=-rows[i][0];
    if(!upper) app.cabin.add(o);
    o.position.set(-h.x,upper?2.1:0,h.z);
    world.people.push(h); people.set(h.id,o);
  }
  app.hand=actors[0].h; app.lastRoom=-1;
  fencing.draw(world,ship,app.hand,people,1/30);
  app.observe(1/30,false);
  return camera;
}

function sample(lens,n,show,hdr) {
  for(let i=0;i<n;i++) actors[i].kit.visible=show;
  post.step=0; post.flow.reset();
  for(let j=0;j<(hdr ? 4:1);j++) {
    if (hdr) fencing.draw(world,ship,app.hand,people,1/60);
    r.info.reset(); post.draw(scene,lens,1/60);
  }
  const pixels=new Uint8Array(canvas.width*canvas.height*4);
  gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,pixels);
  return {calls:r.info.render.calls,triangles:r.info.render.triangles,image:canvas.toDataURL(),pixels};
}

window.draw=shot=>{
  const [width,height,n]=shots[shot], walk=shot.includes('-'), upper=shot.startsWith('deck'), hdr=shot.endsWith('hdr');
  if(hdr && !post.hdr) throw Error('No float framebuffer support');
  fencing.reset(); people.clear(); world.people.length=0;
  const level=hdr?1:0; sky.configure(level); r.shadowMap.enabled=hdr;
  r.setSize(width,height,false); post.size(width,height,level); camera.aspect=width/height;
  app.cabin.visible=walk&&!upper; deck.visible=upper;
  sky.frame(app.packet,ship,root.position,camera,!upper);
  boat.frame(world,1/60,!upper,upper,true);
  // Show all three physical ranks in close studies, not two officer clones.
  const third=n===3?0:1;
  if(actors[2].h.rank!==third) [actors[2],actors[3]]=[actors[3],actors[2]];
  for(let i=0;i<actors.length;i++){
    const {o,h}=actors[i]; root.add(o); o.visible=i<n; o.rotation.set(0,0,0); o.scale.setScalar(1);
    fitLivery(o,h,ship);
  }
  const lens=walk?walking(n,upper):portrait(shot,width,height,n);
  const base=sample(lens,n,false,hdr);
  if(hdr) { fencing.reset(); world.people.length=0; walking(n,upper); }
  const fitted=sample(lens,n,true,hdr);
  const centres=actors.slice(0,n).map(({o})=>{
    const p=o.localToWorld(v(0,1.37,-.11)).project(lens);
    return [Math.round((1+p.x)*width/2),Math.round((1-p.y)*height/2)];
  });
  const changed=centres.map(()=>0);
  for (let i=0;i<fitted.pixels.length;i+=4) {
    const a=base.pixels,b=fitted.pixels;
    if(Math.abs(a[i]-b[i])+Math.abs(a[i+1]-b[i+1])+Math.abs(a[i+2]-b[i+2])<80)continue;
    const x=(i/4)%width, y=height-1-Math.floor(i/4/width);
    let best=Infinity,at=0;
    centres.forEach(([u,v],k)=>{const d=(u-x)**2+(v-y)**2; if(d<best) {best=d;at=k;}});
    changed[at]++;
  }
  return {width,height,count:n,passes:hdr?2:1,error:gl.getError(),calls:fitted.calls,triangles:fitted.triangles,
    baseCalls:base.calls,baseTriangles:base.triangles,centres,changed,images:{'':fitted.image,...(walk?{'-plain':base.image}:{})}};
};

// Same pose, same far muster point, unscaled 720p framebuffer crops. This rules
// out roster position, animation, perspective and lighting as identity cues.
window.equality=()=>{
  fencing.reset(); people.clear(); world.people.length=0;
  r.shadowMap.enabled=false; r.setSize(1280,720,false); post.size(1280,720,0);
  sky.configure(0); sky.frame(app.packet,ship,root.position,camera,true);
  deck.visible=boat.root.visible=false; app.cabin.visible=true;
  if(actors[2].h.rank===0) [actors[2],actors[3]]=[actors[3],actors[2]];
  for(const {o,h,kit} of actors) {
    root.add(o); fitLivery(o,h,ship); o.visible=false; kit.visible=true;
    o.position.set(0,0,0); o.rotation.set(0,0,0); o.scale.setScalar(1);
  }
  app.lastRoom=-1; app.hand=actors[0].h; app.hand.room=0;
  people.set(app.hand.id,actors[0].o); camera.aspect=1280/720; app.observe(1/30,false);
  app.cabin.visible=false;
  const center=root.localToWorld(v(0,1,6)).project(camera);
  const x=Math.round((1+center.x)*640), y=Math.round((1-center.y)*360);
  function sheet(entries) {
    const out=document.createElement('canvas'); out.width=400; out.height=90*Math.ceil(entries.length/4);
    const ctx=out.getContext('2d');
    entries.forEach(({o,h},i)=>{
      fitLivery(o,h,{id:h.ship}); o.visible=true; o.position.set(0,0,6);
      r.render(scene,camera); ctx.drawImage(canvas,x-61,y-45,100,90,i%4*100,Math.floor(i/4)*90,100,90);
      o.visible=false;
    });
    if(gl.getError())throw Error('Native crop error');
    return out.toDataURL();
  }
  const {o,h}=actors.find(a=>a.h.rank===0);
  const controls=Array.from({length:16},(_,i)=>({o,h:{...h,ship:i<12?i+1:1,rebel:i===12,rank:Math.max(0,i-13)}}));
  const images={'equal-720':sheet(actors),'controls-720':sheet(controls)};
  for(const rank of [1,2]) {
    const {o:subject,h:original}=actors.find(a=>a.h.rank===rank);
    images[`controls-${byRank[rank]}-720`]=sheet(controls.slice(0,13).map(entry=>({o:subject,h:{...entry.h,rank}})));
    fitLivery(subject,original,ship);
  }
  fitLivery(o,h,ship);
  return images;
};
window.hbr=managed=>preview(managed,app,rows);
window.cleanup=()=>{
  fencing.reset(); post.flow.reset();
  boat.dispose();
  const {geometries,textures}=r.info.memory;
  for (const {o} of actors) removeLivery(o);
  clearLiveryCache();
  return {geometries:geometries-r.info.memory.geometries,textures:textures-r.info.memory.textures};
};
