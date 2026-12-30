// Own both endpoints. Never join a running game or invoke Direct's wildcard listener.
import assert from 'node:assert/strict';
import {spawn,spawnSync} from 'node:child_process';
import {createHash,randomUUID} from 'node:crypto';
import {once} from 'node:events';
import {copyFileSync,existsSync,mkdirSync,mkdtempSync,readFileSync,readdirSync,realpathSync,rmSync,rmdirSync,writeFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {basename,dirname,join,resolve} from 'node:path';
import {createInterface} from 'node:readline';
import {fileURLToPath} from 'node:url';
import {parseArgs} from 'node:util';
import {root} from './verify.mjs';

const here=fileURLToPath(new URL('.',import.meta.url));
export const address='127.0.0.1', port=39519, matchPort=39520, origin=`http://${address}:${port}`;
export const hash=data=>createHash('sha256').update(data).digest('hex');
export function candidate(args) {
  const {values}=parseArgs({args,options:{exe:{type:'string'},stage:{type:'string'},release:{type:'string'}}});
  assert(Object.keys(values).length<=1,'Choose just one of --stage Q, --release <folder> or --exe <path>');
  const tag=values.stage??'Q';
  assert.match(tag,/^[A-Za-z0-9_-]+$/);
  const dir=values.release??join(here,'../../Evidence/Builds','Stage-'+tag);
  const exe=resolve(values.exe??join(dir,'SolarCutthroats.exe'));
  assert(!/^[\\/]{2}/.test(exe) && basename(exe)==='SolarCutthroats.exe','Expected a local Flight release executable');
  return realpathSync(exe);
}
function hashes(exe) {
  const files=['SolarCutthroats.exe','SolarCutthroats.dll','SolarCutthroats.runtimeconfig.json',
    'SolarCutthroats.deps.json','Flight/index.html','Flight/style.css','Flight/flight.js'];
  return Object.fromEntries(files.map(name=>[name,hash(readFileSync(join(dirname(exe),name)))]));
}
async function free(n) {
  const s=createServer().listen({host:address,port:n,exclusive:true});
  await once(s,'listening');
  await new Promise(done=>s.close(done));
  return n;
}
async function bounded(task,reason,timeout=15000) {
  let timer;
  try {return await Promise.race([task,new Promise((_,reject)=>{timer=setTimeout(()=>reject(Error(reason)),timeout);})]);}
  finally {clearTimeout(timer);}
}
function buildObserver(tmp,run,folder) {
  const env={...process.env,DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_NOLOGO:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1',
    DOTNET_GENERATE_ASPNET_CERTIFICATE:'false',MSBuildEnableWorkloadResolver:'false',MSBUILDDISABLENODEREUSE:'1'};
  for (const key of ['DOTNET_CLI_HOME','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH','NUGET_SCRATCH','APPDATA','LOCALAPPDATA']) {
    env[key]=join(tmp,key);mkdirSync(env[key]);
  }
  for (const f of ['Match.cs','Insurrection.csproj','global.json']) copyFileSync(join(here,f),join(tmp,f));
  copyFileSync(join(dirname(run.exe),'SolarCutthroats.dll'),join(tmp,'SolarCutthroats.dll'));
  const bin=join(tmp,'bin');
  const build=spawnSync('dotnet',['build','Insurrection.csproj','-c','Release','--disable-build-servers','-nr:false','-m:1','-o',bin],
    {cwd:tmp,env,windowsHide:true,encoding:'utf8',timeout:60000});
  const log=(build.error?.message??'')+build.stdout+build.stderr;
  writeFileSync(join(folder,'fixture.txt'),log);
  assert.equal(build.status,0,log);
  run.authorityHash=hash(readFileSync(join(bin,'SolarCutthroats.dll')));
  assert.equal(run.authorityHash,run.build['SolarCutthroats.dll']);
  return join(bin,'Insurrection.dll');
}

export function privateMatch(exe) {
  const build=hashes(exe);
  mkdirSync(root,{recursive:true});
  const stamp=new Date().toISOString();
  const dir=mkdtempSync(join(root,`run-${stamp.replace(/[:.]/g,'-')}-`));
  const tmp=join(dir,'private'), folder=join(dir,'proof'), saves=join(dir,'saves');
  for (const d of [tmp,folder,saves]) mkdirSync(d);
  process.env.TMPDIR=process.env.TMP=process.env.TEMP=tmp;
  const code=randomUUID(), clean=text=>String(text).replaceAll(code,'[private]');
  const run={format:2,started:stamp,exe,origin,matchPort,saves,build,viewport:{width:1366,height:850},
    inputs:[],players:{},frames:{},hits:[],orders:[],children:[],errors:[],closed:false,result:'FAIL'};
  const flush=()=>writeFileSync(join(folder,'match.json'),clean(JSON.stringify(run,null,2))+'\n');
  const children=[];
  let match;
  const live=p=>p.pid && p.exitCode===null && p.signalCode===null;
  function stop() {for (const {p} of children) if (live(p)) p.kill();}
  process.once('exit',stop);
  function start(file,args) {
    const p=spawn(file,args,{cwd:tmp,windowsHide:true,stdio:['pipe','pipe','pipe']});
    const meta={file,args,pid:p.pid};run.children.push(meta);
    const error=e=>run.errors.push(clean(e).slice(0,1200));
    const end=new Promise(done=>p.once('close',(status,signal)=>{Object.assign(meta,{status,signal});done();}));
    p.on('error',error);p.stderr.on('data',error);p.stdin.on('error',error);
    const lines=createInterface({input:p.stdout})[Symbol.asyncIterator]();
    const child={p,end,async next(){
      const line=await bounded(lines.next(),`No response from ${file}`,30000);
      assert(!line.done,`Child exited: ${file}: ${run.errors.join('; ')}`);
      return line.value;
    }};
    children.push(child);return child;
  }
  async function state() {
    assert(live(match.p),'Match stopped');
    match.p.stdin.write('state\n');
    const {orders,...server}=JSON.parse(await match.next());
    run.orders.push(...orders);
    return {...server,orderCount:run.orders.length};
  }
  async function open() {
    await Promise.all([free(port),free(matchPort)]);
    const observer=buildObserver(tmp,run,folder);
    match=start('dotnet',[observer]);
    match.p.stdin.write(code+'\n');
    run.initial=JSON.parse(await match.next());
    assert.equal(run.initial.endpoint,`${address}:${matchPort}`);
    assert.deepEqual(readdirSync(saves),[]);
    const deck=start(exe,['--no-browser','--port',String(port),'--saves',saves]);
    run.banner=await deck.next();
    assert.equal(run.banner,`SOLAR CUTTHROATS   /   ${origin}`,'Not our Flight child; refusing to navigate');
    flush();
  }
  async function close() {
    try {
      if (match && live(match.p)) {
        match.p.stdin.end('quit\n');
        await bounded(match.end,'Match did not shut down',4000);
      }
    } finally {
      stop();await Promise.all(children.map(c=>c.end));process.off('exit',stop);
      run.saveFiles=readdirSync(saves);
      if (!run.saveFiles.length) rmdirSync(saves);
      rmSync(tmp,{recursive:true,force:true,maxRetries:6});
      run.released=await Promise.all([free(port),free(matchPort)]);
      assert.deepEqual(hashes(exe),build,'Candidate changed while testing');
      run.closed=run.children.length===2 && run.children[0].status===0 && !existsSync(tmp) && !existsSync(saves);
    }
  }
  return {run,code,folder,open,close,clean,state,flush};
}
