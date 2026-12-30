// Run from the game root with node Tests/StartupAudit/audit.mjs. No server, no build.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {mkdirSync, mkdtempSync, readFileSync, realpathSync, rmSync, writeFileSync} from 'node:fs';
import {extname, join, sep} from 'node:path';
import {fileURLToPath} from 'node:url';
import {gunzipSync} from 'node:zlib';
import {signatures,drawWitness,verifyDraws} from './draw.mjs';
import {project,diff} from './proposal.mjs';
import {comparison,report} from './report.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const site=realpathSync(join(root,'Evidence/Builds/Stage-J/Flight'));
const auditDir=join(root,'Evidence/StartupAudit');
const origin='http://startup.invalid';
const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const bundleHash='33d97b13bc37c7a38b56fc8e379222f943145caa58f90126da0982c22cf38878';
const stageFile=name=>{
  assert(/^(?:[a-zA-Z0-9_-]+\/)*[a-zA-Z0-9_-]+\.[a-z0-9]+$/.test(name),name);
  const path=realpathSync(join(site,name));
  assert(path.startsWith(site+sep),name);
  return readFileSync(path);
};
assert.equal(sha(stageFile('flight.js')),bundleHash,'This audit targets frozen Stage-J');
assert.equal(sha(stageFile('index.html')),'4ac64bdc11b2fd20f8cb6f7e057d311f769482eeb13da6afc0c00568f4011671');
assert.equal(sha(stageFile('style.css')),'b847f8e8e50bf6919418d49d9eb820b4a36da3904f35937f774d2f731f743b09');
const tape=readFileSync(join(root,'Evidence/FleetPerf/reference/replay.tsv.gz'));
assert.equal(sha(tape),'1b157a0bd094794e8302f319c1778dfa2e98b49305aac0434469479525888897');

// One local recorded packet: the flagship plus one distant hull per design.
// The second 02 must register its own draw set in the all-missing case.
function scene(){
  const [tag,body]=gunzipSync(tape).toString().split('\n',1)[0].split('\t');
  assert.equal(tag,'packed');
  const frame=JSON.parse(body), {world,ui}=frame;
  const keep=new Set([1,37,38,39,40]);
  world.ships=world.ships.filter(s=>keep.has(s.id));
  world.people=world.people.filter(p=>keep.has(p.ship));
  world.shots=[]; world.events=[];
  const [own,,target]=world.ships;
  const distances=world.ships.map(({design,p})=>({design,range:Math.hypot(...['x','y','z'].map(k=>p[k]-own.p[k]))}));
  assert.deepEqual(distances.map(d=>d.design),[2,2,5,10,24]);
  assert(distances.slice(1).every(d=>d.range>350&&d.range<640));
  Object.assign(ui,{locked:target.id,point:target.p,aimPoint:target.p,distance:distances[2].range,advice:''});
  return {body:JSON.stringify(frame),distances};
}
const replay=scene();
const sigs=signatures(site);
const codes=['02','05','10','24'];
const far=code=>`hull/lod/${code}.glb`;
const tests=[
  ['webgl'], ['bootstrap','flight.js','404'],
  ['texture-fetch','surface/Earth.png','abort'], ['texture-decode','surface/Earth.png','corrupt'],
  ['model-fetch','hull/02.glb','404'], ['model-decode','hull/02.glb','corrupt'],
  ['fittings-fetch','hull/deck.json','abort'], ['fittings-decode','hull/deck.json','corrupt'],
  ['sky-fetch','surface/Sky.hdr','404'], ['sky-decode','surface/Sky.hdr','corrupt'],
  ['audio-fetch','fx/wind.wav','404'], ['audio-decode','fx/wind.wav','corrupt'],
  ['control'], ['far-mixed',[far('05'),far('10'),far('24')],['404','corrupt','abort']], ['far-none',codes.map(far),'404']
].map(([id,path,type])=>({id,faults:Object.fromEntries([].concat(path??[]).map((p,i)=>[p,Array.isArray(type)?type[i]:type])),
  playable:id==='control'||id.startsWith('far-')}));
const args=process.argv.slice(2);
const only=args.find(x=>x.startsWith('--only='))?.slice(7).split(',');
const scenarios=tests.filter(t=>!only||only.includes(t.id));
assert.equal(scenarios.length,only?.length??tests.length,'Unknown scenario');
const contract=args.includes('--require-guidance');
assert(args.every(a=>a==='--require-guidance'||a.startsWith('--only=')),'Unknown option');
const partial=!!only||contract;
const out=partial?join(auditDir,'probe'):auditDir;
const selected=scenarios.flatMap(t=>contract?[t]:[t,{...t,proposal:true}]);
const candidate=project(stageFile);
const mime={'.js':'text/javascript','.html':'text/html','.json':'application/json','.png':'image/png','.jpg':'image/jpeg','.css':'text/css','.woff2':'font/woff2','.svg':'image/svg+xml','.wav':'audio/wav','.glb':'model/gltf-binary','.hdr':'application/octet-stream'};
const results=[];
const files={};
mkdirSync(join(out,'screens'),{recursive:true});
const temp=mkdtempSync(join(out,'.chrome-'));
process.env.TEMP=process.env.TMP=process.env.TMPDIR=temp;
const {chromium}=await import('../../Playtest/node_modules/playwright-core/index.mjs');

async function intercept(context,result,scenario){
  let faults=scenario.faults;
  await context.route('**/*',async route=>{
    try{
      const req=route.request(),url=new URL(req.url());
      assert.equal(url.origin,origin); assert.equal(req.method(),'GET');
      const path=url.pathname.slice(1)||'index.html';
      const bytes=stageFile(path),contentType=mime[extname(path)];
      assert(contentType,path);
      const hash=sha(bytes); files[path]??=hash; assert.equal(hash,files[path]);
      const fault=faults[path];
      const projection=scenario.proposal&&candidate[path];
      result.requests.push({path,outcome:fault||(projection?'proposal':'stage')});
      if(fault==='abort')return await route.abort('failed');
      if(fault==='404')return await route.fulfill({status:404,body:'',contentType});
      // An HTTP success with a broken body exercises the real image/audio/GLB/HDR/JSON decoder.
      if(fault==='corrupt'){
        const broken=path.endsWith('.glb')?bytes.subarray(0,10):Buffer.from('broken asset');
        return await route.fulfill({status:200,body:broken,contentType});
      }
      const body=projection||bytes;
      await route.fulfill({status:200,body,contentType});
    }catch(e){
      result.routeErrors.push(e.message); await route.abort().catch(()=>{});
    }
  });
  // A WebSocketRoute without connectToServer is a local endpoint inside Playwright.
  await context.routeWebSocket('**/*',ws=>{
    if(ws.url()!=='ws://startup.invalid/flight'){
      result.routeErrors.push('Denied '+ws.url());return ws.close();
    }
    result.sockets++;
    ws.onMessage(data=>{
      const {op}=JSON.parse(data);
      result.ops.push(op);
      if(op==='start')ws.send(replay.body);
    });
  });
  return ()=>{faults={};};
}

async function state(page){
  return page.evaluate(()=>{
    const $=s=>document.getElementById(s),note=$('note'),range=document.createRange();
    range.selectNodeContents(note);
    const rect=range.getBoundingClientRect();
    return {note:note.innerText,bad:note.classList.contains('bad'),menu:!$('menu').hidden,loading:!$('loading').hidden,
      game:!$('game').hidden,launchEnabled:!$('launch').disabled,focus:document.activeElement.id,
      quality:document.querySelector('#menu .quality').innerText,progress:$('progress').textContent,
      noteFits:rect.width>0&&rect.top>=$('launch').getBoundingClientRect().bottom&&rect.left>=0&&rect.right<=innerWidth&&rect.bottom<=$('selection').getBoundingClientRect().top&&rect.bottom<=innerHeight};
  });
}
async function screenshot(page,result,label){
  const path=`screens/${result.proposal?'proposal-':''}${label}.png`;
  const bytes=await page.screenshot({path:join(out,path),animations:'disabled'});
  assert.equal(bytes.readUInt32BE(16),page.viewportSize().width);
  assert.equal(bytes.readUInt32BE(20),page.viewportSize().height);
  result.screens.push({path,sha256:sha(bytes)});
}
async function ready(page){
  await page.waitForFunction(()=>!document.querySelector('#launch').disabled&&document.querySelectorAll('#ships button').length===4);
}
async function start(page){
  await page.locator('#launch').click();
  await page.waitForFunction(()=>document.querySelector('#loading').hidden&&
    (!document.querySelector('#game').hidden||document.querySelector('#note.bad')));
}
async function flight(page){
  await page.waitForFunction(()=>document.querySelector('#sky').dataset.craft==='5'&&Number(document.querySelector('#sky').dataset.tris)>0);
  assert.equal(await page.locator('#ownName').innerText(),'Keelwing');
  assert(await page.locator('#sky').isVisible());
}
async function recover(page,restore,result){
  const {id,requests,ops}=result;
  restore();
  const path=Object.keys(result.faults)[0];
  const fetchCount=()=>requests.filter(r=>r.path===path).length;
  if(id!=='bootstrap'){
    await start(page);
    result.retry={...await state(page),fetchCount:fetchCount()};
    if(id==='webgl'||id.startsWith('audio-')){
      assert.equal(result.retry.note,result.initial.note);
      assert(!result.retry.game&&result.retry.bad&&!ops.includes('start'));
      assert.equal(fetchCount(),id==='webgl'?0:1);
      if(id==='webgl')return;
    }else{
      assert(result.retry.game,result.retry.note);assert.equal(fetchCount(),2);
    }
  }
  if(!result.retry?.game){
    await page.reload();await ready(page);await start(page);
    result.reload={...await state(page),fetchCount:fetchCount()};
    assert(result.reload.game,result.reload.note);assert.equal(fetchCount(),2);
  }
  await flight(page);
  assert.equal(ops.filter(op=>op==='start').length,1);
  assert(requests.some(r=>r.path===path&&r.outcome===(id==='bootstrap'&&result.proposal?'proposal':'stage')));
  console.log('  restored:',result.reload?'reload':'Set sail',fetchCount(),'requests');
  if(['texture-decode','audio-decode'].includes(id))await screenshot(page,result,id+'-recovered');
}
function guidance(id,s){
  assert(!/undefined|Unexpected token|SyntaxError|DataView|THREE\.|https?:\/\/|\[object /i.test(s.note),'Technical error: '+s.note);
  if(id==='webgl') assert(/WebGL 2/.test(s.note)&&/accelerat|browser/i.test(s.note),s.note);
  else assert(/reload|extract|retry/i.test(s.note),s.note);
  if(id==='bootstrap')assert(!s.launchEnabled);
  if(id.startsWith('audio-'))assert(/audio.*reload/i.test(s.note),s.note);
  if(id.startsWith('texture-'))assert(/Earth\.png/.test(s.note),s.note);
  if(id==='model-fetch')assert(/02\.glb/.test(s.note),s.note);
  if(id==='sky-fetch')assert(/Sky\.hdr/.test(s.note),s.note);
  assert(s.noteFits,'Recovery text clipped');
}
async function screenCheck(page,result){
  result.layout=[];
  for(const [width,height] of [[1024,576],[1920,1080],[1280,720]]){
    await page.setViewportSize({width,height});
    await page.evaluate(()=>document.fonts.ready.then(()=>new Promise(requestAnimationFrame)));
    const s=await state(page);
    result.layout.push({width,height,fits:s.noteFits});
    assert.equal(s.note,result.initial.note);
    if(!s.noteFits)await screenshot(page,result,result.id+'-'+width);
    guidance(result.id,s);
  }
}
function verifyPlay(result){
  const {requests,console:messages,faults}=result;
  assert(!result.initial.bad&&result.initial.quality.includes('Lean'));
  for(const code of codes){
    assert.equal(requests.filter(r=>r.path===far(code)).length,1);
    assert.equal(requests.filter(r=>r.path===`hull/${code}.glb`&&r.outcome==='stage').length,1);
    const expected=['corrupt','abort'].includes(faults[far(code)]);
    assert.equal(messages.some(m=>m.type==='warning'&&m.text.startsWith(`Skipping optional lod/${code}`)),expected);
  }
  for(const m of messages.filter(m=>m.type==='error')){
    assert(m.at.startsWith(origin+'/hull/lod/')&&['404','abort'].includes(faults[m.at.slice(origin.length+1)]),m.text);
  }
  verifyDraws(result.witness,faults);
}
async function run(browser,scenario){
  const {id,faults,playable,proposal=false}=scenario;
  const result={id,proposal,faults,chrome:browser.version(),sockets:0,requests:[],ops:[],console:[],pageErrors:[],routeErrors:[],screens:[]};
  results.push(result);
  const ctx=await browser.newContext({offline:true,serviceWorkers:'block',viewport:{width:1280,height:720},deviceScaleFactor:1});
  try{
    const restore=await intercept(ctx,result,scenario);
    const page=await ctx.newPage();page.setDefaultTimeout(60000);
    page.on('pageerror',e=>result.pageErrors.push(e.message));
    page.on('console',m=>{if(['warning','error'].includes(m.type()))result.console.push({type:m.type(),text:m.text().slice(0,430),at:m.location().url});});
    if(playable)await page.addInitScript(()=>localStorage.setItem('sc-quality','0'));
    await page.goto(origin+'/');
    assert.equal(await page.evaluate(()=>navigator.onLine),false);
    if(id!=='bootstrap'){
      await ready(page);
      if(id==='webgl')assert(await page.evaluate(()=>document.createElement('canvas').getContext('webgl2')===null));
      await start(page);
    }
    result.initial=await state(page);
    result.initial.ops=[...result.ops];
    console.log(proposal?'proposal':'Stage-J',id,result.initial.game?'in flight':result.initial.note,JSON.stringify(result.ops));
    if(playable&&result.initial.game){
      await flight(page);
      result.witness=await drawWitness(page,sigs);
    }
    await screenshot(page,result,id);
    for(const [path,outcome] of Object.entries(faults))assert.equal(result.requests.filter(r=>r.path===path&&r.outcome===outcome).length,1,path);
    if(playable){
      assert(result.initial.game&&!result.initial.menu&&!result.initial.loading,result.initial.note);
      assert.equal(result.ops.filter(op=>op==='start').length,1);
      verifyPlay(result);
    }else{
      assert(result.initial.menu&&!result.initial.game&&!result.initial.loading);
      assert(!result.ops.includes('start'));
      if(id==='bootstrap')assert.equal(result.sockets,0);
      else assert(result.initial.bad&&result.initial.launchEnabled);
      if(contract||proposal)guidance(id,result.initial);
      if(proposal)await screenCheck(page,result);
      await recover(page,restore,result);
    }
    assert.deepEqual(result.routeErrors,[]);
    // Three's DataTextureLoader invokes onError but falls through to l.image.
    // Record the known secondary exception explicitly rather than hiding it.
    assert.deepEqual(result.pageErrors,id==='sky-decode'?["Cannot read properties of undefined (reading 'image')"]:[]);
    result.passed=true;
  }catch(e){result.failure=e.message;console.error(id,e.message.slice(0,550),result.pageErrors,result.routeErrors,result.console.slice(-2));process.exitCode=1;}
  finally{await ctx.close();}
}
try{
  for(const disabled of [true,false]){
    const group=selected.filter(t=>(t.id==='webgl')===disabled);
    if(!group.length)continue;
    const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--disable-background-networking','--disable-component-update','--disable-sync','--disable-domain-reliability',
        '--host-resolver-rules=MAP * ~NOTFOUND','--no-proxy-server','--mute-audio',...(disabled?['--disable-webgl']:['--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader'])]});
    try{
      for(const t of group)await run(browser,t);
      if(!disabled&&!partial&&results.every(r=>r.passed))await comparison(browser,out,results);
    }finally{await browser.close();}
  }
  for(const [path,hash] of Object.entries(files))assert.equal(sha(stageFile(path)),hash,`Stage input changed: ${path}`);
  if(!partial&&results.length===selected.length&&results.every(r=>r.passed))report(out,results);
}finally{
  rmSync(temp,{recursive:true,force:true,maxRetries:5});
  const name='audit.json';
  const projection=Object.fromEntries(Object.entries(candidate).map(([k,v])=>[k,sha(v)]));
  writeFileSync(join(out,name),JSON.stringify({stage:'Evidence/Builds/Stage-J/Flight',files,projection,diffSha256:sha(diff),tapeSha256:sha(tape),distances:replay.distances,results},null,2)+'\n');
  console.log(`${results.filter(r=>r.passed).length}/${selected.length} expected outcomes verified; ${join(out,name)}`);
}
