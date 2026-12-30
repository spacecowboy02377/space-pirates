// Reuse the Flight side of the existing projectile probes; never modify their recorded data.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {copyFileSync,mkdirSync,mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
import {dirname,join} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/LeanScene/integrated');
const trial=process.argv.includes('--trial');
const source=trial?join(out,'trial/Playtest/src/ships.js'):join(root,'Playtest/src/ships.js');
const digest=file=>createHash('sha256').update(readFileSync(file)).digest('hex');
const work=mkdtempSync(join(out,'.mesh-'));
const result={trial,ships:digest(source)};
function node(args,overlay=trial){
 const hook=overlay?['--experimental-loader=./Tests/LeanScene/overlay.mjs']:[];
 return execFileSync(process.execPath,['--no-warnings',...hook,...args],{cwd:root,encoding:'utf8',maxBuffer:2**22,
  env:{...process.env,LEAN_VARIANT:'trial',LEAN_SHA:result.ships}});
}
try{
 const probes=join(root,'Evidence/Aftermath/SailTarget');
 const shots=JSON.parse(readFileSync(join(probes,'shots.json'))),expected=JSON.parse(readFileSync(join(probes,'integrated.json')));
 const key=r=>[r.design,r.name,r.trial].join(':'),rows=new Map(shots.map(s=>[key(s),s]));
 assert.equal(rows.size,57);assert.equal(expected.length,2*rows.size);
 const input=expected.map(r=>({...rows.get(key(r)),level:r.level,pair:r.pair}));
 const sheet=join(work,'probes.json');writeFileSync(sheet,JSON.stringify(input));
 const samples=JSON.parse(node(['Tests/SailTarget/flight.mjs',sheet]));
 assert.deepEqual(samples,expected.map(row=>row.flight),'live sail projection differs from recorded paired skin probe');
 assert(samples.every(s=>s.worst<0&&Math.max(s.error,s.drift,s.scanner)<2e-5));
 result.sail={shots:shots.length,placements:samples.length,curtains:new Set(input.map(r=>r.name)).size,
  maxDrift:Math.max(...samples.map(s=>s.drift)),maxError:Math.max(...samples.map(s=>s.error)),maxScanner:Math.max(...samples.map(s=>s.scanner)),
  inputs:digest(sheet),exactMatch:digest(join(probes,'integrated.json'))};
 console.log('SailTarget:',result.sail);
 const archive=join(root,'Evidence/FarTearsFinal/final');
 copyFileSync(join(archive,'hits.json'),join(work,'hits.json'));
 const files=['assets','canvas-wind','cloth-hit','crests','earthshine','firmament','globe-pose','heraldry','ships','wakes','wreckage'].map(f=>'Playtest/src/'+f+'.js');
 for(const file of [...files,'Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs']){
  const dest=join(work,'source',file);mkdirSync(dirname(dest),{recursive:true});
  copyFileSync(file==='Playtest/src/ships.js'?source:join(root,file),dest);
 }
 assert.equal(digest(join(work,'source/Playtest/src/ships.js')),result.ships);
 node(['Tests/FarTears/web.mjs',work,join(root,'Art/Shipyard/Web'),join(root,'Art/ShipLOD/Web')],false);
 const handoff=JSON.parse(readFileSync(join(work,'handoff.json')));
 result.far={...handoff,hits:Object.values(handoff.tested).reduce((sum,n)=>sum+n,0),matched:{}};
 assert.equal(result.far.hits,2978);assert.deepEqual(handoff.ranges,[290,291,226,225]);
 for(const file of ['hits.json','handoff.json',...['02','05','10','24'].flatMap(k=>[k+'-near-glb.json',k+'-far-glb.json'])]){
  const hash=digest(join(work,file));assert.equal(hash,digest(join(archive,file)),file+' changed');result.far.matched[file]=hash;
 }
 console.log('FarTears:',result.far.hits,'hits,',handoff.ranges,'m; exact archived cuts and mesh receipts.');
 assert.equal(digest(source),result.ships);
 const label=process.argv.find(s=>s.startsWith('--record='))?.slice(9);
 if(label){assert.match(label,/^[a-z0-9-]+$/i);writeFileSync(join(out,label+'.json'),JSON.stringify(result,null,2)+'\n',{flag:'wx'});}
}finally{rmSync(work,{recursive:true,force:true,maxRetries:2});}
