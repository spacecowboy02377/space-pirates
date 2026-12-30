// node Tests/Horizon/run.mjs [--proposal]. No MSBuild, restore, build server, host or device.
import {execFileSync} from 'node:child_process';
import {mkdirSync,mkdtempSync,readFileSync,readdirSync,writeFileSync,rmSync} from 'node:fs';
import {basename,join,resolve} from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';

const root=fileURLToPath(new URL('../../',import.meta.url)), out=join(root,'Evidence/Horizon');
const trial=process.argv.includes('--proposal');
const src='Unity/Assets/Scripts/',client=src+'Client/',web='Playtest/src/';
const read=p=>readFileSync(join(root,p),'utf8').replace(/^\uFEFF/,'').replaceAll('\r\n','\n');
const list=dir=>readdirSync(join(root,dir)).filter(n=>n.endsWith('.cs')&&n!=='Direct.cs').sort().map(n=>dir+n);
const cs=[...list(src+'Simulation/'),...list(src+'Session/'),client+'CanvasHud.cs',client+'TacticalDisplay.cs',client+'Placards.cs',client+'GlobePose.cs',client+'OrbitalStage.cs',
          'Tests/NativeLayout/Surface.cs','Tests/NativeLayout/Lens.cs','Tests/Horizon/Probe.cs'];
const files=[...cs,client+'Flight.cs','Tests/Parallax/sink.mjs','Tests/Horizon/verify.mjs','Tests/Horizon/run.mjs',...['flight','hud','assets','stage','globe-pose','ships','orrery','lodes','placards','wreckage'].map(n=>web+n+'.js')];
const digest=()=>createHash('sha256').update(files.map(p=>p+'\0'+read(p)).join('\0')).digest('hex');
const compat=process.argv.includes('--compat')?await import('./compat.mjs'):null;
if(compat)files.push(...compat.inputs);
const before=digest();
const payload=Object.fromEntries(files.map(p=>[p,read(p)]));
if(trial){const {apply}=await import('./proposal.mjs');apply(payload);if(compat)apply(payload,'parallax');}
function bindings(){
 const native=Object.fromEntries([...payload[client+'Flight.cs'].matchAll(/\(KeyCode\.(\w+),"([^"]+)"\)/g)].map(m=>[m[1],m[2]]));
 const flight=Object.fromEntries([...payload[web+'flight.js'].match(/const bindings=\{([^}]+)\}/)[1].matchAll(/(\w+):'([^']+)'/g)].map(m=>[m[1],m[2]]));
 const keys={};
 for(const key of '1 4 5 T F Z X P N M O G Tab Enter Space'.split(' ')){
  const n=native[/^\d$/.test(key)?'Alpha'+key:key==='Enter'?'Return':key];
  const w=flight[/^\d$/.test(key)?'Digit'+key:key.length===1?'Key'+key:key];
  assert.ok(n&&n===w,`key maps disagree on ${key}`);keys[key]=n;
 }
 return keys;
}
mkdirSync(out,{recursive:true});const tmp=mkdtempSync(join(out,'probe-'));
const env={...process.env,TMP:tmp,TEMP:tmp,TMPDIR:tmp,DOTNET_CLI_HOME:tmp,DOTNET_EnableDiagnostics:'0',DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'true',DOTNET_CLI_USE_MSBUILD_SERVER:'0',DOTNET_PROCESSOR_COUNT:'2'};
function dotnet(...args){
 try{return execFileSync('dotnet',args,{cwd:tmp,env,stdio:'pipe',encoding:'utf8',maxBuffer:64*1024*1024});}
 catch(e){throw Error((e.stderr+'\n'+e.stdout).trim().slice(0,1800));}
}
function build(){
 const sdk=dotnet('--list-sdks').split(/\r?\n/).filter(s=>s.startsWith('8.')).at(-1)?.match(/^(\S+) \[(.+)\]/);
 assert.ok(sdk,'local .NET 8 SDK required');const packs=resolve(sdk[2],'../packs/Microsoft.NETCore.App.Ref');
 const refs=join(packs,readdirSync(packs).filter(n=>n.startsWith('8.')).sort((a,b)=>a.localeCompare(b,'en',{numeric:true})).at(-1),'ref/net8.0');
 const put=(p,text)=>writeFileSync(join(tmp,p),text);
 for(const p of cs){
  // This recorder also offers an optional click-audit key; here we only repaint.
  let s=(p.endsWith('/Surface.cs')?'#pragma warning disable 0649\n':'')+payload[p];
  if(p.endsWith('/Lens.cs')){
   if(!s.includes('wasInTray'))s=s.replace('bool dragging,','bool wasInTray,dragging,');
   if(!s.includes(' aspect'))s=s.replace('public sealed class Camera {','public sealed class Camera { public float aspect=>Screen.width/(float)Screen.height;');
  }
  if(p===client+'OrbitalStage.cs')s=`using UnityEngine; using static Solar.StageKit; using static UnityEngine.Mathf;\nnamespace Solar {public sealed partial class OrbitalStage {\n${s.match(/^        (?:static void DuelFrame|void FrameCamera)\([\s\S]*?^        }/gm).join('\n')}\n}}`;
  if(p===client+'GlobePose.cs')s=s.replace(/static Quaternion Axis[\s\S]*?(?=const float EyeRadius=)/,'');
  put(basename(p),s);
 }
 put('keys.json',JSON.stringify(bindings()));
 put('Probe.runtimeconfig.json',JSON.stringify({runtimeOptions:{tfm:'net8.0',framework:{name:'Microsoft.NETCore.App',version:'8.0.0'}}}));
 dotnet(join(sdk[2],sdk[1],'Roslyn/bincore/csc.dll'),'-noconfig','-nologo','-nostdlib+','-langversion:9','-optimize-','-warnaserror+','-out:Probe.dll',
  ...readdirSync(refs).filter(p=>p.endsWith('.dll')).map(p=>'-r:'+join(refs,p)),...cs.map(p=>basename(p)),...(compat?compat.link(payload,client,put):[]));
 if(compat)return;
 return dotnet('Probe.dll').trim().split(/\r?\n/).map(line=>JSON.parse(line));
}
async function ocean(){
 if(!trial)return (await import('../../Playtest/src/stage.js')).Ocean;
 // Only relocate imports, retaining the same Three instance and untouched game modules.
 const module=payload[web+'stage.js'].replace(/from '([^']+)'/g,(_,id)=>`from '${pathToFileURL(join(root,id==='three'?'Playtest/node_modules/three/build/three.module.js':web+id)).href}'`);
 const path=join(tmp,'stage.mjs');writeFileSync(path,module);return (await import(pathToFileURL(path))).Ocean;
}
try{
 const packets=build(),Ocean=await ocean();
 const mode=trial?'proposal':'source';
 if(compat){
  const r=await compat.evaluate(payload,tmp,trial,dotnet);
  assert.equal(before,digest(),'inputs changed during regression replay');
  console.log(`${mode}: ${r.frames} Parallax frames, ${r.checks} checks, ${r.failures.length} failed contracts`,r.failures,r.messages);
  if(r.failures.length)process.exitCode=1;
  if(trial)writeFileSync(join(out,'compat.json'),JSON.stringify({inputSha256:before,...r},null,2)+'\n');
 }else{
 const sim=packets.pop();const {verify}=await import('./verify.mjs');
 const result=verify(Ocean,sim,packets);
 assert.equal(before,digest(),'inputs changed during probe; rerun');
 const report={mode,inputSha256:before,...(trial?{patchSha256:createHash('sha256').update(read('Evidence/Horizon/occlusion.patch')).digest('hex')}:{}),sim,...result};
 writeFileSync(join(out,report.mode+'.json'),JSON.stringify(report,null,2)+'\n');
 console.log(`${report.mode}: ${sim.checks} rules/fixture checks, ${packets.length} paired views, ${result.checks} HUD/geometry checks, ${result.failed} failures`);
 for(const f of result.failures)console.log(`${f.key}: ${f.count} — ${JSON.stringify(f.example)}`);
 if(result.failed)process.exitCode=1;
 }
}finally{rmSync(tmp,{recursive:true,force:true,maxRetries:3});}
