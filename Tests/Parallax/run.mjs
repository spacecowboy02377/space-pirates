import { mkdirSync, readdirSync, readFileSync, writeFileSync, rmSync, mkdtempSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { resolve, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { createHash } from 'node:crypto';
import { register } from 'node:module';
import { trial } from './candidate.mjs';

process.chdir(fileURLToPath(new URL('.',import.meta.url)));
const candidate=process.argv.includes('--candidate');
const evidence=resolve('../../Evidence/Parallax');
mkdirSync(evidence,{recursive:true});
const temp=mkdtempSync(join(evidence,'scratch-'));
const path=k=>join(temp,k).replaceAll('\\','/')+'/';
const env={...process.env,TMP:temp,TEMP:temp,TMPDIR:temp,DOTNET_CLI_HOME:temp,DOTNET_NOLOGO:'1',
  DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1',DOTNET_CLI_USE_MSBUILD_SERVER:'0',
  DOTNET_GENERATE_ASPNET_CERTIFICATE:'false',DOTNET_EnableDiagnostics:'0',
  NUGET_PACKAGES:path('nuget'),NUGET_HTTP_CACHE_PATH:path('nuget-http'),DOTNET_PROCESSOR_COUNT:'2'};
const read=name=>readFileSync('../../'+name,'utf8');
const radar='Unity/Assets/Scripts/Client/TacticalDisplay.cs',tag='Unity/Assets/Scripts/Client/CanvasHud.cs';
const files=(dir,re)=>readdirSync('../../'+dir).filter(n=>re.test(n)&&n!=='Direct.cs').sort().map(n=>dir+'/'+n);
const hash=()=>Object.fromEntries([radar,tag,'Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs',
 'Playtest/node_modules/three/build/three.module.js','Playtest/node_modules/three/build/three.core.js',
 ...files('Playtest/src',/\.js$/),...files('Unity/Assets/Scripts/Session',/\.cs$/),
 ...files('Unity/Assets/Scripts/Simulation',/\.cs$/),...files('Tests/Parallax',/\.(cs|csproj|json|mjs)$/)]
 .map(p=>[p,createHash('sha256').update(readFileSync('../../'+p)).digest('hex')]));
const hashes=hash();
// Link the full method bodies, never assert on source text. Replace only the platform drawing surface.
function method(path,name){
 const text=read(path).replaceAll('\r\n','\n'),start=text.indexOf(`        void ${name}(`),end=text.indexOf('\n        }',start);
 if(start<0||end<0)throw Error(`Cannot link ${path} ${name}`);
 const body=text.slice(start,end+10);
 return candidate?trial(name,body):body;
}
function dotnet(args){
 try{return execFileSync('dotnet',args,{env,encoding:'utf8',maxBuffer:32*1024*1024,stdio:'pipe'});}
 catch(e){console.error((e.stdout+'\n'+e.stderr).slice(0,1800));throw Error(`dotnet failed (${e.status})`);}
}
try {
 mkdirSync(path('obj')); mkdirSync(path('feed'));
 writeFileSync(join(temp,'obj','NativeHud.g.cs'),`using Solar; using Vector3=Solar.V; using static System.MathF;\npartial class NativeHud {\n${method(radar,'Radar')}\n${method(tag,'Tag')}\n}\n`);
 dotnet(['build','Parallax.csproj','-c','Release','--nologo','--disable-build-servers','-m:1','-v:q',
  '-p:RestoreSources='+path('feed'),'-p:BaseIntermediateOutputPath='+path('obj'),'-p:BaseOutputPath='+path('bin')]);
 const packets=dotnet([join(temp,'bin','Release','net8.0','Parallax.dll')]).trim().split(/\r?\n/).map(line=>JSON.parse(line));
 if(JSON.stringify(hash())!==JSON.stringify(hashes))throw Error('HUD source changed during build; run again.');
 if(candidate)register('./candidate.mjs',import.meta.url);
 const {verify}=await import('./verify.mjs');
 const result=await verify(packets);
 if(JSON.stringify(hash())!==JSON.stringify(hashes))throw Error('HUD source changed during replay; run again.');
 writeFileSync(join(evidence,candidate?'candidate.json':'results.json'),JSON.stringify({candidate,...result,hashes},null,2)+'\n');
 console.log(`${packets.length} simulation samples, ${result.checks} checks, ${result.failures.length} failed contracts`);
 for(const f of result.failures) console.log(`${f.contract} (${f.count}): ${JSON.stringify(f.example).slice(0,230)}`);
 if(result.failures.length)process.exitCode=1;
} finally {rmSync(temp,{recursive:true,force:true,maxRetries:3});}
