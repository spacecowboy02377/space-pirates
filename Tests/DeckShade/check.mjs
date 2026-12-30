import {readFileSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {evidence,sha} from './lab.mjs';
import {summary} from './bench.mjs';

const name=process.argv[2]||'review';assert(/^[a-zA-Z0-9_-]+$/.test(name));
const get=file=>readFileSync(join(evidence,name,file));
const report=JSON.parse(get('result.json')),{views,timings}=report;
const errors=[];
function need(ok,why){if(!ok)errors.push(why);}
const expected={cabin:0,boards:0,port:5,deck:2,battle:1};
for(const [id,room] of Object.entries(expected)){
  const v=views[id],m=v.all,tag=(ok,why)=>need(ok,`${id}: ${why}`);
  tag(v.room===room&&v.crew>0&&v.haloNonZero>0,'view or bloom absent');
  tag(v.draws[0]===v.draws[1]&&v.triangles[0]===v.triangles[1]&&v.triangles[0]>1e5,'work mismatch');
  tag(v.hold===1&&v.shutter>0,'temporal path inactive');
  tag(v.mismatch.scope===0&&v.scopeAA===0&&v.scopeBB===0&&v.scopeAB===0,'scope repaint mismatch');
  tag(!v.mismatch.halo&&!v.mismatch.flow&&v.mismatch.hdr<=4,'upstream buffers diverged');
  tag(m.sky>1000&&m.bright>1000&&!m.skyChanged&&!m.farChanged&&!m.brightChanged,'sky, background or highlight changed');
  tag(m.meanDrop<.50&&m.maxDN<=24&&m.lumaRise<.5,'excessive change');
  if(id==='boards')tag(v.seam?.n>5000&&v.seam.over4<v.seam.n*.005,'stippling on bare boards');
  if(id==='battle')tag(v.fleet===12&&v.shots>0&&v.scopeNonZero>0&&m.changed===0,'battle control changed');
  else{
    const {tight,sole,control,fittings}=v.stats;
    tag(tight.n>100&&sole.n>=tight.n&&tight.changed>0,'no visible deck at boot');
    const floor={cabin:2,boards:2,deck:1,port:.8}[id];
    tag(tight.before-tight.after>=floor,'weak boot contact');
    tag(v.jitterP95<2.6,'unsteady local shadow');
    if(id!=='cabin')tag(control.before-control.after<.25,'contact extends onto clear deck');
    if(id==='cabin'||id==='deck')tag(fittings.n>500&&fittings.p95>2,'no fitting contact');
    if(id==='cabin')tag(v.scopeNonZero>0,'no actual crew name labels');
  }
  for(const [filename,hash] of Object.entries(v.images))tag(sha(get(filename))===hash,'PNG changed: '+filename);
  if(id==='boards'||process.argv.includes('--visual-only'))continue;
  const raw=JSON.parse(get(id+'-timing.json'));
  for(const kind of ['control','frame','resolve']){
    const {pairs}=raw[kind];
    tag(pairs.length===16&&pairs.filter(p=>p.order==='AB').length===8,'unpaired timing');
    tag(pairs.every(p=>p.A.calls===p.B.calls&&p.A.triangles===p.B.triangles&&p.A.ns>0&&p.B.ns>0),'bad GPU samples');
    assert.deepEqual(summary(raw[kind]),timings[id][kind]);
  }
  tag(timings[id].resolve.diff.p50<.10,'median paired resolve tax above 0.10 ms');
}
need(report.walk?.length===6&&report.walk.at(-1).metres>.9&&report.walk.every(v=>v.changed&&!v.farChanged&&!v.haloDiff&&v.shutter>0&&v.hold===1),'walking cabin');
if(!process.argv.includes('--visual-only')){
  const {motion,lean,recovery}=report.guards;
  need(motion.blurChannels>0&&motion.maxError<1e-7&&motion.stall===0,'shutter check');
  assert.deepEqual(lean.before,lean.after);need(lean.ab.all<200&&!lean.ab.centre&&lean.after.direct===1&&!lean.after.targets&&!lean.after.passes,'Lean changed');
  need(recovery.loss.trusted&&recovery.restored.trusted&&recovery.probe&&recovery.history&&!recovery.gl&&recovery.changed>100,'recovery failed');
}
assert.deepEqual(errors,[]);console.log('PASS matched views, contact, low jitter, unchanged sky, highlights, scope and halo'+(process.argv.includes('--visual-only')?'':' / GPU samples, Lean, shutter and context restore'));
