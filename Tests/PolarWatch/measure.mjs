// Current poses, not reimplemented roll formulae. Static and filtered camera paths are independent.
import assert from 'node:assert/strict';
import {createInterface} from 'node:readline';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {v,point} from '../../Playtest/src/assets.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {recordingOcean} from '../Parallax/sink.mjs';
import {readSky,orrery,diskRays,angle} from '../StaticSea/sky.mjs';
import {dist,view,diff,flightView} from '../StaticSea/geometry.mjs';
import {poleSweep} from '../StaticSea/poles.mjs';

const sky=n=>readSky(new URL('../../Unity/Assets/Resources/Surface/'+n+'.hdr',import.meta.url));
const flight=orrery(),disks=diskRays(sky('Sky'),flight,0,sky('SkyFlight'));
const report={three:T.REVISION,node:process.version,poles:{},tracks:[],frames:0};
for(const name of ['Negative','Current']){
  const rows=JSON.parse(readFileSync(name+'.json')).filter(r=>r.diagnostic);
  assert(rows.every(r=>r.ui.rollReady===(name==='Current')));
  const data=poleSweep(rows,flightView(flight.system),disks,965,227);
  report.poles[name]=data;
}
let clock=0;
Object.defineProperty(globalThis,'performance',{value:{now:()=>clock},configurable:true});
const recorder=()=>recordingOcean(Ocean,T,{},16/9);
const motion=recorder(),settled=recorder();
const vec=p=>v(p.x,p.y,p.z);
const basis=(a,b)=>Math.max(angle(a.axis,b.axis),angle(a.up,b.up),angle(a.side,b.side));
function readLens(row){
  const c=view(v(...row.eye),v(...row.axis),v(...row.right),row.fov,v(...row.up));
  c.goal=v(...row.goal);c.screen=p=>c.project(diff(p,c.eye));return c;
}
function observe(row,still){
  const {o,reset}=still?settled:motion;
  if(!row.tick)reset();
  const {world,hand,ui,focus}=row,home=world.ships[0],dt=1/30;
  o.snapshot({world,ui},home,hand);
  for(const [id,craft] of o.fleet){
    if(still){craft.root.position.copy(craft.next);craft.root.quaternion.copy(craft.rotation);}
    else craft.frame(world,dt,hand.room===4&&id===home.id,false,id===home.id);
  }
  if(still)o.lastRoom=-1;
  o.observe(dt,focus);
  const cam=o.camera,axis=(x,y,z)=>point(v(x,y,z).applyQuaternion(cam.quaternion));
  const lens=view(point(cam.position),axis(0,0,-1),axis(1,0,0),cam.fov,axis(0,1,0));
  lens.goal=point(o.targetPoint(!focus));
  lens.screen=p=>{const ndc=point(p).project(cam);return {x:960*(1+ndc.x),y:540*(1-ndc.y),visible:Math.max(Math.abs(ndc.x),Math.abs(ndc.y),Math.abs(ndc.z))<1};};
  return lens;
}
function marker(c,p){
  const a=c.screen(c.goal),b=c.screen(p);
  assert(a.visible&&b.visible,'lost tracked point or transverse witness');
  return v(b.x-a.x,b.y-a.y,0);
}
function max(row,values){for(const [k,value] of Object.entries(values)){
  assert(Number.isFinite(value),k);row[k]=Math.max(row[k]??0,value);
}}
const fields=['settledManaged','settledFlight','filteredManaged','filteredFlight'];
let prev,current,history;
for await(const line of createInterface({input:process.stdin,crlfDelay:Infinity})){
  const row=JSON.parse(line),{tick,id,control,world,ui}=row;
  world.people=[]; // Empty art recorder; no body or panel participates in either sight.
  clock+=1000/30;
  if(!tick){
    prev=null;history=[];
    current={id,control,frames:0,minTransverseM:Infinity,minAlong:Infinity,maxAlong:-Infinity,vertical:0,zeroRight:0,
             settled:{},peak:Object.fromEntries(fields.map(k=>[k,{upDeg:-1}]))};
    report.tracks.push(current);
  }
  assert.equal(id,current.id);assert.equal(tick,current.frames++);report.frames++;
  const a=readLens(row.still),b=observe(row,true),c=readLens(row.motion),d=observe(row,false);
  const local=vec(row.local),tag=vec(row.marker),goal=vec(row.focus?ui.point:ui.aimPoint);
  const along=id.includes('watch-spawn')?local.x:local.z;
  current.minAlong=Math.min(current.minAlong,along);current.maxAlong=Math.max(current.maxAlong,along);
  current.minTransverseM=Math.min(current.minTransverseM,Math.hypot(local.x,local.z));
  current.vertical+=Number(ui.verticalSight);current.zeroRight+=Number(!vec(ui.rollRight).lengthSq());
  max(current.settled,{eyeM:a.eye.distanceTo(b.eye),basisDeg:basis(a,b),fovDeg:Math.abs(a.fov-b.fov),
                       goalPx:dist(a.screen(goal),b.screen(goal)),markPx:dist(a.screen(tag),b.screen(tag)),
                       trackedM:Math.max(a.goal.distanceTo(goal),b.goal.distanceTo(goal)),
                       pinholePx:dist(b.screen(tag),b.project(diff(tag,b.eye)))});
  const all=[a,b,c,d];
  const now={tick,local:local.toArray(),frame:world.frame,roll:vec(ui.rollRight).toArray(),held:vec(row.heldRight).toArray(),
             states:all.map(lens=>({axis:lens.axis,up:lens.up,mark:marker(lens,tag),screen:lens.screen(tag)}))};
  if(prev){
    const inputDeg=angle(v(...prev.local),local);
    max(current,{inputDeg});
    for(const [i,key] of fields.entries()){
      const before=prev.states[i],after=now.states[i];
      const upDeg=angle(before.up,after.up),forwardDeg=angle(before.axis,after.axis);
      const imageDeg=angle(before.mark,after.mark),imagePx=dist(before.screen,after.screen);
      if(upDeg>current.peak[key].upDeg){
        const roll=q=>key==='filteredManaged'?q.held:q.roll;
        current.peak[key]={frame:world.frame,inputDeg,upDeg,forwardDeg,imageDeg,imagePx,
                           from:prev.local,to:now.local,roll:[roll(prev),roll(now)]};
      }
      if(history.length===3&&i>=2){
        // Real filtered rotation over one tenth of a second, not a reset-to-goal artifact.
        const first=history[0],earlier=first.states[i];
        max(current,{[key+'Up100ms']:angle(earlier.up,after.up),[key+'Image100ms']:angle(earlier.mark,after.mark),
                     [key+'Forward100ms']:angle(earlier.axis,after.axis),input100ms:angle(v(...first.local),local)});
      }
    }
  }
  prev=now;history.push(now);if(history.length>3)history.shift();
}
assert.equal(report.tracks.length,48);
console.log(JSON.stringify(report));
