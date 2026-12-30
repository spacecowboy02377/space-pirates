// Stage-J by default; --stage=N checks the unmodified N build. No install, build, normal site, player profile, or already running server.
import {mkdirSync,readFileSync,writeFileSync,rmSync,mkdtempSync,existsSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createServer} from 'node:net';
import assert from 'node:assert/strict';
import {install} from './probe.mjs';
import {check} from './check.mjs';

const stageArgs=process.argv.slice(3).filter(arg=>arg.startsWith('--stage='));
assert(stageArgs.length<=1);
const tier=stageArgs[0]?.slice(8)??'J';
assert(/^[A-Za-z0-9_-]{1,30}$/.test(tier));
const root=fileURLToPath(new URL('../../',import.meta.url)),stage=join(root,'Evidence/Builds/Stage-'+tier);
const site=join(stage,'Flight'),dll=join(stage,'SolarCutthroats.dll'),js=join(site,'flight.js');
const port=39463,host='127.0.0.1',origin=`http://${host}:${port}`;
const sha=data=>createHash('sha256').update(data).digest('hex'),hash=path=>sha(readFileSync(path));
const manifest=JSON.parse(readFileSync(join(stage,'flight-build.json'),'utf8'));
assert.equal(hash(js),manifest['flight.js']);
const name=process.argv[2]||new Date().toISOString().replace(/\D/g,'');
const flags=process.argv.slice(3).filter(f=>f!==stageArgs[0]);
assert(tier==='J'||!flags.includes('--candidate'),'Use --candidate only on the frozen Stage-J bundle');
assert(/^[a-zA-Z0-9_-]+$/.test(name) && !name.startsWith('--') && flags.every(f=>['--candidate','--optics'].includes(f)));
const trial=flags.includes('--candidate'),optics=flags.includes('--optics');
const dir=join(root,'Evidence/RenderRecovery',name);
mkdirSync(join(root,'Evidence/RenderRecovery'),{recursive:true});mkdirSync(dir);
const tmp=mkdtempSync(join(dir,'private-')),saves=join(tmp,'Saves');mkdirSync(saves);
Object.assign(process.env,{TMP:tmp,TEMP:tmp,TMPDIR:tmp});
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');
const executablePath=process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe';
assert(existsSync(executablePath));
const viewport={width:960,height:540};
const r={kind:'Stage-'+tier,origin,viewport,optics,bundle:hash(js),dll:hash(dll),saves,starts:0,pages:0,sockets:0,drops:0,backwards:false,
  errors:[],blocked:[],messages:[],controls:[],cycles:[],finished:false};
const save=()=>writeFileSync(join(dir,'result.json'),JSON.stringify(r,null,2)+'\n');
// Apply only the added listener in the page response, using Stage-J's existing
// symbols for canvas and illuminate. No rebundle against the changing source tree.
function candidate(){
  const src=readFileSync(js,'utf8'),diff=readFileSync(new URL('./probe-refresh.diff',import.meta.url),'utf8');
  const anchor='let e=this.canvas;e.oncontextmenu=';
  assert.equal(src.split(anchor).length,2);
  const bake=src.match(/this\.sky=(\w+),this\.ibl=(\w+)\(this\.r,\1\)/)?.[2];
  assert(bake && src.includes('function '+bake+'('));
  const listener=diff.split('\n').filter(line=>line.startsWith('+ ')).map(line=>line.slice(1)).join('\n')
    .replace('c.addEventListener','e.addEventListener').replace('illuminate(',bake+'(');
  assert(listener.includes("e.addEventListener('webglcontextrestored'"));
  const body=src.replace(anchor,`let e=this.canvas;\n${listener}\ne.oncontextmenu=`);
  Object.assign(r,{kind:'Stage-J + probe-refresh.diff',candidate:sha(body),patch:sha(diff),listener});
  return body;
}
const problem=e=>{if(r.errors.length<30)r.errors.push(String(e).slice(0,1200));};
let child,browser,page,wire,hostLog='',closed=false,checking=true;
async function portFree(){const s=createServer();s.listen(port,host);await once(s,'listening');s.close();await once(s,'close');}
async function start(){
  await portFree();
  child=spawn('dotnet',[dll,'--site',site,'--no-browser','--port',String(port),'--saves',saves],{cwd:tmp,windowsHide:true,stdio:['ignore','pipe','pipe']});
  child.once('exit',()=>{closed=true;});
  await new Promise((resolve,reject)=>{
    const timer=setTimeout(()=>reject(Error('No Stage-'+tier+' loopback readiness')),25000);
    child.once('error',reject);child.once('exit',n=>{clearTimeout(timer);reject(Error('Stage-'+tier+' exit '+n+': '+hostLog));});
    child.stderr.on('data',b=>hostLog+=b);
    child.stdout.on('data',b=>{hostLog+=b;if(hostLog.includes('SOLAR CUTTHROATS') && hostLog.includes(origin)){clearTimeout(timer);resolve();}});
  });
  console.log('Own host ready:',origin,'output:',dir);
}
function track(ws){
  assert.equal(ws.url(),`ws://${host}:${port}/flight`);r.sockets++;
  ws.on('close',()=>{if(checking)r.drops++;});
  ws.on('framesent',({payload})=>{
    if(typeof payload!=='string'){problem('unexpected binary input');return;}
    const m=JSON.parse(payload);
    if(m.op==='start'){r.starts++;if(m.mode!=='solo'||m.raid||m.design!==2)problem('unexpected launch');}
    if(r.controls.length<200)r.controls.push({op:m.op,key:m.key,z:m.z,at:wire?.frame});
  });
  ws.on('framereceived',({payload})=>{
    if(typeof payload!=='string')return;
    const {id,world,ui,paused,online}=JSON.parse(payload);if(!world||!ui)return;
    const self=world.people.find(x=>x.id===id),s=world.ships.find(x=>x.id===self.ship);
    if(wire && wire.frame>world.frame)r.backwards=true;
    wire={frame:world.frame,id,ship:s.id,design:s.design,lock:ui.locked,throttle:s.throttle,nav:s.nav,position:s.p,speed:ui.speed,room:ui.room,paused,online};
  });
}
async function launch(){
  browser=await chromium.launch({headless:true,executablePath,args:['--mute-audio','--enable-webgl','--use-gl=angle','--use-angle=swiftshader',
    '--enable-unsafe-swiftshader','--disable-webgpu','--disable-background-networking','--disable-component-update','--disable-sync','--no-proxy-server',
    '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']});
  r.chrome=browser.version();
  const context=await browser.newContext({viewport,deviceScaleFactor:1,permissions:[],serviceWorkers:'block'});
  context.on('page',()=>r.pages++);
  const body=trial?candidate():null;
  await context.route('**/*',route=>{
    const url=route.request().url();
    if(body && url===origin+'/flight.js')return route.fulfill({status:200,contentType:'application/javascript',body});
    if(new URL(url).origin===origin)return route.continue();
    r.blocked.push(url);return route.abort();
  });
  page=await context.newPage();page.setDefaultTimeout(35000);
  page.on('pageerror',e=>problem(e.stack));page.on('crash',()=>problem('page crash'));
  page.on('console',m=>{if(m.type()==='error')problem(m.text());else if(r.messages.length<60)r.messages.push(m.text().slice(0,500));});
  page.on('response',async resp=>{if(!resp.ok())problem(resp.status()+' '+resp.url());if(resp.url()===origin+'/flight.js')r.served=sha(await resp.body());});
  page.on('websocket',track);await page.addInitScript(install,optics);
  await page.goto(origin+'/');await page.waitForSelector('#launch:enabled');
  assert.equal(await page.locator('#menu .sound').textContent(),'Sound off');
  assert.match(await page.locator('#menu .quality').textContent(),/High/);
  await page.click('[data-design="2"]');await page.click('[data-raid="0"]');await page.click('#launch');
  await page.waitForFunction(()=>document.getElementById('sky').dataset.craft && document.getElementById('ownCode').textContent.startsWith('Hull 02')||document.querySelector('#note.bad'),null,{timeout:120000});
  assert(await page.isVisible('#game'),await page.locator('#note').textContent());
  r.renderer=await page.evaluate(()=>RR.attach());assert.match(r.renderer,/SwiftShader/i);
  console.log(r.renderer,'setting course');
  await page.keyboard.press('n');await page.waitForFunction(()=>document.getElementById('target').textContent!=='Anchorage');
  await page.keyboard.press('Enter');
  await page.waitForFunction(()=>parseInt(document.getElementById('dist').textContent)<42 && /0\.\d m\/s$/.test(document.getElementById('speeds').textContent),null,{timeout:65000});
  await page.mouse.move(480,270);await page.mouse.down({button:'right'});
  await page.mouse.move(350,270);await page.mouse.up({button:'right'});
  await frames(6);
}
async function frames(n){await page.evaluate(async count=>{for(let i=0;i<count;i++)await new Promise(requestAnimationFrame);},n);}
const shot=name=>page.screenshot({path:join(dir,name+'.png'),timeout:35000});
async function capture(name){
  const {pixels,...s}=await page.evaluate(()=>RR.capture());s.wire=wire;
  writeFileSync(join(dir,name+'-gl.png'),Buffer.from(pixels.split(',')[1],'base64'));await shot(name);
  const f=s.frames.at(-1);
  console.log(name,wire.frame,s.hud.target,s.hud.distance,Object.keys(f),f.sail?.envMap?.w,f.errors,r.errors.slice(0,2));
  return s;
}
async function cycle(n){
  const c={};r.cycles.push(c);
  await page.evaluate(()=>RR.lose());
  await page.waitForFunction(i=>RR.events.length>=i,n*2-1);
  c.lost=await page.evaluate(()=>RR.events.at(-1));c.lossFrame=wire.frame;
  assert(c.lost.lost && c.lost.prevented,'game did not opt into restoration');
  await frames(5);await shot('lost-'+n);
  c.during={...await page.evaluate(()=>RR.during()),wire};save();
  await page.evaluate(()=>RR.restore());await page.waitForFunction(i=>RR.events.length>=i,n*2);
  c.restored=await page.evaluate(()=>RR.events.at(-1));
  await frames(4);c.after=await capture('restored-'+n);save();
  await page.keyboard.press('h');await page.waitForSelector('#tray:not([hidden])');
  c.panel={name:await page.locator('#sheet').textContent()};
  await page.click('#tray [data-key="tab:0"]');await page.waitForSelector('#tray',{state:'hidden'});c.panel.closed=true;save();
}
async function helm(){
  const from=r.controls.length;
  await page.keyboard.down('w');
  try{await page.waitForFunction(()=>/\b[1-9]\d*% sail/.test(document.getElementById('readiness').textContent));}
  finally{await page.keyboard.up('w');}
  await frames(2);
  r.throttle={wire,hud:await page.evaluate(()=>RR.during().hud),move:r.controls.slice(from).some(m=>m.op==='move'&&m.z===1),neutral:r.controls.at(-1)?.z===0};
  await shot('helm');await page.keyboard.press('c');
  await page.waitForFunction(()=>/\b0% sail/.test(document.getElementById('readiness').textContent));r.throttle.braked=wire.throttle===0;
}
try {
  await start();await launch();r.before=await capture('before');save();
  assert(r.before.frames.every(f=>!f.errors.length && f.rgb.range>50 && f.sail?.envMap?.range>0), 'Invalid pre-loss rendering; refusing to test recovery');
  for(const n of [1,2])await cycle(n);
  await helm();r.finished=true;
} catch(e) {
  r.fatal=e.stack;console.error(e.stack,r.errors.slice(0,3),wire);if(page)await shot('interrupted').catch(()=>{});
} finally {
  checking=false;
  if(browser)await browser.close().catch(problem);
  if(child?.pid && !closed){const exit=once(child,'exit');child.kill();await exit;}
  writeFileSync(join(dir,'host.log'),hostLog);
  if(child?.pid && closed){await portFree();r.released=true;}
  rmSync(tmp,{recursive:true,force:true,maxRetries:4});r.privateRemoved=!existsSync(tmp);
  r.unchanged=r.bundle===hash(js)&&r.dll===hash(dll);r.failures=check(r);save();
  console.log('Result:',join(dir,'result.json'),r.failures);
  process.exitCode=r.fatal?2:r.failures.length?1:0;
}
