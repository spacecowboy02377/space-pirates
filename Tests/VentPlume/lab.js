import * as T from 'three';
import {Optics} from './.work/stock/Playtest/src/optics.js';
import {Ocean} from './.work/stock/Playtest/src/stage.js';
import {BreachFX as Trial} from './.work/trial/Playtest/src/breach-fx.js';
import {BreachFX as Simple} from 'range-only';
const require=(ok,hint)=>{if(!ok)throw Error(hint);};
const DT=1/60,trim={x:0,y:0},W=1280,H=720;
const sky=document.querySelector('#sky'),scope=document.querySelector('#scope');
scope.getContext('2d',{willReadFrequently:true});
const o=new Ocean(sky,scope,1),{r,scene,camera}=o,gl=r.getContext();
const timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');
const verify=()=>require(!gl.isContextLost()&&!gl.getError(),'WebGL error');
const proto=[];
window.ready=o.prepare(()=>{}).then(()=>{
 const dbg=gl.getExtension('WEBGL_debug_renderer_info');
 proto.push(o.breach,new Simple(scene),new Trial(scene));
 for(const p of proto)p.bind(o.fx.scars,o.cabin);
 return {gpu:gl.getParameter(dbg?dbg.UNMASKED_RENDERER_WEBGL:gl.RENDERER),timer:!!timer,webgl:gl.getParameter(gl.VERSION),size:[sky.width,sky.height],hdr:o.post.hdr,lods:o.yard.lods.size};
});
function select(n){
 o.breach=proto[n];for(const p of proto)if(p.mesh)p.mesh.visible=false;
}
function snap(packet){
 const {world:w,id}=packet,h=w.people.find(v=>v.id===id),s=w.ships.find(v=>v.id===h.ship);
 o.snapshot(packet,s,h);
}
function enter(packet,level,orbit=false){
 for(const p of proto)p.reset();o.reset();select(0);
 if(o.level!==level)o.quality(level);
 // Freeze source packet age and scene seeding only during the placement draw.
 const rand=Math.random;let seed=109;
 try{performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
  snap(packet);if(orbit)[o.az,o.el,o.zoom]=[58,12,116];
  o.draw(DT,!orbit&&o.hand.room===1,trim);
 }finally{Math.random=rand;delete performance.now;}
 verify();
}
function anchor(w){
 const b=w.holes[0],boat=o.fleet.get(b.ship),mark=o.fx.scars.get(b.id);
 const pos=mark.position.clone().applyQuaternion(boat.root.quaternion).add(boat.root.position);
 const dir=new T.Vector3(0,0,1).applyQuaternion(mark.quaternion).applyQuaternion(boat.root.quaternion);
 const screen=p=>{let a=p.clone().project(camera);return [(a.x+1)*W/2,(1-a.y)*H/2];};
 return {at:screen(pos),end:screen(pos.clone().addScaledVector(dir,13)),pos:pos.toArray(),normal:dir.toArray(),eye:camera.position.toArray(),range:boat.root.position.distanceTo(camera.position),fov:camera.fov};
}
const pixels=()=>{const buf=new Uint8Array(W*H*4);gl.readPixels(0,0,W,H,gl.RGBA,gl.UNSIGNED_BYTE,buf);return buf;};
function image(data,overlay=false){
 const canvas=document.createElement('canvas');canvas.width=W;canvas.height=H;
 const ctx=canvas.getContext('2d',{willReadFrequently:true}),im=ctx.createImageData(W,H);
 for(let y=0;y<H;y++)im.data.set(data.subarray(y*W*4,(y+1)*W*4),(H-1-y)*W*4);
 ctx.putImageData(im,0,0);if(overlay)ctx.drawImage(scope,0,0);return canvas.toDataURL().split(',')[1];
}
function diff(a,b){
 let changed=0,peak=0,clear=0;
 for(let j=0;j<a.length;j+=4){
  const d=Math.max(Math.abs(a[j]-b[j]),Math.abs(a[j+1]-b[j+1]),Math.abs(a[j+2]-b[j+2]));
  if(d>0)changed++;if(d>=24)clear++;peak=Math.max(peak,d);
 }
 return {changed,clear,peak};
}
function draw(p){
 p.draw(o.packet.world,o.s,o.hand,DT);r.info.reset();o.post.draw(scene,camera,DT);
}
function capture({name,packet,active},level){
 enter(packet,level,name==='orbit10');
 const {world:w}=packet,b=w.holes[0],ship=w.ships.find(s=>s.id===b.ship),projection=anchor(w);
 const metres=v3(ship.p).distanceTo(v3(o.s.p));
 const images={},calls=[],tris=[],counts=[],changed=[],records=[];
 // Replay the same held Ocean render tree and camera. Each arm starts with
 // empty velocity + TAA history and consumes the full 8-sample jitter pattern.
 for(const [label,n] of [['stock',0],['control',0],['raised',1],['trial',2]]){
  select(n);o.breach.time=.37-8*DT;o.post.step=0;o.post.flow.reset();
  for(let k=0;k<8;k++)draw(o.breach);
  const data=pixels();verify();
  calls.push(r.info.render.calls);tris.push(r.info.render.triangles);counts.push(o.breach.count);
  if(records.length)changed.push(diff(records[0],data));records.push(data);
  if(label!=='control')images[label]=image(data);
  if(label==='stock'||label==='trial')images[label+'-scope']=image(data,true);
 }
 require(calls[0]===calls[1]&&calls[3]===calls[0]+Number(active)&&tris[3]===tris[0]+counts[3]/2,'work budget');
 require(counts[0]===0&&counts[3]===(active?48:0)&&(!active||b.done||b.worker||counts[2]===(ship.pressure<25?200:192)),'unexpected streams');
 require(changed[0].clear===0&&(active||changed[2].clear===0),'A/A mismatch or stale image '+name+' '+JSON.stringify(changed));
 return {name,level,active,metres,detail:o.fleet.get(b.ship).distant?'far':'near',tick:w.frame,pressure:ship.pressure,contact:b.at,zone:b.zone,projection,calls,tris,counts,changed,images};
}
window.lab={capture};

const v3=p=>new T.Vector3(p.x,p.y,p.z);
const ref=p=>new T.Vector3(-p.x,p.y,p.z);
function place(s,t,offset){
 t.p={...v3(s.p).add(offset)};
 t.f={...v3(t.f).projectOnPlane(v3(t.p).normalize()).normalize()};
}
function throat(w){
 // Derive the socket from the actual packet, not the mark or FX frame.
 const b=w.holes[0],boat=o.fleet.get(b.ship),root=boat.root;
 const n=b.zone===3?new T.Vector3(0,-1,0):new T.Vector3(b.at.x>0?-1:1,0,0);
 const want=ref(b.at).addScaledVector(n,.13).applyQuaternion(root.quaternion).add(root.position);
 const p=o.breach.pos,got=new T.Vector3().fromBufferAttribute(p,0).lerp(new T.Vector3().fromBufferAttribute(p,1),.5);
 const error=got.distanceTo(want);
 require(error<.001&&o.fx.scars.get(b.id).parent===root,'detached throat '+error);
 return error;
}
function checkSheet(vertices){
 const p=o.breach,m=p.mesh;
 require(p.count===vertices&&!!m?.visible===!!vertices&&(!m||m.geometry.drawRange.count===1.5*vertices),'stale sheet '+p.count+' expected '+vertices);
 if(m)require(m.material.depthTest&&!m.material.depthWrite&&m.material.forceSinglePass,'bad depth');
 verify();
}
function transition(packet){snap(packet);o.draw(DT,false,trim);}
function tiers(packet,cloth){
 const p=structuredClone(packet),w=p.world,[s,t]=w.ships,b=w.holes[0];
 // Synthetic co-presence of two real shots. Exercise cloth independently of
 // range: near cloth is only active under 180 m; the distant rig is static.
 const cut={...cloth.world.holes[0],id:b.id+500,ship:t.id};w.holes.push(cut);
 const axis=v3(t.p).sub(v3(s.p)).normalize();place(s,t,axis.clone().multiplyScalar(111));
 enter(p,1);select(2);o.draw(DT,false,trim);
 const boat=o.fleet.get(t.id),root=boat.root,mark=o.fx.scars.get(b.id),original=boat.model;
 const inspect=()=>{
  const panels=boat.canvasWind.panels;
  require(panels.length&&boat.damage.anchor.has(cut.id),'missing hail cut or live cloth');
  const copy=panels.map(p=>p.live.attributes.position.array.slice());
  const spar=boat.sections[cut.zone];spar.updateWorldMatrix(true,false);
  const matrix=spar.matrixWorld.clone(),anchor=boat.damage.anchor.get(cut.id).clone();
  o.breach.draw(w,o.s,o.hand,DT);checkSheet(192);const error=throat(w);
  let displaced=0;
  for(let i=0;i<panels.length;i++){
   const {live,rest,mesh}=panels[i],q=live.attributes.position.array,a=rest.attributes.position.array;
   require(mesh.geometry===live&&q.every((x,k)=>x===copy[i][k]),'changed wind');
   for(let k=0;k<q.length;k+=3)if(q[k]!==a[k]||q[k+1]!==a[k+1]||q[k+2]!==a[k+2])displaced++;
  }
  spar.updateWorldMatrix(true,false);
  require(displaced>0&&matrix.equals(spar.matrixWorld)&&anchor.equals(boat.damage.anchor.get(cut.id)),'changed spar');
  return {panels:panels.length,displaced,error};
 };
 const near=inspect();place(s,t,axis.clone().multiplyScalar(312));transition(p);checkSheet(48);
 // Shift the incoming packet while the display eases and vary eye distance
 // independently of the ship-to-ship vent policy. Check before scene traversal.
 place(s,t,axis.clone().multiplyScalar(322));snap(p);
 const swaps=[];
 for(const [range,expected] of [[220,false],[290,false],[291,true],[226,true],[225,false],[291,true],[225,false]]){
  const last=boat.model;
  boat.frame(w,DT,false,false,false,range,null);o.fx.draw(DT);o.breach.draw(w,o.s,o.hand,DT);
  checkSheet(48);
  require(boat.distant===expected&&boat.root===root&&o.fx.scars.get(b.id)===mark&&boat.damage.anchor.has(cut.id),'rig '+t.design+' @'+range);
  swaps.push({range,far:expected,swapped:last!==boat.model,error:throat(w),interpolationLag:root.position.distanceTo(boat.next)});
  o.post.draw(scene,camera,DT);
 }
 require(swaps[0].interpolationLag>1&&swaps.slice(2).filter(x=>x.swapped).length===4,'interpolation or hysteresis');
 place(s,t,axis.clone().multiplyScalar(111));transition(p);
 require(!boat.distant&&original!==boat.model,'did not return to full rig');
 const back=inspect();
 place(s,t,axis.clone().multiplyScalar(1110));transition(p);checkSheet(0);
 require(!o.fleet.has(t.id)&&!o.fx.scars.has(b.id),'failed cull');
 place(s,t,axis.clone().multiplyScalar(320));transition(p);checkSheet(48);
 require(o.fleet.get(t.id)!==boat&&o.fx.scars.get(b.id)!==mark,'retained culled rig');
 return {design:t.design,near,back,swaps,reentry:throat(w)};
}
window.lab.lifecycle=function(tape){
 const rows=Object.fromEntries(tape.map(row=>[row.name,row]));
 const checks=[];
 for(const chain of [['quarter02','deploy','weave','lastOpen','insideSeal','replaceSkin','restored'],['stern24','weak','vacuum','spent'],['bow05','split','relaunch'],['sail2'],['sail5'],['sail10'],['sail24']]){
  enter(rows[chain[0]].packet,1);select(2);
  for(const name of chain){
   const {packet,active}=rows[name],{world:w}=packet;
   transition(packet);checkSheet(active?48:0);
   const t=w.ships[1],b=w.holes[0];
   checks.push({name,tick:w.frame,id:t.id,mode:t.mode,pressure:t.pressure,skin:b?.skin,open:b?.open,quads:o.breach.count/4,visible:!!o.breach.mesh?.visible,error:active?throat(w):null});
   if(name==='relaunch'){
    const restored=structuredClone(packet),old=rows.bow05.packet.world.ships[1];
    Object.assign(restored.world.ships[1],{p:old.p,f:old.f});transition(restored);checkSheet(0);
    require(!o.fleet.has(old.id)&&o.fleet.has(t.id)&&o.fx.scars.size===0,'stale ship');
   }
  }
 }
 const rigs=['quarter02','bow05','keel10','stern24'].map(name=>{
  const p=rows[name].packet;return tiers(p,rows['sail'+p.world.ships[1].design].packet);
 });
 const clean=[];
 for(let i=0;i<6;i++){
  enter(rows.keel10.packet,1);select(2);o.draw(DT,false,trim);checkSheet(48);
  const m=o.breach.mesh,released=[0,0,0];
  [m.geometry,m.material,m.material.map].forEach((v,j)=>v.addEventListener('dispose',()=>released[j]++));
  o.reset();o.reset();verify();
  require(released.every(v=>v===1)&&!m.parent&&!o.breach.mesh&&!o.breach.time&&!o.fleet.size&&!o.fx.scars.size&&!o.packet,'leaked resource');
  clean.push({...r.info.memory,programs:r.info.programs.length,released});
 }
 require(clean.slice(1).every(rec=>JSON.stringify(rec)===JSON.stringify(clean[1])),'growth '+JSON.stringify(clean));
 return {checks,rigs,swaps:rigs.reduce((n,a)=>n+a.swaps.filter(x=>x.swapped).length,0),clean};
};

// Real held pose, two independent jitter histories. No camera/mesh motion or
// readback cost inside measured intervals: compose + full scene and optics.
const raf=()=>new Promise(done=>requestAnimationFrame(done));
function fleet(packet){
 const p=structuredClone(packet),w=p.world,[s,t]=w.ships,b=w.holes[0];
 const up=v3(s.p).normalize(),f=v3(s.f),x=v3(t.p).sub(v3(s.p)).normalize();
 for(let i=0;i<10;i++){
  const ship={...t,id:100+i,design:[2,5,10,24][i%4]};
  const offset=x.clone().multiplyScalar(i===0?140:290+10*(i%5));
  offset.addScaledVector(f,(i%5-2)*(i===0?14:45)).addScaledVector(up,i<5?-37:40);
  place(s,ship,offset);w.ships.push(ship);w.holes.push({...b,id:1000+i,ship:ship.id});
 }
 return p;
}
async function timed(packet,level,aa,extra,block=1){
 enter(packet,level);require(o.fleet.size===packet.world.ships.length,'cull in benchmark');
 const posts=[o.post,extra];for(const p of posts){p.step=0;p.flow.reset();}
 const arms=[0,aa?0:2],work=[],gpu=[],submission=[],cpu=[];
 const step=(i,k)=>{
  select(arms[i]);const p=o.breach;p.time=k*DT;
  p.draw(o.packet.world,o.s,o.hand,DT);r.info.reset();posts[i].draw(scene,camera,DT);
 };
 for(let k=0;k<16;k++)for(let i=0;i<2;i++){
  step(i,k);work[i]={draws:r.info.render.calls,tris:r.info.render.triangles,vertices:o.breach.count};
 }
 const crowd=packet.world.ships.length>2;
 const add=aa?0:(crowd?10:1)*48;
 require(work[1].vertices-work[0].vertices===add&&work[1].draws-work[0].draws===Number(!crowd&&!aa)&&work[1].tris-work[0].tris===add/2,'bench delta '+JSON.stringify(work));
 verify();await raf();gl.getParameter(timer.GPU_DISJOINT_EXT);
 let disjoint=0;
 const pairs=block===1?40:24;
 for(let k=0;k<pairs;k++){
  const qs=[gl.createQuery(),gl.createQuery()],times=[];
  await raf();
  for(const i of k%2?[1,0]:[0,1]){
   gl.beginQuery(timer.TIME_ELAPSED_EXT,qs[i]);const t=performance.now();
   for(let j=0;j<block;j++)step(i,k*block+j+16);
   times[i]=(performance.now()-t)/block;gl.endQuery(timer.TIME_ELAPSED_EXT);
   require(r.info.render.calls===work[i].draws&&r.info.render.triangles===work[i].tris,'unstable render work');
  }
  gl.flush();let wait=0;do{await raf();require(++wait<=90,'timer query timeout');}while(qs.some(q=>!gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE)));
  if(gl.getParameter(timer.GPU_DISJOINT_EXT))disjoint++;
  else {gpu.push(qs.map(q=>gl.getQueryParameter(q,gl.QUERY_RESULT)/1e6/block));submission.push(times);}
  for(const q of qs)gl.deleteQuery(q);
 }
 require(gpu.length>=pairs*.9&&gpu.every(a=>a.every(v=>v>0)),'too few GPU queries');verify();
 for(let k=-3;k<16;k++){
  const sample=[];
  for(const i of k%2?[1,0]:[0,1]){
   select(arms[i]);const f=o.breach;f.time=0;
   const start=performance.now();for(let n=0;n<1000;n++)f.draw(o.packet.world,o.s,o.hand,DT);
   sample[i]=performance.now()-start; // ms per 1000 draws = us/draw
  }
  if(k>=0)cpu.push(sample);
 }
 return {level,aa,block,ships:o.fleet.size,work,disjoint,gpuMs:gpu,submitMs:submission,cpuUs:cpu};
}
window.lab.bench=async function(rows){
 require(timer,'WebGL timer query not supported');
 const packet=rows.find(r=>r.name==='keel10').packet,mixed=fleet(packet),extra=new Optics(r),result={};
 for(const [name,level] of [['High',1],['Lean',0]]){
  extra.size(W,H,level);
  for(const block of [1,8]){
   const key=name+(block===1?'':'-x8');
   result[key+'-AA']=await timed(packet,level,true,extra,block);
   result[key+'-single']=await timed(packet,level,false,extra,block);
   result[key+'-mixed-AA']=await timed(mixed,level,true,extra,block);
   result[key+'-mixed']=await timed(mixed,level,false,extra,block);
  }
 }
 extra.size(W,H,0);extra.tri.geometry.dispose();
 for(const m of [extra.taa,extra.glow,extra.present,extra.flow.material,extra.flow.cloth,extra.flow.blank])m.dispose();
 o.reset();for(const p of proto)p.reset();verify();return result;
};
window.lab.motion=function({packet}){
 enter(packet,1);
 const x=490,y=250,w=300,h=218;
 const c=document.createElement('canvas');c.width=w;c.height=h;
 const ctx=c.getContext('2d',{willReadFrequently:true}),im=ctx.createImageData(w,h),bytes=new Uint8Array(w*h*4);
 const frames=[];
 for(const n of [0,1,2]){
  select(n);o.breach.time=.37-8*DT;o.post.step=0;o.post.flow.reset();
  for(let j=0;j<8;j++)draw(o.breach);
  for(let j=0;j<32;j++){
   gl.readPixels(x,H-y-h,w,h,gl.RGBA,gl.UNSIGNED_BYTE,bytes);
   for(let k=0;k<h;k++)im.data.set(bytes.subarray(k*w*4,(k+1)*w*4),(h-k-1)*w*4);
   ctx.putImageData(im,0,0);
   frames.push({arm:['stock','raised','trial'][n],index:j,time:o.breach.time,png:c.toDataURL().split(',')[1]});
   for(let k=0;k<3;k++)draw(o.breach);
  }
 }
 verify();return {x,y,w,h,frames};
};
