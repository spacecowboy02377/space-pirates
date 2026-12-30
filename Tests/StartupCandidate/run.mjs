// node Tests/StartupCandidate/run.mjs --stage=O [--only=delay,refused] [--strict]
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {mkdirSync,mkdtempSync,readFileSync,realpathSync,rmSync,writeFileSync} from 'node:fs';
import {basename,dirname,extname,join,relative,resolve,sep} from 'node:path';
import {fileURLToPath} from 'node:url';
import {gunzipSync} from 'node:zlib';
import {parseArgs} from 'node:util';
import {setTimeout as delay} from 'node:timers/promises';
import {cases,exercise} from './scenarios.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const {values:{stage='O',only,strict}}=parseArgs({options:{stage:{type:'string'},only:{type:'string'},strict:{type:'boolean'}}});
const label=/^(?:Stage-)?([a-zA-Z0-9][a-zA-Z0-9_-]{0,31})$/.exec(stage);
const builds=realpathSync(join(root,'Evidence/Builds'));
const dir=label?join(builds,'Stage-'+label[1]):resolve(root,stage);
const site=realpathSync(basename(dir)==='Flight'?dir:join(dir,'Flight'));
const name=basename(dirname(site));
assert(dirname(dirname(site))===builds&&/^Stage-[a-zA-Z0-9_-]+$/.test(name)&&basename(site)==='Flight','Use --stage=O or Evidence/Builds/Stage-O[/Flight]');
const ids=only===undefined?Object.keys(cases):only.split(',');
assert(new Set(ids).size===ids.length&&ids.every(id=>Object.hasOwn(cases,id)),'Unknown or duplicate --only case');
const out=join(root,'Evidence/StartupCandidate',name);
const origin='http://127.0.0.1:39483'; // An intercepted URL only. No listener and no outbound requests.
const sha=b=>createHash('sha256').update(b).digest('hex');
const tape=readFileSync(join(root,'Evidence/FleetPerf/reference/replay.tsv.gz'));
assert.equal(sha(tape),'1b157a0bd094794e8302f319c1778dfa2e98b49305aac0434469479525888897');
const [tag,packet]=gunzipSync(tape).toString().split('\n',1)[0].split('\t');
assert.equal(tag,'packed');
const crewPacket=JSON.stringify({...JSON.parse(packet),online:true,host:false});
const mime={'.html':'text/html; charset=utf-8','.js':'text/javascript','.css':'text/css','.svg':'image/svg+xml','.json':'application/json','.png':'image/png','.jpg':'image/jpeg','.woff2':'font/woff2','.glb':'model/gltf-binary','.wav':'audio/wav','.hdr':'application/octet-stream'};
const files={},results=[];
function source(path){
  assert(/^(?:[\w-]+\/)*[\w-]+\.[a-z0-9]+$/.test(path)&&mime[extname(path)],path);
  const file=realpathSync(join(site,path));assert(file.startsWith(site+sep),path);
  const bytes=readFileSync(file),hash=sha(bytes);files[path]??=hash;
  assert.equal(hash,files[path],`Stage changed: ${path}`);return bytes;
}
for(const file of ['index.html','flight.js','style.css'])source(file);
mkdirSync(out,{recursive:true});
const temp=mkdtempSync(join(out,'.chrome-'));
process.env.TEMP=process.env.TMP=process.env.TMPDIR=temp;

async function intercept(context,page,r){
  let active=true,ws,version=1,starts=0,hold,allow=!['refused','timeout','cancel','disconnect','solo-timeout'].includes(r.id);
  const opening=new Promise(resolve=>{hold=resolve;});
  await context.route('**/*',async route=>{
    try{
      const req=route.request(),url=new URL(req.url());
      assert.equal(url.origin,origin);assert.equal(req.method(),'GET');
      const path=url.pathname.slice(1)||'index.html';
      const raw=source(path),contentType=mime[extname(path)];
      const fault=active?r.faults[path]:null;
      r.requests++;
      if(Object.hasOwn(r.faults,path)||path==='flight.js'||(r.id==='optional'&&/^hull\/\d+\.glb$/.test(path)))
        (r.hits[path]??=[]).push(fault||'stage');
      if(fault==='abort')return await route.abort('internetdisconnected');
      if(fault==='404')return await route.fulfill({status:404,contentType,body:''});
      // Truncate only the deliberately broken media/data resource. Never alter application bytes.
      const body=fault==='corrupt'?raw.subarray(0,10):raw;
      await route.fulfill({status:200,contentType,body});
    }catch(e){r.routing.push(e.message.slice(0,200));await route.abort().catch(()=>{});}
  });
  await context.routeWebSocket('**/*',async socket=>{
    if(socket.url()!==origin.replace('http:','ws:')+'/flight'){
      r.routing.push('Denied '+socket.url());return socket.close();
    }
    ws=socket;r.sockets++;
    socket.onMessage(data=>{
      try{
        assert.equal(typeof data,'string','Unexpected binary input');
        const msg=JSON.parse(data);
        r.ops.push(msg.op==='start'?'start:'+msg.mode:msg.op);
        if(msg.op!=='start')return;
        if(msg.mode==='join'){
          assert.equal(msg.address,'127.0.0.1');assert.equal(msg.code,'offline-only');assert.equal(msg.port,28777);
        }
        if(allow)socket.send(msg.mode==='join'?crewPacket:packet);
      }catch(e){r.routing.push(e.message.slice(0,200));}
    });
    // Playwright opens the mock socket only after the route handler resolves.
    if(r.id==='delay')await opening;
    if(r.id==='unavailable'&&r.sockets===1)await socket.close({code:1011});
  });
  return {
    open:hold,close:()=>ws.close({code:1011}),allow:()=>{allow=true;},restore:()=>{active=false;},
    frame:()=>ws.send(crewPacket),status:status=>ws.send(JSON.stringify({world:null,ui:null,status,version:++version,notice:''})),
    waitStart(){return this.waitOp('start',++starts);},
    async waitOp(op,count=1){
      const end=performance.now()+(op==='start'?50000:4000);
      while(r.ops.filter(s=>s.split(':')[0]===op).length<count){
        assert(performance.now()<end,`Expected ${count} ${op}; saw ${r.ops}`);await delay(20);
      }
    },
    async shot(id,selector){
      if(only)return;
      // Let button focus/hover transitions finish rather than altering page styles.
      await page.evaluate(()=>Promise.allSettled(document.getAnimations()
        .filter(a=>a instanceof CSSTransition).map(a=>a.finished)));
      let clip;
      if(selector)clip=await page.locator(selector).boundingBox();
      else{
        const b=await page.locator('#launch').boundingBox();
        clip={x:b.x-7,y:b.y-7,width:b.width+14,height:b.height+68};
      }
      assert(clip);r.image=id+'.jpg';
      await page.screenshot({path:join(out,r.image),clip,type:'jpeg',quality:83});
    }
  };
}
async function run(browser,id){
  const r={id,faults:cases[id],requests:0,hits:{},sockets:0,ops:[],messages:[],issues:[],routing:[],exceptions:[],console:[]};
  results.push(r);
  const ctx=await browser.newContext({offline:true,serviceWorkers:'block',permissions:[],acceptDownloads:false,viewport:{width:1280,height:720}});
  let io;
  try{
    const p=await ctx.newPage();p.setDefaultTimeout(50000);
    p.on('pageerror',err=>r.exceptions.push((err.stack||err.message).split('\n').slice(0,3).join(' ').slice(0,280)));
    p.on('console',m=>{
      if(m.type()!=='error')return;
      const line=m.text().split('\n')[0].slice(0,145);
      if(!r.console.includes(line)&&r.console.length<6)r.console.push(line);
    });
    io=await intercept(ctx,p,r);await p.goto(origin+'/');
    assert.equal(await p.evaluate(()=>navigator.onLine),false);
    await exercise(p,r,io);
    assert(r.hits['flight.js'].includes('stage'));
    for(const [asset,fault] of Object.entries(r.faults))assert.equal(r.hits[asset]?.filter(v=>v===fault).length,1,asset);
  }catch(e){r.failure=e.message.slice(0,260);}
  finally{io?.open();await ctx.close();}
  if(r.routing.length)r.failure||=r.routing[0];
  if(r.exceptions.length)r.issues.push('Uncaught page exception: '+r.exceptions[0]);
  if(r.failure||r.exceptions.length||(strict&&r.issues.length))process.exitCode=1;
  console.log(id,r.failure||r.recovery||r.frame?.focus,r.messages[0]?.text||'',r.issues.join('; '));
  if(r.failure)console.log(JSON.stringify({ops:r.ops,messages:r.messages,console:r.console,routing:r.routing}).slice(0,850));
}
const audit={stage:relative(root,site).split(sep).join('/'),origin,started:new Date().toISOString(),tapeSha256:sha(tape),files,results};
try{
  const {chromium}=await import('../../Playtest/node_modules/playwright-core/index.mjs');
  for(const disabled of [true,false]){
    const group=ids.filter(id=>(id==='webgl')===disabled);if(!group.length)continue;
    const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--disable-background-networking','--disable-component-update','--disable-sync','--disable-domain-reliability',
        '--host-resolver-rules=MAP * ~NOTFOUND','--no-proxy-server','--mute-audio','--use-fake-device-for-media-stream',
        ...(disabled?['--disable-webgl']:['--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader'])]});
    audit.chrome=browser.version();
    try{for(const id of group)await run(browser,id);}finally{await browser.close();}
  }
  for(const path of Object.keys(files))source(path);
  assert.equal(results.length,ids.length);audit.stable=true;
}finally{
  rmSync(temp,{recursive:true,force:true,maxRetries:5});
  if(!only)writeFileSync(join(out,'audit.json'),JSON.stringify(audit,null,2)+'\n');
  console.log(name,`${results.filter(r=>!r.failure).length}/${ids.length} paths verified; ${results.filter(r=>r.exceptions.length).length} with uncaught exceptions; ${results.filter(r=>r.issues.length).length} with findings`);
  if(!only)console.log(join(out,'audit.json'));
}
