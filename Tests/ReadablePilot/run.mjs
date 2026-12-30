// Run from the project root with node Tests/ReadablePilot/run.mjs. No restore, rebuild, or host.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {spawnSync} from 'node:child_process';
import {existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync} from 'node:fs';
import {dirname, join, resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {audit} from './hud.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here,'../..');
const out = join(root,'Evidence/ReadablePilot');
mkdirSync(out,{recursive:true});
const temp = mkdtempSync(join(out,'temp-'));
const stage = resolve(root,process.env.READABLE_STAGE || 'Evidence/Builds/Stage-P');
const sdk = join(process.env.ProgramFiles,'dotnet','sdk');
const fsi = readdirSync(sdk).filter(d=>/^8\.0\.\d+$/.test(d)).sort((a,b)=>a.localeCompare(b,'en',{numeric:true})).at(-1);
assert(fsi,'Installed .NET 8 SDK with F# Interactive required');
const assembly = join(stage,'SolarCutthroats.dll');
const hash = data=>createHash('sha256').update(data).digest('hex');
// Codec.Print exposes both the properties and F# anonymous-record backing fields.
const lines = file=>readFileSync(join(temp,file),'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line,(k,v)=>k.endsWith('@')?undefined:v));
const save = (file, data)=>writeFileSync(join(out,file),JSON.stringify(data,null,2)+'\n');
function inputs() {
  const pdb=readFileSync(join(stage,'SolarCutthroats.pdb'));
  const checksumsAbsent=[];
  for(const area of ['Session','Simulation']) {
    const dir=join(root,'Unity/Assets/Scripts',area);
    for(const file of readdirSync(dir).filter(f=>f.endsWith('.cs'))) {
      if(!pdb.includes(Buffer.from(hash(readFileSync(join(dir,file))),'hex')))checksumsAbsent.push(file);
    }
  }
  const files=['hud.js','index.html','style.css'].map(f=>join(root,'Playtest/src',f));
  files.push(assembly,join(stage,'SolarCutthroats.pdb'),...['barlow-condensed','cinzel','ibm-plex-mono'].map(f=>join(stage,'Flight/fonts',f+'.woff2')));
  return {checksumsAbsent,sha256:Object.fromEntries(files.map(f=>[f.slice(root.length+1).replaceAll('\\','/'),hash(readFileSync(f))]))};
}
try {
  // Node, FSI and Chromium scratch all live under this fixture's evidence directory.
  Object.assign(process.env,{TMP:temp,TEMP:temp,TMPDIR:temp,DOTNET_CLI_HOME:temp,DOTNET_NOLOGO:'1',
    DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1',DOTNET_EnableDiagnostics:'0',
    DOTNET_GENERATE_ASPNET_CERTIFICATE:'false',DOTNET_PROCESSOR_COUNT:'2'});
  assert(existsSync(assembly),'No staged presenter at '+assembly);
  const source=inputs();
  const run = spawnSync('dotnet',[join(sdk,fsi,'FSharp/fsi.dll'),'--nologo','--quiet','--gui-',
    '--readline-','--utf8output','--reference:'+assembly,'--exec',join(here,'replay.fsx')],
    {cwd:temp,encoding:'utf8',timeout:60000,windowsHide:true});
  if(run.error)throw run.error;
  if(run.stdout)process.stdout.write(run.stdout);
  if(run.stderr)process.stderr.write(run.stderr);
  assert.equal(run.status,0,'Presenter fixture failed');
  const frames=lines('frames.jsonl'),races=lines('races.jsonl'),[checks]=lines('checks.json');
  const raw=races.filter(r=>!r.trial),guard=races.filter(r=>r.trial);
  assert.equal(raw.length,8);assert.equal(guard.length,8);
  assert(guard.every(r=>r.applied===0 && r.fresh===r.lockAfter));
  const misroutes=raw.filter(r=>r.applied!==0);
  const hud=await audit({root,stage,out,frames,races});
  const clicks=hud.pointers.filter(p=>p.mode==='actual' && p.clicks.length);
  const witnesses=frames.map(({name,ui,world})=>({name,ship:ui.ship,locked:ui.locked,target:ui.target,details:ui.details,
    panel:ui.heading,visible:ui.items,ships:world.ships.map(({id,design,name,order,nav})=>({id,design,name,order,nav}))}));
  assert.equal(new Set(witnesses.map(w=>w.name)).size,witnesses.length);
  assert.equal(witnesses.filter(w=>w.name.startsWith('price-')).length,checks.quotes);
  assert.equal(witnesses.filter(w=>w.name.startsWith('split-')).length,checks.forecasts);
  assert.deepEqual(inputs(),source,'Inputs changed during probe');
  save('readout.json',witnesses);
  save('report.json',{source,checks,races,hud});
  console.log(`HUD: ${hud.views} views; ${hud.totals.rows} rows; ${hud.totals.tags} ID ranges; ${hud.failures.length} failing views`);
  console.log(`Stale: ${misroutes.length}/${raw.length} wrong targets; ${clicks.length} cross-target pointer clicks; trial stopped ${guard.length}/${guard.length}, fresh retries passed`);
  if(source.checksumsAbsent.length)console.log('Staged PDB does not include current SHA-256 for:',source.checksumsAbsent.join(', '));
  if(hud.failures.length)console.log(hud.failures.slice(0,3));
  const comparison=process.argv.includes('--compare');
  if(comparison){
    assert(raw.every(r=>r.applied===r.lockAfter && r.applied!==r.requested),'Expected every unguarded race to retarget on the baseline');
    assert.equal(clicks.length,4,'Expected a stale pointer click for each baseline case');
    for(const p of clicks){
      assert(p.repaint.same && p.prepare.caption!==p.repaint.caption,'Unchanged destination or button replaced');
      assert.deepEqual(p.clicks,[p.prepare.first]);
    }
  }
  if(hud.failures.length || !comparison && (misroutes.length || clicks.length))process.exitCode=1;
} finally { rmSync(temp,{recursive:true,force:true,maxRetries:5}); }
