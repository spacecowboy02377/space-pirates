import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {point} from '../../Playtest/src/assets.js';
import {Reacquire} from './reacquire.mjs';

const dir=process.argv[2], quick=process.argv.includes('--quick');
const read=f=>fs.readFileSync(path.join(dir,f),'utf8');
const checks=JSON.parse(read('checks.json'));
const vectors=JSON.parse(read('vectors.json'));
for(const {Key,during,steps} of vectors) {
  const filter=new Reacquire(), base=point(steps[0].s.p);
  function observe({ms,frame,h,s,permit,cut,expected}) {
    const shift=filter.step(ms,frame,h,s,permit,cut,base,1,.3);
    assert.equal(!!shift,expected,`${Key} during=${during} at ${ms}`);
  }
  if(during===undefined) steps.forEach(observe);
  else {
    for(let ms=0;ms<1000;ms+=20) observe({...steps[0],ms});
    assert.ok(filter.stale);
    steps.slice(1).forEach(observe);
  }
}
assert.equal(vectors.length,checks.interlocks.length*2+checks.boundaries);
checks.flightInterlocks=vectors.length-checks.boundaries;
const long=JSON.parse(fs.readFileSync('../../Evidence/LongWire/results.json','utf8'));
const archived=new Map(long.map(x=>[`${x.rtt}/${x.seed}`,x.recovery]));
const v=p=>new T.Vector3(p.x,p.y,p.z), flip=p=>p.clone().multiply(new T.Vector3(-1,1,1));
const add=(a,b)=>a.clone().add(b), round=x=>Math.round(x*1000)/1000;
let clock=0, matches=0, maxRoot=0, maxOffset=0, cleanSamples=0, releaseMatches=0;
// Only this child process sees the deterministic clock. Vessel.snap and .frame sample it separately.
Object.defineProperty(globalThis,'performance',{value:{now:()=>clock}});

function replay(trial,{hz,rows}) {
  const filters=trial.ramps.map(ms=>new Reacquire(ms)), dt=1/hz;
  const camera=new T.PerspectiveCamera(51,16/9,.14,12000), root=new T.Group();
  const boat=Object.assign(Object.create(Vessel.prototype),{
    root,next:new T.Vector3(),rotation:new T.Quaternion(),axis:new T.Matrix4(),
    sections:[],damage:{update(){}},wake:{draw(){}}
  });
  const scene=Object.assign(Object.create(Ocean.prototype),{camera,post:{},pose:new T.Quaternion(),
    look:new T.Matrix4(),cabin:{visible:false},market:{visible:false},fleet:new Map(),people:new Map()});
  let k=-1,last, index=0;
  const series=[];
  for(let t=1500;t<22500;t+=3000/hz) {
    while(trial.packets[k+1]?.at<=t) {
      last=trial.packets[++k]; clock=last.at/3;
      boat.snap(last.s);
    }
    const {frame,h,s,ui,permit}=last;
    clock=t/3;
    if(t===1500){root.position.copy(boat.next);root.quaternion.copy(boat.rotation);}
    const before=root.position.clone();
    const alpha=before.distanceTo(boat.next)>62?1:1-Math.exp(-26*dt);
    boat.frame({frame},dt,false,true,true);
    const actor=new T.Vector3(-h.x,2.1,h.z);
    if(t>=9000) {
      assert.equal(h.room,2);
      scene.fleet.set(s.id,boat);scene.people.set(h.id,{position:actor});
      Object.assign(scene,{s,hand:h,packet:{ui}});
      scene.observe(dt,false);
    }
    const shifts=filters.map(f=>f.step(clock,frame,h,s,permit,false,before,alpha,1-Math.exp(-19*dt)));
    if(!trial.held) {assert.ok(shifts.every(x=>!x)); cleanSamples++;}
    if(t<17400) continue;
    const row=rows[index++];assert.equal(row.k,k);assert.equal(row.t,t);
    maxRoot=Math.max(maxRoot,root.position.distanceTo(point(row.fr)));
    const centre=root.localToWorld(actor.clone().add(new T.Vector3(0,1.15,0)));
    const edge=(dr,de)=>{
      const c=centre.clone().add(dr).sub(de).project(camera);
      return c.z<-1||c.z>1 ? 1000 : Math.max(Math.abs(c.x),Math.abs(c.y));
    };
    const zero=new T.Vector3();
    const u={r:v(row.ur),e:v(row.ue),edge:row.edge};
    const f={r:flip(root.position),e:flip(camera.position),edge:edge(zero,zero)};
    const variants=[{u,f}];
    for(const [j,js] of shifts.entries()) {
      const cs=row.shifts.find(a=>a.j===j);
      assert.equal(!!js,!!cs,`divergent activation at ${t}`);matches++;
      if(!js){variants.push({u,f});continue;}
      maxOffset=Math.max(maxOffset,js.root.distanceTo(point(cs.fr)),js.eye.distanceTo(point(cs.fe)));
      const view={u:{r:add(u.r,v(cs.ur)),e:add(u.e,v(cs.ue)),edge:cs.edge},
                  f:{r:add(f.r,flip(js.root)),e:add(f.e,flip(js.eye)),edge:edge(js.root,js.eye)}};
      assert.ok(view.u.e.length()>=992.5 && view.f.e.length()>=992.5,'eye below clearance');
      variants.push(view);
    }
    series.push({t,frame,host:v(row.host),p:v(s.p),variants});
  }
  assert.equal(index,rows.length);
  return series;
}

const summary=[],trace=['client,time_ms,frame,stock_step_m,visible_step_m,stock_eye_step_m,visible_eye_step_m,stock_host_error_m,visible_host_error_m,stock_edge,visible_edge'];
function evaluate(trial,hz,held,clean,client,j,ms) {
  const name=client==='u'?'unity':'flight';
  const at=held.findIndex(a=>a.t===21000), origin=held[at-1].variants[0][client].r;
  const d=held[at].p.clone().sub(origin), direction=d.clone().normalize();
  let half=-1,settle=0,eyeSettle=0,release=0,peak=0,peakEye=0,out=0,worstEdge=0,hostPeak=0,behind=0,added=0;
  const distance=(a,b)=>a.distanceTo(b);
  for(let i=at;i<held.length;i++) {
    const row=held[i], a=row.variants[j][client], b=held[i-1].variants[j][client];
    const base=row.variants[0][client], prior=held[i-1].variants[0][client], ref=clean[i].variants[0][client];
    assert.equal(row.t,clean[i].t);assert.deepEqual(row.host,clean[i].host);
    const t=(row.t-21000)/3, step=distance(a.r,b.r), eye=distance(a.e,b.e);
    if(i===at) release=step;
    peak=Math.max(peak,step); peakEye=Math.max(peakEye,eye);worstEdge=Math.max(worstEdge,a.edge);
    if(a.edge>1) out++;
    if(half<0 && a.r.clone().sub(origin).dot(direction)>=d.length()/2) half=t;
    const error=distance(row.host,a.r);
    hostPeak=Math.max(hostPeak,error);
    behind=Math.max(behind,distance(a.r,base.r));
    added+= (error-distance(row.host,base.r))/hz;
    if(distance(a.r,ref.r)>.1) settle=t+1000/hz;
    if(distance(a.e,ref.e)>.1) eyeSettle=t+1000/hz;
    if(hz===60 && trial.seed===34 && trial.rtt===300 && ms===200) {
      trace.push([name,row.t/3,row.frame,distance(base.r,prior.r),step,distance(base.e,prior.e),eye,
        distance(row.host,base.r),error,base.edge,a.edge].map(x=>typeof x==='number'?round(x):x).join(','));
    }
  }
  assert.ok(half>=0 && settle<480 && eyeSettle<480,'no settle by end of uninterrupted deck window');
  if(!ms && hz===60) {
    const legacy=archived.get(`${trial.rtt}/${trial.seed}`)[name];
    assert.ok(Math.abs(legacy.releaseStepM-release)<.003,`${name} baseline ${legacy.releaseStepM} vs ${release}`);
    assert.ok(Math.abs(legacy.settlesMs-settle)<.01,`${name} settle ${legacy.settlesMs} vs ${settle}`);
    releaseMatches++;
  }
  if(ms===200) {
    const originalEye=Math.max(...held.slice(at).map((row,n)=>distance(row.variants[0][client].e,held[at+n-1].variants[0][client].e)));
    assert.ok(peakEye<=originalEye,`${name} ${hz} Hz worse eye step ${peakEye} vs ${originalEye}`);
    assert.equal(out,0,'viewer centre outside frame');
    assert.ok(peak*hz<=570 && peakEye*hz<=570,'late step spike');
    if(hz===60) assert.ok(release<3 && peak<10 && peakEye<10,'large release/late jump');
  }
  const metrics={release,peak,peakEye,half,settle,eyeSettle,hostPeak,behind,added,worstEdge,out};
  summary.push({rtt:trial.rtt,seed:trial.seed,hz,client:name,ms,...Object.fromEntries(Object.entries(metrics).map(([k,val])=>[k,round(val)]))});
}
let clean;
const trials=read('matrix.jsonl').trim().split(/\r?\n/);
for(const line of trials) {
  const trial=JSON.parse(line);
  const results=trial.tracks.map(track=>replay(trial,track));
  if(!trial.held){clean={key:[trial.rtt,trial.seed],results};continue;}
  assert.deepEqual(clean.key,[trial.rtt,trial.seed]);
  trial.tracks.forEach(({hz},i)=>{
    for(const client of ['u','f']) [0,...trial.ramps].forEach((ms,j)=>evaluate(trial,hz,results[i],clean.results[i],client,j,ms));
  });
}
assert.equal(checks.pairs,quick?1:archived.size);assert.equal(releaseMatches,checks.pairs*2);
assert.ok(maxRoot<.003 && maxOffset<.003,`position / shift disagreement: ${maxRoot} / ${maxOffset}`);
Object.assign(checks,{matches,maxRoot,maxOffset,cleanSamples,releaseMatches});
console.log(`Flight: ${matches} shift comparisons, max error ${maxOffset.toFixed(5)} m. ${releaseMatches} archived releases + settle times.`);
const cols=Object.keys(summary[0]);
const csv=[cols.join(','),...summary.map(x=>cols.map(c=>x[c]).join(','))].join('\n')+'\n';
fs.writeFileSync(path.join(dir,'runs.csv'),csv);
fs.writeFileSync(path.join(dir,'release.csv'),trace.join('\n')+'\n');
fs.writeFileSync(path.join(dir,'checks.json'),JSON.stringify(checks,null,2)+'\n');
console.log(cols.join(','));
for(const x of summary.filter(x=>x.hz===60 && x.rtt===300 && x.seed===34)) console.log(cols.map(c=>x[c]).join(','));
