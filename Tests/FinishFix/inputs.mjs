import {spawnSync} from 'node:child_process';
import assert from 'node:assert/strict';
import {copyFileSync,mkdtempSync,mkdirSync,readFileSync,readdirSync,rmSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {root,local,sha} from '../FleetPerf/site.mjs';
import {readTape} from '../FleetPerf/tape.mjs';

export const here=join(root,'Tests/FinishFix'),out=join(root,'Evidence/FinishFix');
export const stage=local(root,'Evidence/Builds/Stage-M');
export const manifest=JSON.parse(readFileSync(join(stage,'flight-build.json')));
const hash=p=>sha(readFileSync(p));
const battle=local(root,'Evidence/FleetPerf/I-match-fleet/replay.tsv.gz');
export const provenance={manifest:hash(join(stage,'flight-build.json')),dll:hash(join(stage,'SolarCutthroats.dll')),battle:hash(battle),views:hash(join(here,'Views.cs'))};
assert.equal(provenance.manifest,'a03d3bd92f2e72ae43d5562e3901ffb70bf5cc94b1fab4b460e8665053e1bbaa');
assert.equal(provenance.dll,'fe64853e037956213618bc07c6583d236e9dd8b47ca3632cc555efab19804346');
assert.equal(provenance.battle,'97f59fac64f1d2a500cc4c14b1ca61ead2455c725b71dbfb1644e624818e3fcd');

// No restore, host, app build or writes to the stage. Compile only a test driver against a private DLL copy.
function stageViews(tmp){
 const sdk='C:/Program Files/dotnet',ref=join(sdk,'packs/Microsoft.NETCore.App.Ref/8.0.15/ref/net8.0');
 const env={...process.env,TMP:tmp,TEMP:tmp,TMPDIR:tmp,DOTNET_CLI_HOME:tmp,DOTNET_NOLOGO:'1',DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1'};
 function run(...args){
  const p=spawnSync('dotnet',args,{cwd:tmp,env,windowsHide:true,encoding:'utf8',maxBuffer:8*1024*1024});
  assert.equal(p.status,0,p.error?.message??(p.stderr+p.stdout).slice(0,2048));return p.stdout;
 }
 copyFileSync(join(stage,'SolarCutthroats.dll'),join(tmp,'SolarCutthroats.dll'));
 run(join(sdk,'sdk/8.0.408/Roslyn/bincore/csc.dll'),'-nologo','-noconfig','-nostdlib+','-out:Views.dll','-target:exe',
     ...readdirSync(ref).filter(n=>n.endsWith('.dll')).map(n=>'-r:'+join(ref,n)),'-r:SolarCutthroats.dll',join(here,'Views.cs'));
 return run('exec','--runtimeconfig',join(stage,'SolarCutthroats.runtimeconfig.json'),'Views.dll');
}
export function packets(){
 mkdirSync(out,{recursive:true});const tmp=mkdtempSync(join(out,'.driver-'));
 let raw;
 try{raw=stageViews(tmp);}finally{rmSync(tmp,{recursive:true,force:true,maxRetries:3});}
 const packets={};
 for(const row of raw.trim().split(/\r?\n/)){
  const [name,key,text]=row.split('\t');assert(JSON.parse(text).world,name);
  packets[name]={key,text};
 }
 const {packed}=readTape(battle);
 for(const tick of [29,30]){
  const text=packed.find(s=>JSON.parse(s).world.frame===tick);
  const world=JSON.parse(text).world;
  assert.equal(world.ships.length,12);assert.equal(world.holes.find(b=>b.id===117).worker,tick===29?0:-1);
  packets['tick-'+tick]={key:'',text};
 }
 return packets;
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
 const data=packets();console.log(provenance,sha(JSON.stringify(data)));
 for(const [name,{text,key}] of Object.entries(data)){
  const {id,world,ui}=JSON.parse(text);const h=world.people.find(p=>p.id===id);
  console.log(name,key,world.frame,ui.roomName,h.x,h.z,ui.heading,ui.items.length,world.holes.map(b=>[b.id,b.worker,b.done]));
 }
}
