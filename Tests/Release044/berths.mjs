// Read-only observer of launch outcomes. The normal local bridge and the standalone Harbour are the very same executable.
// Run with python -B Tests/Release044/berths.py PATH_TO_Builds/Playtest NEW_OUTPUT.
import {createRequire} from 'node:module';
import {spawn} from 'node:child_process';
import {createHash,randomUUID} from 'node:crypto';
import {existsSync,readFileSync,readdirSync,writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {createServer} from 'node:net';
import {once} from 'node:events';
import assert from 'node:assert/strict';
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');
assert(process.argv.length===4||process.argv.length===5&&process.argv[4]==='--short');
const [bin,out]=process.argv.slice(2,4).map(p=>resolve(p));
const exe=join(bin,'SolarCutthroats.exe'),site=join(bin,'Flight'),loopback='127.0.0.1';
const saves=join(process.cwd(),'saves'),short=process.argv.includes('--short');
const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
const log={program:digest(readFileSync(exe)),short,served:{},rows:[],errors:[],ok:false};
const code=randomUUID();
const clean=s=>String(s).replaceAll(code,'[private]').slice(0,650);
function start(args){
  const child=spawn(exe,args,{windowsHide:true});
  const p={child,text:'',exited:false};
  for(const s of [child.stdout,child.stderr])s.on('data',b=>{p.text+=b.toString();});
  child.stdin.on('error',e=>log.errors.push('input: '+e.code));
  p.done=new Promise(resolve=>{
    child.once('error',err=>{log.errors.push(clean(err));p.exited=true;resolve(-1);});
    child.once('close',rc=>{p.exited=true;resolve(rc);});
  });
  return p;
}
function within(p,ms,label){
  let timer;
  return Promise.race([p,new Promise((_,reject)=>{timer=setTimeout(()=>reject(Error(label)),ms);})]).finally(()=>clearTimeout(timer));
}
async function line(p,expr){
  for(let i=0;i<300;i++){
    const m=p.text.match(expr);if(m)return m;
    if(p.exited)break;
    await new Promise(done=>setTimeout(done,50));
  }
  throw Error(`No ${expr}: ${clean(p.text)}`);
}
async function bind(port=0){
  const server=createServer();server.listen(port,loopback);await once(server,'listening');
  const number=server.address().port;await new Promise(done=>server.close(done));return number;
}
const text=async(p,sel,re,timeout=16000)=>{
  try{await p.waitForFunction(([s,rx])=>new RegExp(rx,'i').test(document.querySelector(s)?.textContent||''),[sel,re.source],{timeout});}
  catch{throw Error(`${sel}: wanted ${re}, saw ${clean(await p.locator(sel).textContent())}`);}
};

let current=null,browser,bridge;
function listen(page){
  page.on('pageerror',err=>log.errors.push(clean(err)));
  page.on('console',msg=>{if(msg.type()==='error')log.errors.push(clean(msg.text()));});
  page.on('websocket',ws=>{
    ws.on('framereceived',({payload})=>{
      if(!current||current.seen||typeof payload!=='string')return;
      const {world,id,online,host,ui}=JSON.parse(payload);
      if(!world||!ui)return;
      const me=world.people.find(h=>h.id===id);if(!me)return;
      const ship=world.ships.find(s=>s.id===me.ship);
      const crew=world.people.filter(h=>h.ship===me.ship&&!h.exiled);
      // Keep only gameplay observations, never addresses, tickets or a submitted form.
      current.seen={design:ship.design,online,host,ships:world.ships.length,crew:crew.length,
        hp:crew.map(h=>[h.rank,h.hp]).sort((a,b)=>b[0]-a[0]),captain:me.rank===2&&me.room===1,
        hired:crew.filter(h=>h.bot).length,distinct:new Set(crew.map(h=>h.id)).size};
    });
  });
}
async function choose(page,n){
  await page.selectOption('#join','0');
  assert(await page.isVisible('#rivalCrew #stepper'));
  const count=page.locator('#count');assert.equal(await count.count(),1);
  const old=parseInt(await count.innerText(),10);assert(old>=3&&old<=12);
  const step=n<old?-1:1;
  for(let i=old;i!==n;i+=step)await page.click(`[data-count="${step}"]`);
  if(n===3||n===12)await page.click(`[data-count="${n===3?-1:1}"]`);
  assert.equal(await count.textContent(),`${n} / 12`);
  for(const choice of ['1','-1']){
    await page.selectOption('#join',choice);assert(!(await page.isVisible('#stepper')));
  }
  await page.selectOption('#join','0');assert(await page.isVisible('#rivalCrew #stepper'));
  assert.equal(await count.textContent(),`${n} / 12`);
}
async function test(page,design,count,viewport){
  await page.setViewportSize(viewport);
  await page.click(`[data-design="${design}"]`);
  await choose(page,count);
  const port=await bind();const match=start(['--harbour','--free-sail','--port',String(port)]);
  const row={design,count,viewport,released:false};log.rows.push(row);
  try{
    match.child.stdin.write(`${code}\n`);
    await line(match,new RegExp(`FREE SAIL +/ +Listening on 127\\.0\\.0\\.1:${port} +/ +32 player seats`));
    await page.fill('#port',String(port));await page.fill('#code',code);
    if(count===3||count===12)await page.screenshot({path:join(out,`${design}-${count}.png`),maskColor:'#192d3f',mask:[page.locator('#code'),page.locator('#port')]});
    current=row;await page.click('#launch');await page.waitForSelector('#game',{timeout:48000});
    await text(page,'#berth',/captain.*helm/);await text(page,'#ownCode',new RegExp('Hull '+String(design).padStart(2,'0')+'\\s+/'));
    assert.deepEqual(row.seen,{design,online:true,host:false,ships:1,crew:count,
      hp:[[2,240],[1,160],[1,160],...Array.from({length:count-3},()=>[0,120])],
      captain:true,hired:count-1,distinct:count});
    current=null;
    await page.keyboard.press('Escape');await page.click('#leave');await page.waitForSelector('#launch:enabled');
    assert.equal(await page.isVisible('#game'),false);
  }finally{
    current=null;
    if(!match.exited){match.child.stdin.end('\n');assert.equal(await within(match.done,9000,'match stop'),0);}
    row.released=match.exited&&!match.text.includes(code)&&match.text.includes('Harbour closed.')&&await bind(port)===port;
    assert(row.released);
  }
}
try{
  bridge=start(['--no-browser','--port','0','--site',site,'--saves',saves]);
  const origin=(await line(bridge,/SOLAR CUTTHROATS\s+\/\s+(http:\/\/127\.0\.0\.1:\d+)/))[1]+'/';
  for(const file of ['index.html','flight.js','style.css','pcm.js']){
    const answer=await fetch(origin+(file==='index.html'?'':file));assert.equal(answer.status,200);
    log.served[file]=digest(Buffer.from(await answer.arrayBuffer()));assert.equal(log.served[file],digest(readFileSync(join(site,file))));
  }
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER,
    args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--mute-audio']});
  const page=await browser.newPage({viewport:{width:1280,height:800}});listen(page);page.setDefaultTimeout(10000);
  await page.goto(origin);await page.waitForSelector('#launch:enabled');
  assert.equal(await page.locator('#count').textContent(),'4 / 12');
  await page.locator('#menu .quality').dblclick({delay:115});await text(page,'#menu .quality',/Lean/);
  await page.click('[data-mode="join"]');await page.fill('#callsign','Vale');await page.fill('#address',loopback);
  const views=[[960,600],[1280,800],[800,520],[1536,864]];
  const designs=short?[2]:[2,5,10,24];
  for(const [j,hull] of designs.entries()){
    const counts=short?[3,12]:Array.from({length:10},(_,i)=>j%2?12-i:3+i);
    for(const count of counts){
      const [width,height]=views[(count+j)%views.length];await test(page,hull,count,{width,height});
    }
    console.log('PASS',hull,counts,'through Join crew, Captain a rival ship, visible count, roles and authority');
  }
  assert(!bridge.text.includes(code));assert(!existsSync(saves)||!readdirSync(saves).length);
  assert.equal(log.rows.length,short?2:40);assert.deepEqual(log.errors,[]);log.ok=true;
}catch(e){process.exitCode=1;log.errors.push(clean(e));console.error(clean(e));}
finally{
  try{
    if(browser)await browser.close();
    if(bridge&&!bridge.exited){bridge.child.kill();await within(bridge.done,5000,'bridge stop');}
    log.closed=!!bridge?.exited;
    assert(log.closed);assert.deepEqual(log.errors,[]);
  }catch(e){log.ok=false;process.exitCode=1;console.error(clean(e));}
  writeFileSync(join(out,'berths.json'),JSON.stringify(log,null,2)+'\n',{flag:'wx'});
}
