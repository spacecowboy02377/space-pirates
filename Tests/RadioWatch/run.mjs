// Offline acceptance. Never print or save the synthetic voice/snapshot pipe.
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';

const cwd=fileURLToPath(new URL('.',import.meta.url));
const env={...process.env,DOTNET_CLI_HOME:join(cwd,'obj','home'),DOTNET_CLI_TELEMETRY_OPTOUT:'1',
 DOTNET_NOLOGO:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1',DOTNET_GENERATE_ASPNET_CERTIFICATE:'false'};
const output=[];
function report(line){output.push(line);console.log(line);}
function run(command,args,input,pipe=false){
 const result=spawnSync(command,args,{cwd,env,input,encoding:'utf8',windowsHide:true,timeout:60000,maxBuffer:8*1024*1024});
 if(!pipe&&result.stdout?.trim())report(result.stdout.trim().replace(/\r/g,''));
 if(result.status!==0){
  process.exitCode=1;
  const error=result.error?.message||result.stderr?.trim();
  if(error)report(`FAIL ${args[0]}: ${error.slice(0,900)}`);
  return null;
 }
 return result.stdout;
}
const dll='bin/Release/net8.0/RadioWatch.dll';
const policy=process.argv.includes('--allow-open')?[]:['--strict'];
const sdk=run('dotnet',['--version'],undefined,true);
report(`RadioWatch | ${new Date().toISOString()} | Node ${process.version} | .NET SDK ${sdk?.trim()}`);
report('Synthetic in-memory devices and transport; no Unity player, live browser, audio device, network listener or saves.');
const build=run('dotnet',['build','RadioWatch.csproj','-c','Release','--disable-build-servers','-v:q']);
run(process.execPath,['worklet.mjs']);
if(build!==null){
 run('dotnet',[dll,...policy]);
 const bridge=run('dotnet',[dll,'--bridge'],undefined,true);
 if(bridge!==null)run(process.execPath,['--no-warnings','--experimental-vm-modules','web.mjs',...policy],bridge);
}
const findings=output.join('\n').split('\n').filter(s=>s.startsWith('OPEN '));
if(findings.length&&policy.length)process.exitCode=1;
report(process.exitCode?'NOT ACCEPTED':findings.length?'OPEN findings remain (diagnostic mode)':'ACCEPTED');
if(process.argv.includes('--evidence')){
 const dir=join(cwd,'..','..','Evidence','RadioWatch');
 mkdirSync(dir,{recursive:true});writeFileSync(join(dir,'results.txt'),output.join('\n')+'\n');
}
