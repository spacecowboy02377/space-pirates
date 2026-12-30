// Run the real control maps, 30 Hz world, both observers and Flight's actual post control flow.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {createInterface} from 'node:readline';
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {v,point} from '../../Playtest/src/assets.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {Gallery} from '../../Playtest/src/gallery.js';
import {Optics} from '../../Playtest/src/optics.js';
import {recordingOcean} from '../Parallax/sink.mjs';
import {webFlight} from '../KeyParity/web.mjs';
const read=p=>readFileSync(p,'utf8').replaceAll('\r\n','\n');
const out={three:T.REVISION,node:process.version,frames:0,tracks:[],failures:[],hdrpCameraBlur:false};
const short=process.argv.includes('--short');
const proc=spawn('dotnet',['cpu/Pilot.dll','Unity/Assets/Resources'],{stdio:['pipe','pipe','inherit']});
const done=once(proc,'exit'),lines=createInterface({input:proc.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
async function ask(data){proc.stdin.write(JSON.stringify(data)+'\n');const line=await lines.next();assert(!line.done,'recorder stopped');return JSON.parse(line.value);}
let clock=0;
Object.defineProperty(globalThis,'performance',{value:{now:()=>clock},configurable:true});
const vector=a=>v(a.x,a.y,a.z),deg=180/Math.PI;
const angle=(a,b)=>Math.atan2(v().crossVectors(a,b).length(),a.dot(b))*deg;
const code=k=>/^\d$/.test(k)?'Digit'+k:/^[A-Z]$/.test(k)?'Key'+k:k;
const native=k=>/^\d$/.test(k)?'Alpha'+k:k.startsWith('Arrow')?k.slice(5)+'Arrow':k;
const lens=c=>({up:vector(c.up),right:vector(c.right),eye:vector(c.eye),axis:vector(c.axis),fov:c.fov});
const axes=['up','right','axis'];
const max=(o,k,n)=>{assert(Number.isFinite(n),k);o[k]=Math.max(o[k]??0,n);};
const csv=['id,frame,rayX,rayY,rayZ,rawX,rawZ,presentX,presentY,presentZ,inputDeg,managedStepDeg,flightStepDeg,managedRollDeg,flightRollDeg,managedForwardDeg,flightForwardDeg,flightShutter,flightHold'];
const tape=[];
function stage(still){
  const {o,reset}=recordingOcean(Ocean,T,{},16/9);
  o.gallery=new Gallery();reset();
  // No claim about pixels from this path. The separate WebGL probe renders the same packets.
  const empty=new T.Scene();const nop=()=>{};
  if(!still){
    o.post=new Optics({extensions:{has:()=>true},render:nop,setRenderTarget:nop,getClearColor:nop,getClearAlpha:()=>1,setClearColor:nop});
    o.post.size(1920,1080,1);
  }
  return (packet,focus,dt)=>{
    if(packet){
      const h=packet.world.people.find(h=>h.id===packet.id),s=packet.world.ships.find(t=>t.id===h.ship);
      o.snapshot(packet,s,h);
    }
    const {world}=o.packet,h=o.hand;
    for(const [id,t] of o.fleet){
      const own=id===o.s.id;
      if(still){t.root.position.copy(t.next);t.root.quaternion.copy(t.rotation);}
      else t.frame(world,dt,own&&(h.room===3||h.room===4),false,own,own?0:t.next.distanceTo(o.fleet.get(o.s.id).next),o.camera.position);
    }
    if(still)o.lastRoom=-1;
    o.observe(dt,focus);
    const c=o.camera,dir=(x,y,z)=>point(v(x,y,z).applyQuaternion(c.quaternion));
    const result={eye:point(c.position),up:dir(0,1,0),axis:dir(0,0,-1),right:dir(1,0,0),fov:c.fov};
    if(!still){
      o.post.draw(empty,c,dt);
      const u=o.post.taa.uniforms;
      result.shutter=u.shutter.value;result.hold=u.hold.value;result.valid=o.post.flow.ready;
    }
    const clip=c.projectionMatrix.clone().multiply(c.matrixWorldInverse);
    result.project=p=>{const q=point(p).applyMatrix4(clip);return v(960*(1+q.x),540*(1-q.y),0);};
    return result;
  };
}
function projection(c,p){
  const rel=p.clone().sub(c.eye),z=c.axis.dot(rel),focal=540/Math.tan(c.fov/(2*deg));
  assert(z>.14,'marker behind near plane');
  const pixel=v(960+focal*c.right.dot(rel)/z,540-focal*c.up.dot(rel)/z,0);
  assert(pixel.x>0&&pixel.x<1920&&pixel.y>0&&pixel.y<1080,'marker offscreen');
  if(c.project)assert(pixel.distanceTo(c.project(p))<.001,'Three vs pinhole');return pixel;
}
function delta(a,b){
  const carried=a.right.clone().applyQuaternion(new T.Quaternion().setFromUnitVectors(a.axis.clone().normalize(),b.axis.clone().normalize()));
  return {up:angle(a.up,b.up),right:angle(a.right,b.right),roll:angle(carried,b.right),forward:angle(a.axis,b.axis),
    markerPx:a.marker.distanceTo(b.marker),markerDeg:angle(a.marker,b.marker),eyeM:a.eye.distanceTo(b.eye)};
}
const fields=['rawManaged','rawFlight','managed','flight'];
const hash=()=>createHash('sha256');
async function route(design,sign,mode,hz=30,stride=1){
  const port=mode.startsWith('port'),miss=mode.endsWith('miss'),free=mode==='port-free';
  const turn=port?(miss?5:0):(design===10?7:6),climb=port&&sign<0?210:0;
  const start=port?turn+climb:turn+190;
  const id=[design,mode,sign>0?'up':'down',hz,stride].join('/');
  const view=await webFlight(read,false,{mode:'solo',fixture:'free',hull:design});
  const pair=await ask({design,crew:view.launch.crew,sign,hz,stride,turn,mode});
  const motion=stage(false),settled=stage(true);
  view.feed(pair);view.clear();
  const n=hz/30,end=port?start+320:start+310;
  const stats={id,start,frames:0,checks:0,controls:{},cuts:[],peaks:Object.fromEntries(fields.map(k=>[k,{}])),crossing:null,minimumM:Infinity,vertical:0,zero:0};
  const check=(test,msg)=>{stats.checks++;if(!test)out.failures.push(id+': '+msg);};
  const stimulus=hash(),poses=hash(),final=hash(),protectedLenses=hash();let last,rawLast,packet=pair,down=[],history=[],observed=0,prevCut=null;
  let minAlong=Infinity,maxAlong=-Infinity,gunFrames=0,parkedFrames=0;
  const keysAt=frame=>{
    if(port){
      if(frame<climb)return ['E'];if(frame<start)return ['D'];
      return frame===start?['P',...(free?[]:['Y']),'S']:['S'];
    }
    if(frame<turn)return ['D'];
    const t=frame-start;
    if(t===-10)return ['T'];if([-8,-6,-4].includes(t))return ['5'];
    if(mode==='switch'&&t===166)return ['4'];
    if(mode==='switch'&&[185,187,189].includes(t))return ['5'];
    if(mode==='switch'&&t===235)return ['4'];
    if(mode==='fire'&&t>=161&&t<164)return ['ArrowRight'];
    if(mode==='fire'&&t===166)return ['Space'];
    if(mode==='switch'&&[168,245].includes(t))return ['Space'];
    return [];
  };
  for(let i=0;i<end*n;i++){
    const tick=Math.floor(i/n),keys=keysAt(tick);
    for(const k of down)if(!keys.includes(k))view.key('keyup',code(k));
    for(const k of keys)if(!down.includes(k))view.key('keydown',code(k));
    const edge=keys.join()!==down.join();down=keys;view.advance(1000/hz);clock+=1000/hz;
    const commands=view.clear(),emit=(i+1)%(stride*n)===0||commands.some(o=>o.op==='press')||!i;
    const r=await ask({keys:keys.map(native),commands,emit});
    if(emit){packet=r.packet;view.feed(packet);}
    const local=view.local();assert.equal(r.focus,local.track,id+' Y');
    if(emit)assert(Math.hypot(...r.trim.map((x,j)=>x-local.trim[j]))<1e-6,id+' trim');
    assert.equal(r.step,i+1);out.frames++;stats.frames++;
    const {ui,world}=packet,h=world.people.find(p=>p.id===packet.id),s=world.ships.find(q=>q.id===h.ship);
    const parked=!!ui.sightNote;
    assert.equal(h.room,r.nativeRoom);assert.equal(h.slot,r.nativeSlot);
    const {rollRight,...other}=ui;
    stimulus.update(JSON.stringify([r.frame,keys,commands,r.axes,r.focus,r.trim,emit?[world,other]:null]));
    const b=motion(r.packet,local.track,1/hz),a=lens(r.lens);
    const cut=[h.room,h.slot,parked,local.track].join('/');
    const change=prevCut!==cut;
    if(change){
      stats.cuts.push({frame:r.frame,from:prevCut,to:cut,fov:b.fov,nativeFov:a.fov,hold:b.hold,shutter:b.shutter,note:ui.sightNote});
      assert(b.shutter===0&&b.hold===0&&!b.valid,'history persisted over cut');
      assert.equal(a.fov,b.fov);
      rawLast=last=null;history=[];
    }else assert(b.shutter>0&&b.hold===1&&b.valid,'unexpected lost history');
    prevCut=cut;
    if(emit){
      const j=settled(packet,r.focus,1/hz),c=lens(r.still);
      max(stats.controls,'settledEyeM',j.eye.distanceTo(c.eye));
      max(stats.controls,'settledBasisDeg',Math.max(...axes.map(k=>angle(j[k],c[k]))));
      assert.equal(j.fov,c.fov);
      if(h.room===3){
        gunFrames++;if(parked)parkedFrames++;
        assert.equal(r.arc,!parked,id+' battery barring');assert(!ui.rollReady&&!ui.verticalSight&&a.fov===34&&b.fov===34);
        if(!parked)assert(Math.abs(r.rel.x)/vector(r.rel).length()>=.11999,'impossible battery almost vertical');
      }
      if(miss||free||h.room===3||r.frame<start)protectedLenses.update(JSON.stringify([r.frame,a,b,c,j]));
      poses.update(JSON.stringify([r.frame,c.eye,j.eye,c.fov,j.fov,a.eye,b.eye,a.fov,b.fov]));
      if(tick>end-14)final.update(JSON.stringify([r.frame,c,j,rollRight]));
      if(design===2&&sign===1&&hz===30&&stride===1&&['port','watch','switch'].includes(mode)){
        const keep=mode==='port'?r.frame>=130&&r.frame<=172:mode==='watch'?r.frame>=330&&r.frame<=372:r.frame>=340&&r.frame<=453;
        if(keep)tape.push({id,packet,focus:r.focus,trim:r.trim,lens:b});
      }
      r.raw=[c,j];
    }
    if(h.room===3&&keys.includes('Space')){
      (stats.trigger??=[]).push({frame:r.frame,parked,arc:r.arc,ratio:r.rel.x/vector(r.rel).length(),shots:world.shots.length,ammo:s.ammo,note:ui.sightNote});
    }
    if(tick<start||free||h.room===3||(mode==='switch'&&h.slot!==2)){rawLast=last=null;history=[];continue;}
    assert(!parked&&!ui.defending&&ui.rollReady&&ui.targetChoice===ui.locked&&ui.tab===0,id+' changed lock');
    if(port)assert(h.room===1&&r.focus&&ui.locked===-1&&(world.frame<=start||s.nav===0&&s.throttle<0),id+' helm at '+r.frame);
    else assert(h.room===4&&h.slot===2&&ui.locked===world.ships[1].id&&ui.zone===1);
    if(emit){
      const rel=vector(r.rel),m=Math.hypot(rel.x,rel.z),along=port?rel.z:rel.x;
      minAlong=Math.min(minAlong,along);maxAlong=Math.max(maxAlong,along);
      if(m<stats.minimumM){stats.minimumM=m;stats.crossing={frame:r.frame,local:r.rel,ref:rollRight,natural:r.natural,ready:r.ready,distance:ui.distance};}
      stats.zero+=Number(vector(rollRight).lengthSq()<.5);stats.vertical+=Number(ui.verticalSight);
      if(!port&&m<3)assert(r.ready&&ui.distance>24,id+' enemy not legal');
    }
    if(mode==='fire'&&world.shots.length)stats.shot??={frame:r.frame,trim:r.trim,bolt:world.shots[0]};
    if(tick-start<10)continue;
    const target=vector(port?ui.point:ui.aimPoint),mark=target.clone().add(v(9,0,0));
    const now={frame:r.frame,rel:vector(r.rel),ray:r.rel,natural:r.natural,roll:rollRight,held:r.nativeRight,views:{managed:a,flight:b}};
    if(emit)[now.views.rawManaged,now.views.rawFlight]=r.raw;
    for(const c of Object.values(now.views)){
      for(const k of axes)assert(Math.abs(c[k].length()-1)<1e-5);
      assert(Math.abs(c.up.dot(c.axis))<1e-5&&angle(v().crossVectors(c.up,c.axis),c.right)<.0001,'reflected more than once');
      c.marker=projection(c,mark).sub(projection(c,target));
    }
    if(emit)max(stats.controls,'settledMarkerPx',r.raw[0].marker.distanceTo(r.raw[1].marker));
    if(last){
      const input=angle(last.rel,now.rel),deltas={};max(stats,'inputDeg',input);
      for(const key of fields){
        const prev=key.startsWith('raw')?rawLast:last;
        const a=prev?.views[key],b=now.views[key],peak=stats.peaks[key];if(!a||!b)continue;
        const x=deltas[key]=delta(a,b);
        if(x.roll>(peak.roll??-1))peak.worst={frame:r.frame,from:prev.ray,to:now.ray,natural:[prev.natural,r.natural],presented:[prev.roll,rollRight],held:[prev.held,r.nativeRight],input:angle(prev.rel,now.rel),...x};
        for(const [metric,val] of Object.entries(x))max(peak,metric,val);
        if(history.length===3*n&&history[0].views[key]){
          const window=delta(history[0].views[key],b);
          for(const metric of ['up','roll','forward','markerDeg'])max(peak,metric+'100ms',window[metric]);
        }
      }
      if(design===2&&hz===30&&stride===1&&['port','watch','port-miss','watch-miss'].includes(mode)){
        const {managed:m,flight:f}=deltas;csv.push([id,r.frame,...now.rel.toArray(),r.natural.x,r.natural.z,...vector(rollRight).toArray(),input,m.up,f.up,m.roll,f.roll,m.forward,f.forward,b.shutter,b.hold].join(','));
      }
    }
    if(emit)rawLast=now;last=now;history.push(now);if(history.length>3*n)history.shift();observed++;
  }
  stats.gunFrames=gunFrames;stats.parkedFrames=parkedFrames;
  stats.stimulus=stimulus.digest('hex');stats.eyesAndFov=poses.digest('hex');stats.controlBasis=protectedLenses.digest('hex');stats.finalBasis=final.digest('hex');
  if(mode==='switch'){
    const shot=packet.world.events.find(e=>e.ship===packet.world.ships[0].id&&e.kind==='cannon');
    stats.fired=shot?.text;check(parkedFrames>0&&gunFrames>parkedFrames&&!!shot,'parked then live battery');
    const [blocked,live]=stats.trigger;check(blocked.parked&&blocked.shots===0&&!live.parked&&live.shots>0,'barred then admitted Space');
  }
  if(mode==='fire')check(stats.shot?.bolt.kind===2&&stats.shot.trim[0]>0,'trimmed watch shot');
  if(!free){
    check(observed>100&&minAlong<0&&maxAlong>0,'no crossing');
    check(stats.inputDeg<1.2,'large input: '+stats.inputDeg);
    if(!miss)check(stats.minimumM<1,'missed pole: '+stats.minimumM);else check(stats.minimumM>1,'negative too close');
    for(const [key,p] of Object.entries(stats.peaks)){
      const bound=key.startsWith('raw')&&stride===3?18:7;
      check(p.roll<=bound&&p.up<=bound&&p.right<=bound&&p.markerDeg<=bound,`${key}: step roll ${p.roll.toFixed(3)}°, marker ${p.markerDeg.toFixed(3)}°`);
      check(p.roll100ms<=18&&p.up100ms<=18&&p.markerDeg100ms<=18,`${key}: 100 ms roll ${p.roll100ms.toFixed(3)}°`);
    }
    check(stats.controls.settledMarkerPx<.02,'marker parity');
  }
  check(stats.controls.settledBasisDeg<.001&&stats.controls.settledEyeM<.001,'settled camera parity');
  out.tracks.push(stats);
}
try{
  for(const design of short?[2]:[2,5,10,24])for(const sign of short?[1]:[1,-1]){
    for(const mode of short?['port','watch','switch']:['port','watch','port-miss','watch-miss','switch'])await route(design,sign,mode);
  }
  if(!short){
    await route(2,1,'port-free');await route(2,1,'fire');
    for(const mode of ['watch','port'])for(const [hz,stride] of [[60,1],[120,1],[60,3]])await route(2,1,mode,hz,stride);
  }
  writeFileSync('frames.csv',csv.join('\n')+'\n');writeFileSync('tape.json',JSON.stringify(tape));
}finally{proc.stdin.end();assert.equal((await done)[0],0);}
console.log(JSON.stringify(out));
