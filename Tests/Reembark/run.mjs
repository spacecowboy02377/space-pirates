import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join,resolve} from 'node:path';
import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {mkdirSync,readFileSync,writeFileSync,rmSync,existsSync} from 'node:fs';
import {gunzipSync} from 'node:zlib';
import {install} from './probe.mjs';
import {inspectAttributes} from './attributes.mjs';
import {census,delta} from './heap.mjs';

const here=fileURLToPath(new URL('.',import.meta.url)),root=resolve(here,'../..');
const load=createRequire(join(root,'Playtest/package.json')), {chromium}=load('playwright-core');
const [name,roundsArg='7',variant='stock',detail='']=process.argv.slice(2);
const profiles={},fx=detail==='--fx';assert(['','--heap','--fx'].includes(detail));
const integrated=['stage-q','source'].includes(variant);
assert(/^[a-zA-Z0-9_-]+$/.test(name??'')&&(['stock','proposal','lists-only'].includes(variant)||integrated&&fx),'Use: node Tests/Reembark/run.mjs NEW_LABEL [7] [stock|proposal|lists-only|stage-q|source] [--heap|--fx]');
const rounds=Number(roundsArg),warmup=2;
assert(Number.isInteger(rounds)&&rounds>=1&&rounds<=20);
const snapshots=new Set([warmup,Math.ceil(rounds/2),rounds,8,10,12,14,16,18]);
const area=join(root,'Evidence/Reembark'),out=join(area,name),tmp=join(out,'tmp');
const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
mkdirSync(area,{recursive:true});mkdirSync(out);mkdirSync(tmp);
for(const key of ['TMPDIR','TMP','TEMP'])process.env[key]=tmp;
const coldRun=process.argv[6]==='--cold',coldArgs=process.argv.slice(7),candidate=coldArgs.includes('--candidate');
const from=coldArgs.find(a=>a.startsWith('--from='))?.slice(7);
const refresh=process.argv[6]?.match(/^--refresh=([a-zA-Z0-9_-]+)$/)?.[1];
const spot=process.argv[6]==='--spot';
let target;
try{
  assert(!process.argv[6]||(coldRun||spot)&&integrated&&rounds===1||refresh&&variant==='source'&&rounds>=5,'Cold or spot tests use one integrated round; refresh requires a full source tape');
  assert(!coldArgs.length||coldRun&&variant==='source'&&coldArgs.length===Number(candidate)+Number(!!from),'Private source only: --cold [--from=LABEL] [--candidate]');
  target=integrated?(await import('./snapshot.mjs')).prepare(variant,out,tmp,candidate,from):null;
}catch(err){rmSync(tmp,{recursive:true,force:true,maxRetries:4});throw err;}
const stage=target?.stage??join(root,'Evidence/Builds/Stage-L'),site=join(stage,'Flight');
const js=readFileSync(join(site,'flight.js'),'utf8'),manifest=JSON.parse(readFileSync(join(stage,'flight-build.json')));
const dllHash=from?undefined:sha(readFileSync(join(stage,'SolarCutthroats.dll')));
if(!from)assert.equal(dllHash,target?.meta.dllHash??'04e4fd5bc47ee893a31d131c0b89ad32993d33707c757403cbe871db4b9c7624');
assert.equal(sha(js),target?.meta.bundleHash??'d79d6c4c5d42334aead7dfdc858964bd4f518b1df8daf41fde5acff01ee329aa');
function replaceOnce(code,from,to){assert.equal(code.split(from).length,2,from);return code.replace(from,()=>to);}
let code=js;
if(!integrated&&variant!=='stock')code=(await import('./proposal.mjs')).apply(js,false,variant==='lists-only');
const inputHash=sha(code);
assert.equal(integrated||variant==='stock',inputHash===sha(js));
code=replaceOnce(code,'new WebSocket(','new globalThis.bench.Local(');
const ocean=code.match(/new [\w$]+\([\w$]+\("sky"\),[\w$]+\("scope"\),[\w$]+\)/g);
const sound=code.match(/[\w$]+=new [\w$]+\([\w$]+,[\w$]+=>[\w$]+\.message\([\w$]+\)\)/g);
assert.equal(ocean?.length,1);assert.equal(sound?.length,1);
code=replaceOnce(code,ocean[0],'globalThis.bench.bind('+ocean[0]+')');
code=replaceOnce(code,sound[0],sound[0].replace('=new ','=globalThis.__audio=new '));
const report={variant,rounds,warmup,stage:target?.meta.name??'Evidence/Builds/Stage-L',target:target?.meta,dllHash,stockHash:sha(js),inputHash,servedHash:sha(code),
  probeHash:sha(install.toString()),started:new Date().toISOString(),errors:[],warnings:[],files:{},runs:[],screens:[],complete:false};
const save=()=>writeFileSync(join(out,'result.json'),JSON.stringify(report,null,2)+'\n');
if(fx)report.attributeProbe=sha(inspectAttributes.toString());
const tapePath=join(out,'views.tsv.gz');
function compileTape(){
  const env={...process.env,DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'true',DOTNET_NOLOGO:'1'};
  const dotnet=(...args)=>execFileSync('dotnet',args,{cwd:target?.tape??here,env,stdio:'inherit',timeout:90000});
  dotnet('build','Tape.csproj','--disable-build-servers','--artifacts-path',join(tmp,'artifacts'),'-o',join(tmp,'out'),'-c','Release','-m:1','-v:q');
  assert.equal(sha(readFileSync(join(tmp,'out','SolarCutthroats.dll'))),dllHash);
  dotnet(join(tmp,'out','Tape.dll'),tapePath,String(rounds),...(fx?['--fx']:[]));
}
function buildTape(){
  if(!from)compileTape();
  const bytes=readFileSync(tapePath);report.tapeHash=sha(bytes);
  if(from)assert.equal(report.tapeHash,target.meta.replayedTape);
  const groups=[];
  for(const row of gunzipSync(bytes).toString().trimEnd().split('\n')){
    const [round,id,route,step,packet]=row.split('\t');
    if(from&&+round>rounds)break;
    if(step==='launch')groups.push({round:+round,id:+id,route,rows:[]});
    const group=groups.at(-1);assert.equal(group.route,route);group.rows.push({step,packet});
  }
  return groups;
}
let browser,page,cdp,context,deadlineControl=false;
function error(msg){report.errors.push(String(msg).slice(0,750));console.error(msg);}
async function open(){
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:[...(target?.flags??[]),'--enable-webgl','--ignore-gpu-blocklist','--enable-precise-memory-info','--disable-gpu-shader-disk-cache',
      '--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND',
      '--mute-audio','--disable-audio-input','--autoplay-policy=no-user-gesture-required','--window-size=800,450']});
  report.browser=browser.version();
  context=await browser.newContext({viewport:{width:800,height:450},deviceScaleFactor:1,offline:true,permissions:[],serviceWorkers:'block'});
  await context.route('**/*',async route=>{
    try{
      const url=new URL(route.request().url());assert.equal(url.origin,'https://reembark.invalid');
      const key=url.pathname.slice(1)||'index.html';assert(Object.hasOwn(manifest,key),'Unknown file '+key);
      const file=join(site,key),hash=sha(readFileSync(file));assert.equal(hash,manifest[key]);report.files[key]=hash;
      if(key==='flight.js')await route.fulfill({contentType:'application/javascript',body:code});
      else await route.fulfill({path:file});
    }catch(e){error(e);await route.abort().catch(()=>{});}
  });
  if(fx)await context.addInitScript({content:`(${install})();(${inspectAttributes})();`+(integrated?`(${(await import('./edges.mjs')).observe})();`:'')});
  else await context.addInitScript(install);
  page=await context.newPage();cdp=await context.newCDPSession(page);
  page.on('pageerror',error);page.on('console',m=>{
    if(m.type()==='error'){
      if(deadlineControl&&m.text()==='Join timed out. Confirm the address, crew code and port.')report.expectedTimeouts++;
      else error(m.text());
    }
    if(m.type()==='warning'&&report.warnings.length<20)report.warnings.push(m.text().slice(0,250));
  });
  page.on('websocket',()=>error('Unexpected network transport'));page.on('crash',()=>error('Browser crashed'));
  await page.goto('https://reembark.invalid/');
}
async function gc(){await cdp.send('HeapProfiler.collectGarbage');await cdp.send('HeapProfiler.collectGarbage');}
async function checkpoint(full=false){
  await gc();
  const [heap,dom,listenerResult,resources]=await Promise.all([cdp.send('Runtime.getHeapUsage'),cdp.send('Memory.getDOMCounters'),
    cdp.send('Runtime.evaluate',{expression:`Object.fromEntries(['window','document','#sky','#scope','#commission','#join','#joinId'].map(k=>[k,Object.fromEntries(Object.entries(getEventListeners(k==='window'?window:k==='document'?document:document.querySelector(k))).map(([t,v])=>[t,v.length]))]))`,includeCommandLineAPI:true,returnByValue:true}),
    page.evaluate(d=>bench.checkpoint(d),full)]);
  assert(!listenerResult.exceptionDetails&&listenerResult.result.value,'Missing listener census');
  if(resources.error||resources.lost){
    report.glFailure={...resources,blits:await page.evaluate(()=>bench.blitCount)};
    assert.fail(`GL error ${resources.error}; context lost=${resources.lost}; launch ${resources.generation}`);
  }
  assert.equal(resources.media,0);assert.equal(resources.level,0);
  return {...resources,heap,domCounters:dom,listeners:listenerResult.result.value};
}
async function shot(id){const file=id+'.png';await page.screenshot({path:join(out,file)});report.screens.push(file);}
const ids={free:2,host:5,join:24,resume:24,raid:10,mine:24,board:10};
const modeOf=key=>['host','board'].includes(key)?'host':['join','resume'].includes(key)?'join':'solo';
async function play({round,id,route,rows},reload=false){
  const mode=modeOf(route),name=(mode==='join'?'Mate ':'Pilot ')+round;
  const config={mode,name,design:ids[route],raid:['raid','board'].includes(route),tag:route};
  const run={id,round,route,steps:[]};
  if(!reload)report.runs.push(run);
  for(const [i,row] of rows.entries()){
    const {step}=row;
    if(i===rows.length-1&&step==='hostEnded')run.watched=await page.evaluate(()=>bench.remember());
    const result=await page.evaluate(args=>bench.step(args),{...config,...row});
    if(step==='hostEnded'){run.exit=result;break;}
    run.steps.push(result);
    assert.equal(result.name,name);assert.equal(result.design,config.design);assert.equal(result.online,mode!=='solo');
    assert.equal(result.host,mode!=='join');assert.equal(result.rank,mode==='join'?1:2);
    if(!reload&&round===1&&['free:market','host:cabin','join:market','resume:launch','raid:split','raid:relaunch','mine:cutting'].includes(route+':'+step))await shot(route+'-'+step);
    if(step==='launch')run.entry=await checkpoint();
    if(route==='board'&&step==='still'&&round===1)await shot('board-grapnels');
    if(step==='market')assert(result.world.market&&result.tab===6&&result.docked);
    if(step==='cabin')assert(result.world.cabin);
    if(step==='drop'||step==='restored')assert.equal(result.links,step==='drop'?0:1);
    if(i===rows.length-1||rows[i+1]?.step==='hostEnded')run.active=await checkpoint();
  }
  if(!run.exit){run.watched=await page.evaluate(()=>bench.remember());run.exit=await page.evaluate(()=>bench.finish());}
  run.menu=await checkpoint(round===1||round===rounds||!!detail&&route==='raid'&&snapshots.has(round));
  const m=run.menu;const t=m.three;
  console.log(`${reload?'reload':round}/${route} #${m.generation}: ${t.geometries}g ${t.textures}t ${t.programs}p (${t.usedTimes} refs) DOM ${m.domCounters.nodes}/${m.domCounters.jsEventListeners} RAF ${m.frames.length} launch timers ${m.callbacks.watchdogs} old cohorts ${m.alive.filter(c=>c.generation<m.generation).length}`);
  return run;
}
async function replay(groups){
  for(const group of groups){
    await play(group);
    if(group.route==='raid'){
      if(!integrated&&detail&&snapshots.has(group.round)) {
        profiles['round'+group.round]=await census(cdp);
        writeFileSync(join(out,'heap.json'),JSON.stringify(delta(profiles),null,2));
      }
      save();
    }
    assert.deepEqual(report.errors,[]);
  }
  report.pages=context.pages().length;
  report.beforeIdle=await checkpoint(true);await page.evaluate(()=>bench.drain());report.idle=await checkpoint(true);
  if(!integrated&&detail){profiles.idle=await census(cdp);writeFileSync(join(out,'heap.json'),JSON.stringify(delta(profiles),null,2));}
  if(!integrated&&fx){await page.evaluate(()=>bench.unbind());report.bindingControl=await checkpoint(true);}
  report.firstTimeOrigin=await page.evaluate(()=>performance.timeOrigin);
  // Outside the trend: reload this very same tab, retaining settings and callsign only.
  await page.reload();
  report.reloadMenu=await page.evaluate(()=>({origin:performance.timeOrigin,name:document.querySelector('#callsign').value,lean:localStorage.getItem('sc-quality'),mute:localStorage.getItem('sc-muted')}));
  assert.notEqual(report.reloadMenu.origin,report.firstTimeOrigin);assert.equal(report.reloadMenu.name,'Pilot '+rounds);
  report.reloaded=await play(groups[0],true);assert.equal(context.pages().length,1);
  deadlineControl=true;report.expectedTimeouts=0;report.deadline=await page.evaluate(()=>bench.deadlineCases());
  deadlineControl=false;assert.equal(report.expectedTimeouts,1);
  if(integrated){
    report.edges=await (await import('./edges.mjs')).exercise(page,groups,checkpoint,out);
    await browser.close();save();
    if(spot)report.spot=true;
    if(rounds>=5||spot)report.solo=await (await import('./solo.mjs')).exercise(target,out,tmp,chromium);
  }
}
try{
  const groups=buildTape();
  if(!refresh)await open();
  if(refresh){
    const base=JSON.parse(readFileSync(join(area,refresh,'result.json')));
    assert(base.complete&&base.variant==='source'&&!base.refresh&&base.solo);
    assert.deepEqual([report.inputHash,report.servedHash,report.tapeHash,report.target.manifest],
      [base.inputHash,base.servedHash,base.tapeHash,base.target.manifest],'Changed replay inputs: run the full suite');
    report.refresh=refresh;report.solo=await (await import('./solo.mjs')).exercise(target,out,tmp,chromium);
  }else if(coldRun){
    const cold=await import('./cold.mjs');
    report.cold=await cold.exercise(page,groups,checkpoint,out);report.pages=context.pages().length;
    cold.verify(report.cold);
  }else await replay(groups);
  assert.deepEqual(report.errors,[]);report.complete=true;
}catch(e){error(e.stack);process.exitCode=2;
  if(page&&!page.isClosed())try{console.log(await page.evaluate(()=>['note','progress','berth','alarm'].map(k=>document.getElementById(k)?.innerText)));await shot('failure');}catch{}
}finally{
  await browser?.close();report.closed=!browser?.isConnected();
  if(existsSync(tmp))rmSync(tmp,{recursive:true,force:true,maxRetries:4});
  report.finished=new Date().toISOString();save();console.log('Saved',out);
}
