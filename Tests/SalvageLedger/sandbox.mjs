// Stage-L only. There is deliberately no external server, save root, or PID argument.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createHash} from 'node:crypto';
import {once} from 'node:events';
import {existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, truncateSync, writeFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

const tests=fileURLToPath(new URL('.',import.meta.url));
const stage=join(tests,'../../Evidence/Builds/Stage-L');
const evidence=join(tests,'../../Evidence/SalvageLedger');
const ip='127.0.0.1', port=39469, url=`http://${ip}:${port}`;
const viewport={width:1280,height:800};
const digest=b=>createHash('sha256').update(b).digest('hex');
const flag='--strict-ux';

async function unclaimed(){
  const probe=createServer();
  probe.listen(port,ip);await once(probe,'listening');
  await new Promise(resolve=>probe.close(resolve));
}
function ready(child,banner){
  return new Promise((resolve,reject)=>{
    let output='';
    const fail=err=>{clearTimeout(timer);reject(err);};
    const timer=setTimeout(()=>fail(Error(`No ${banner} in ${output}`)),20000);
    child.once('error',fail);
    child.once('exit',code=>fail(Error(`Child exited ${code}: ${output}`)));
    child.stdout.on('data',b=>{
      output+=b;
      if(output.includes(banner)){clearTimeout(timer);resolve();}
    });
  });
}
async function terminate(child){
  if(!child?.pid||child.exitCode!==null||child.signalCode!==null)return;
  const ended=once(child,'exit');
  assert(child.kill('SIGKILL'),'Cannot stop test child');await ended;
}

export async function run(chromium,exercise){
  assert.equal(process.platform,'win32','Requires Windows file sharing and the local Stage-L apphost');
  assert(process.argv.slice(2).every(arg=>arg===flag),`Only optional argument: ${flag}`);
  const started=new Date().toISOString();
  const report={started,url,viewport,stage,build:{},hosts:[],screens:[],events:[],diagnostics:[],errors:[],findings:[],passed:false};
  const manifest=JSON.parse(readFileSync(join(stage,'flight-build.json'),'utf8'));
  for(const name of ['SolarCutthroats.exe','SolarCutthroats.dll','Flight/flight.js','Flight/index.html','Flight/style.css']){
    const hash=digest(readFileSync(join(stage,name)));report.build[name]=hash;
    if(name.startsWith('Flight/'))assert.equal(hash,manifest[name.slice(7)],name+' differs from its Stage-L manifest');
  }
  await unclaimed();
  mkdirSync(evidence,{recursive:true});
  const out=mkdtempSync(join(evidence,'run-')), temp=mkdtempSync(join(tests,'work-'));
  const saves=join(temp,'saves'), primary=join(saves,'Captain-05.json'), backup=primary+'.bak';
  mkdirSync(saves);report.saves=saves;
  console.log('Evidence:',out);
  // Playwright also needs its own disposable browser profile/artifacts under this test.
  const prior={};
  for(const k of ['TEMP','TMP','TMPDIR']){prior[k]=process.env[k];process.env[k]=temp;}
  let app,reader,ctx,active;
  // Even Ctrl+C should not leave an orphaned game listening on the test port.
  const emergency=()=>{
    for(const child of [app,reader])if(child?.pid&&child.exitCode===null&&child.signalCode===null)child.kill('SIGKILL');
  };
  process.once('exit',emergency);
  const options={cwd:temp,windowsHide:true,stdio:['pipe','pipe','inherit']};
  const stamp=()=>new Date().toISOString();
  const event=(name,data={})=>{report.events.push({...data,time:stamp(),name});console.log(name);};
  async function boot(){
    assert(!app,'Host already started');await unclaimed();
    const args=['--no-browser','--port',String(port),'--saves',saves,'--site',join(stage,'Flight')];
    app=spawn(join(stage,'SolarCutthroats.exe'),args,options);
    await ready(app,'SOLAR CUTTHROATS   /   '+url);
    report.hosts.push({pid:app.pid,started:stamp(),args});event('Stage-L listening',{pid:app.pid});
  }
  async function stop(reason='cleanup'){
    if(!app)return;
    const pid=app.pid;await terminate(app);app=undefined;
    const record=report.hosts.findLast(h=>h.pid===pid&&!h.ended);
    if(record)Object.assign(record,{ended:stamp(),reason});
    await unclaimed();event('Stopped only Stage-L child',{pid,reason});
  }
  // A Windows reader can open a ledger without granting DELETE sharing. Real reads still
  // work but ReplaceFile fails. EOF from the parent releases the handle even on a runner crash.
  async function blockReplace(){
    assert(!reader&&existsSync(primary));
    const script=`$ErrorActionPreference='Stop'; $f=[IO.File]::Open($env:TRIAL_LEDGER,'Open','Read','Read'); try { [Console]::WriteLine('READ-LEASE'); [Console]::ReadLine() | Out-Null } finally { $f.Dispose() }`;
    reader=spawn('powershell.exe',['-NoLogo','-NoProfile','-NonInteractive','-Command',script],{...options,env:{...process.env,TRIAL_LEDGER:primary}});
    await ready(reader,'READ-LEASE');event('Held primary read-only; replacement denied',{pid:reader.pid});
  }
  async function unblock(){
    if(!reader)return;
    if(reader.exitCode===null&&reader.signalCode===null){
      const ended=once(reader,'exit');reader.stdin.end('\n');
      const fallback=setTimeout(()=>reader.kill('SIGKILL'),5000);
      try{const [exit]=await ended;assert.equal(exit,0,'Reader failed to close');}finally{clearTimeout(fallback);}
    }
    event('Released reader',{pid:reader.pid});reader=undefined;
  }
  function pair(){return [primary,backup].map(f=>existsSync(f)?readFileSync(f,'utf8'):null);}
  function bank(name){
    const [current,previous]=pair().map(s=>s===null?null:JSON.parse(s));
    event(name,{current,previous});return {current,previous};
  }
  function damage(both=false){
    assert(!app&&!reader,'Only damage a stopped, unlocked trial');
    const original=pair();original.forEach(s=>assert.equal(JSON.parse(s).design,5));
    for(const f of both?[primary,backup]:[primary])truncateSync(f,19);
    const broken=pair();assert.throws(()=>JSON.parse(broken[0]),SyntaxError);
    if(both)assert.throws(()=>JSON.parse(broken[1]),SyntaxError);else assert.equal(broken[1],original[1]);
    event(both?'Truncated both private copies':'Truncated private primary only',{before:original.map(digest),after:broken.map(digest)});
    return broken;
  }
  async function shot(p,label){
    const file=label+'.jpg';
    const image=await p.screenshot({path:join(out,file),type:'jpeg',quality:91,timeout:18000});
    assert(image.length>10000,'Empty capture: '+file);report.screens.push(file);
  }
  // A software shader warm-up can outlast a toast. Preserve actual composited frames at
  // the first HUD paint instead of asking for a screenshot after several awaited checks.
  async function openingFrames(p,prefix='22-backup-frame'){
    const cdp=await p.context().newCDPSession(p),frames=[];
    cdp.on('Page.screencastFrame',({data,metadata,sessionId})=>{
      const at=Math.round(metadata.timestamp*1000)||Date.now(),prev=frames.at(-1);
      // A spinner can produce many identical composites while waiting for WebGL.
      // Keep transitions plus a wall-clock sample, not just the last half-second.
      if(!prev||at-prev.at>=180||Math.abs(prev.data.length-data.length)>2000)frames.push({data,at});
      if(frames.length>150)frames.shift();
      void cdp.send('Page.screencastFrameAck',{sessionId}).catch(()=>{});
    });
    await cdp.send('Page.startScreencast',{format:'jpeg',quality:91,everyNthFrame:1});
    return async start=>{
      await cdp.send('Page.stopScreencast');await cdp.detach();
      let last;
      const selected=frames.filter(f=>{
        if(f.at<start-300)return false;
        if(last&&f.at-last.at<700&&Math.abs(last.data.length-f.data.length)<2400&&f!==frames.at(-1))return false;
        last=f;return true;
      }).map(({data,at},n)=>{
        const file=`${prefix}-${n}.jpg`;
        writeFileSync(join(out,file),Buffer.from(data,'base64'));report.screens.push(file);
        return {file,at};
      });
      event('Composited frames near backup notice',{selected});
    };
  }
  async function tab(){
    const p=await ctx.newPage();active=p;
    p.on('pageerror',e=>report.errors.push(e.stack||String(e)));
    p.on('console',m=>{
      if(m.type()!=='error')return;
      const text=m.text();
      // Flight reports rejected starts on both the real menu and the console.
      if(/^(Solo design 05 is already in use|Cannot recover the solo save for design 05)/.test(text))report.diagnostics.push(text);
      else report.errors.push(text.slice(0,500));
    });
    p.on('response',r=>{if(!r.ok())report.errors.push(`${r.status()} ${r.url()}`);});
    p.on('websocket',ws=>{if(ws.url()!==`ws://${ip}:${port}/flight`)report.errors.push('Unexpected socket '+ws.url());});
    await p.goto(url);await p.waitForSelector('#menu.solo:has([data-design].chosen) #launch:enabled');return p;
  }
  try{
    await boot();
    ctx=await chromium.launchPersistentContext(join(temp,'profile'),{
      executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
      viewport,serviceWorkers:'block',permissions:[],args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader',
        '--enable-webgl','--disable-gpu','--disable-audio-output','--mute-audio','--use-fake-device-for-media-stream',
        '--disable-background-networking','--disable-component-update','--disable-sync','--no-proxy-server',
        '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']
    });
    report.browser=ctx.browser()?.version();ctx.setDefaultTimeout(14000);
    await ctx.route('**/*',r=>{
      const req=new URL(r.request().url());
      if(req.origin===url)return r.continue();
      report.errors.push('Blocked non-local request: '+req.origin);return r.abort();
    });
    await exercise({tab,boot,stop,bank,pair,damage,blockReplace,unblock,shot,openingFrames,event,report});
    assert.deepEqual(report.errors,[],'Unexpected errors');report.behaviorPassed=true;
    report.strictUX=process.argv.includes(flag);report.passed=!report.strictUX||!report.findings.length;
  }catch(e){
    report.errors.push(e.stack||String(e));
    if(active&&!active.isClosed())await shot(active,'diagnostic').catch(()=>{});
    throw e;
  }finally{
    try{
      await unblock();
    }finally{
      try{await ctx?.close();}finally{
        try{await stop();}finally{
          for(const [k,v] of Object.entries(prior)){if(v===undefined)delete process.env[k];else process.env[k]=v;}
          process.off('exit',emergency);
          rmSync(temp,{recursive:true,force:true,maxRetries:5,retryDelay:300});
          report.workRemoved=!existsSync(temp);report.finished=stamp();
          writeFileSync(join(out,'trace.json'),JSON.stringify(report,null,2)+'\n');
        }
      }
    }
  }
  console.log('Behavior checks passed;',report.findings.length,'UX findings.',out);
  if(process.argv.includes(flag))assert.deepEqual(report.findings,[],'Player recovery UX');
}
