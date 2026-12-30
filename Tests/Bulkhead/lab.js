import * as T from 'three';
import {Ocean} from './.work/stock/Playtest/src/stage.js';
import {Optics} from './.work/stock/Playtest/src/optics.js';
import {Debris} from './.work/trial/Playtest/src/ships.js';
import {BreachFX} from './.work/trial/Playtest/src/breach-fx.js';
const sky=document.querySelector('#sky'),scope=document.querySelector('#scope');
scope.getContext('2d',{willReadFrequently:true});
const o=new Ocean(sky,scope,1),{r,scene,camera,post}=o,gl=r.getContext(),arms=[];
const timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');
const DT=1/60,W=1280,H=720,trim={x:0,y:0},ok=(v,s)=>{if(!v)throw Error(s);};
const valid=()=>ok(!gl.isContextLost()&&!gl.getError(),'WebGL error');
let lamps,normalDraw;
window.ready=o.prepare(()=>{}).then(()=>{
 const debug=gl.getExtension('WEBGL_debug_renderer_info');
 lamps=o.lanterns.slice();ok(lamps.length===4,'light budget');
 arms.push({fx:o.fx,breach:o.breach},{fx:new Debris(scene,o.fx.robot),breach:new BreachFX(scene)});
 arms[1].fx.sparks.removeFromParent();arms[1].breach.bind(arms[1].fx.scars,o.cabin);
 normalDraw=arms[1].breach.draw;
 return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),timer:!!timer,webgl:gl.getParameter(gl.VERSION),size:[sky.width,sky.height],hdr:post.hdr,lods:o.yard.lods.size};
});
function enter(n,level,muted=false){
 o.reset();o.fx.sparks.removeFromParent();Object.assign(o,arms[n]);scene.add(o.fx.sparks);
 if(o.level!==level)o.quality(level);
 // Ablate the projectile receipt only for the new pressure-sheet pass. The
 // existing external impact burst, robot, atmosphere and lamp state still run.
 if(n===1)o.breach.draw=muted?function(w,s,h,dt){normalDraw.call(this,{...w,events:w.events.filter(e=>e.kind!=='impact')},s,h,dt);}:normalDraw;
}
function snap(row){
 const {packet}=row,{world:w,id}=packet,h=w.people.find(h=>h.id===id),s=w.ships.find(s=>s.id===h.ship);
 o.snapshot(packet,s,h);
 ok(o.cabin.children.filter(t=>t.isPointLight).length===4&&lamps.every((l,i)=>o.lanterns[i]===l),'lamp pool changed');
 if(h.room===0)for(let i=0;i<4;i++){
  const p=lamps[i],{x,y,z,tint,power}=packet.ui.lamps[i];
  ok(p.color.getHex()===tint&&p.intensity===power&&Math.hypot(p.position.x+x,p.position.y-y,p.position.z-z)<.0001,'cue mismatch');
 }
}
function diff(a,b){
 let clear=0,changed=0,peak=0,warm=0,box=[W,H,0,0];
 for(let i=0;i<a.length;i+=4){
  const d=Math.max(Math.abs(a[i]-b[i]),Math.abs(a[i+1]-b[i+1]),Math.abs(a[i+2]-b[i+2]));
  if(!d)continue;changed++;peak=Math.max(peak,d);
  if(d<24)continue;clear++;
  if(b[i]>165&&b[i]-b[i+2]>38&&b[i]-a[i]>25)warm++;
  const x=(i/4)%W,y=H-1-Math.floor(i/(W*4));box[0]=Math.min(box[0],x);box[1]=Math.min(box[1],y);box[2]=Math.max(box[2],x);box[3]=Math.max(box[3],y);
 }
 return {clear,changed,peak,warm,box:clear?box:null};
}
const screen=p=>{const q=p.clone().project(camera);return [(1+q.x)*W/2,(1-q.y)*H/2];};
function witness(row){
 const b=row.packet.world.holes[0],m=b&&o.fx.scars.get(b.id),f=o.breach;
 let jet=0,chip=0;
 for(let i=0;i<f.count;i+=4){const tile=Math.floor(f.uv.getX(i)*4)+4*Math.floor(f.uv.getY(i)*4);if(tile===0)jet++;if(tile===15)chip++;}
 const at=m?m.getWorldPosition(new T.Vector3()):f.count?f.origin:null;
 return {at:at&&screen(at),local:m?.position.toArray(),n:m&&new T.Vector3(0,0,1).applyQuaternion(m.quaternion).toArray(),lampCount:lamps.length,jet,chip,robot:!!m?.userData.drone.visible,triangles:r.info.render.triangles,draws:r.info.render.calls,quads:f.count/4,marks:o.fx.scars.size,particles:o.fx.sparks.count,eye:camera.position.toArray(),rotation:camera.quaternion.toArray()};
}
function readPixels(){const a=new Uint8Array(W*H*4);gl.readPixels(0,0,W,H,gl.RGBA,gl.UNSIGNED_BYTE,a);valid();return a;}
function coverage(obj){
 function held(){post.step=0;post.flow.reset();for(let j=0;j<8;j++){r.info.reset();post.draw(scene,camera,DT);}return readPixels();}
 ok(obj.visible,'absent coverage subject');const shown=held();obj.visible=false;
 try{return diff(held(),shown);}finally{obj.visible=true;}
}
function save(x=0,y=0,w=W,h=H,paint=false){
 const c=document.createElement('canvas');c.width=w;c.height=h;const ctx=c.getContext('2d');ctx.drawImage(sky,-x,-y);if(paint)ctx.drawImage(scope,-x,-y);
 return c.toDataURL().split(',')[1];
}
function deterministic(fn){
 let seed=781,now=0;const rnd=Math.random;
 try{performance.now=()=>now;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);return fn(t=>{now=t*1000/30;seed=781+t;});}
 finally{Math.random=rnd;delete performance.now;}
}
window.study=({subset,level,key,quick})=>{
 const images={},frames=[],cached={},crops={};
 // Material creation consumes the same RNG as the stock world-space sparks.
 // Prime each cache before the paired samples; re-seed at each packet edge.
 for(const n of [0,1])deterministic(clock=>{
  enter(n,level);clock(subset[1].packet.world.frame);snap(subset[1]);o.draw(DT,false,trim);
 });
 const samples=quick?['before','4','18','robot','seal','quiet','clean']:['before','0','2','4','7','10','14','15','18','place','robot','last','seal','quiet','deck','clean'];
 for(const [label,n] of [['stock',0],['aa',0],['without',1],['trial',1]])deterministic(clock=>{
  enter(n,level,label==='without');let previous=null;
  for(const row of subset){
   const name=row.name.split('-')[1],tick=row.packet.world.frame;
   const restart=previous===null||tick-previous>1;
   if(restart){post.step=0;post.flow.reset();if(previous!==null)o.fx.draw((tick-previous)/30);}
   clock(tick);snap(row);previous=tick;
   // Preserve actual 30 Hz packets at 60 Hz around contact. Settle discontinuous repair snapshots independently.
   const draws=restart?8:2;o.breach.time=row.phase-draws*DT;
   for(let i=0;i<draws;i++)o.draw(DT,false,trim);
   const saveFrames=level===1&&(label==='stock'||label==='trial');
   if(saveFrames&&['4','robot','seal','quiet','clean','18'].includes(name)){
    images[`${name}-${label}`]=save();
    if(['4','robot'].includes(name))images[`${name}-${label}-scope`]=save(0,0,W,H,true);
   }
   if(!quick&&saveFrames&&row.age<=18&&['05','10','24'].includes(key)){
    if(name==='0'&&label==='stock'){
     const [x,y]=witness(row).at;crops.motion=[Math.max(0,Math.min(W-464,Math.round(x)-232)),Math.max(0,Math.min(H-336,Math.round(y)-168)),464,336];
    }
    if(crops.motion)images[`motion-${name}-${label}`]=save(...crops.motion);
   }
   if(!samples.includes(name))continue;
   const a=readPixels(),m=witness(row);
   if(name==='quiet')m.gaugeVisible=coverage(o.breach.mesh);
   if(name==='robot')m.robotVisible=coverage(o.fx.scars.values().next().value.userData.drone);
   if(label==='stock')cached[name]={a,m};
   if(label==='aa')cached[name].aa=diff(cached[name].a,a);
   if(label==='without')cached[name].muted=a;
   if(label==='trial'){
    const q=cached[name],ab=diff(q.a,a),chip=diff(q.muted,a);
    ok(q.aa.clear===0,`invalid A/A ${key}-${name} ${JSON.stringify(q.aa)}`);
    ok(m.draws===q.m.draws&&m.triangles===q.m.triangles&&m.quads===q.m.quads,`work changed ${key} ${name} ${JSON.stringify([m,q.m])}`);
    ok(JSON.stringify(m.eye)===JSON.stringify(q.m.eye)&&JSON.stringify(m.rotation)===JSON.stringify(q.m.rotation),'camera drift');
    ok(m.particles===q.m.particles&&m.robot===q.m.robot,'ordinary particles or robot changed');
    const b=row.packet.world.holes[0];
    ok(m.chip===(row.age>=0&&row.age<15?15:0)&&m.jet===(b?.open?4:0),'unexpected jet or chips');
    if(name==='clean'||name==='before'||name==='deck')ok(ab.clear===0,'unexpected difference '+name);
    if(name==='clean')ok(!m.marks&&!m.quads,'stale sheet');
    if(key==='24'&&name==='quiet')ok(m.gaugeVisible.clear>q.m.gaugeVisible.clear,'aft gauge masked after seal '+JSON.stringify([q.m.gaugeVisible,m.gaugeVisible]));
    frames.push({name,tick,stock:q.m,trial:m,aa:q.aa,ab,chip});delete cached[name];
   }
  }
 });
 valid();return {key,level,frames,crops,images};
};
