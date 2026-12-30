// Unmodified Flight via the ordinary local bridge. Operator and players use only loopback.
// node Tests/Harbour/party.mjs PROGRAM FLIGHT_SITE FRESH_EVIDENCE_FOLDER [--launcher]
import {createRequire} from 'node:module';
import {spawn} from 'node:child_process';
import {createHash,randomUUID} from 'node:crypto';
import {existsSync,mkdirSync,readFileSync,readdirSync,writeFileSync} from 'node:fs';
import {join,resolve,dirname} from 'node:path';
import {createServer} from 'node:net';
import {once} from 'node:events';
import assert from 'node:assert/strict';
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');
assert(process.argv.length===5||process.argv.length===6&&process.argv[5]==='--launcher','expected PROGRAM SITE NEW_OUT [--launcher]');
const [exe,site,out]=process.argv.slice(2,5).map(v=>resolve(v));
const launcher=process.argv[5]==='--launcher',root=resolve(dirname(exe),'../..');
const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
const fileHash=path=>digest(readFileSync(path));
assert(existsSync(exe)&&existsSync(join(site,'index.html'))&&!existsSync(out));
if(launcher){assert.equal(exe,join(root,'Builds','Playtest','SolarCutthroats.exe'));assert(existsSync(join(root,'HOST.cmd')));}
mkdirSync(dirname(out),{recursive:true});mkdirSync(out);
const log={program:fileHash(exe),launcher:launcher?fileHash(join(root,'HOST.cmd')):null,served:{},checks:[],errors:[],ok:false};
const pass=msg=>{log.checks.push(msg);console.log('PASS',msg);};
const loopback='127.0.0.1',code=randomUUID(),saves=join(out,'saves');
const clean=s=>String(s).replaceAll(code,'[private]').slice(0,640);
const seats=[];
function start(args,cmd=false){
  const dll=exe.endsWith('.dll');
  const child=cmd?spawn('cmd.exe',['/d','/c','.\\HOST.cmd'],{cwd:root,windowsHide:true}):
    spawn(dll?'dotnet':exe,dll?[exe,...args]:args,{cwd:out,windowsHide:true});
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
const key=async(p,k)=>{await p.bringToFront();await p.keyboard.press(k);};
const shipNumber=async p=>Number((await p.locator('#ownCode').innerText()).match(/#(\d+)/)[1]);
const shot=async(p,file)=>{assert(await p.isVisible('#game'));await p.screenshot({path:join(out,file+'.png')});};
let browser,server,bridge,origin,port;
async function crew(name,hull){
  const p=await browser.newPage({viewport:{width:1280,height:800}});seats.push(p);p.setDefaultTimeout(16000);
  p.on('pageerror',err=>log.errors.push(clean(err)));
  p.on('console',m=>{
    if(m.type()!=='error')return;
    // A denied berth is reported through the error channel as well as the live note.
    if(p===seats[0]&&!log.refusal&&m.text()==='No host ship • captain a rival ship or join by HUD #')log.refusal=m.text();
    else log.errors.push(clean(m.text()));
  });
  await p.goto(origin);await p.waitForSelector('#launch:enabled');
  await p.click(`[data-design="${hull}"]`);await p.locator('#menu .quality').dblclick({delay:115});await text(p,'#menu .quality',/Lean/);
  await p.click('[data-mode="join"]');await p.fill('#callsign',name);await p.fill('#port',String(port));
  await p.fill('#address',loopback);await p.fill('#code',code);return p;
}
async function enter(p,berth,rank,hull){
  await p.selectOption('#join',String(berth>0?1:berth));
  if(berth>0)await p.fill('#joinId',String(berth));
  await p.click('#launch');await p.waitForSelector('#game',{timeout:65000});
  await text(p,'#berth',rank);await text(p,'#ownName',hull);return shipNumber(p);
}
try{
  bridge=start(['--no-browser','--port','0','--site',site,'--saves',saves]);
  origin=(await line(bridge,/SOLAR CUTTHROATS\s+\/\s+(http:\/\/127\.0\.0\.1:\d+)/))[1]+'/';
  for(const name of ['index.html','flight.js','style.css','pcm.js']){
    const res=await fetch(origin+(name==='index.html'?'':name));assert.equal(res.status,200);
    log.served[name]=digest(Buffer.from(await res.arrayBuffer()));assert.equal(log.served[name],fileHash(join(site,name)));
  }
  port=await bind();server=start(['--harbour','--setup'],launcher);
  server.child.stdin.write(`${loopback}\n${port}\nF\n${code}\n`);
  await line(server,new RegExp(`FREE SAIL +/ +Listening on 127\\.0\\.0\\.1:${port} +/ +32 player seats`));
  pass('Local operator starts Free sail, separate bridge serves the selected player bytes');
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--mute-audio','--use-fake-device-for-media-stream']});
  const first=await crew('Drake',24);assert.equal(await first.inputValue('#join'),'-1');
  await first.click('#launch');await text(first,'#note',/no host ship.*rival.*HUD #/,25000);
  await first.waitForSelector('#launch:enabled');assert(!await first.isVisible('#game'));
  assert.equal(log.refusal,await first.locator('#note').textContent());
  pass('Default host berth declines with both alternatives and offers retry');
  const number=await enter(first,0,/captain.*helm/,/secondhand ghost/);assert(number>0);
  const officer=await crew('Lark',2);assert.equal(await enter(officer,number,/officer/,/secondhand ghost/),number);
  const rival=await crew('Thorn',5);const other=await enter(rival,0,/captain.*helm/,/silk knife/);assert(other>0&&number!==other);
  await line(server,/Connected: 3 \/ 32/);log.ships=[number,other];
  await key(officer,'1');await text(officer,'#toast',/only the captain/);await text(officer,'#berth',/lower deck/);
  pass('Captain, invited officer by HUD number and rival occupy the right ships; officer cannot steer');
  await key(first,'Escape');await first.click('#leave');await first.waitForSelector('#menu');
  await text(officer,'#berth',/captain.*helm/);
  assert.doesNotMatch(await officer.locator('#toast').innerText(),/only the captain/i,'old denial on promoted helm');
  await officer.bringToFront();await officer.keyboard.down('w');
  try{await officer.waitForFunction(()=>Number(document.querySelector('#speeds').textContent.match(/([0-9.]+) m\/s/)[1])>2);}
  finally{await officer.keyboard.up('w');}
  await key(rival,'t');await text(rival,'#target',/secondhand ghost/);
  await shot(officer,'helm');pass('Officer inherits working helm and the rival can still lock the ship');
  assert.equal(await enter(first,-1,/officer/,/secondhand ghost/),number);
  await text(first,'#health',/Drake/);await text(officer,'#berth',/captain.*helm/);
  await key(officer,'j');await text(officer,'#choices',/Drake/);await shot(officer,'watch');
  pass('Same player returns on the 90 s hold ahead of default berth validation; new captain retains authority');
  server.child.stdin.end('\n');assert.equal(await within(server.done,8000,'operator stop timeout'),0);
  assert(server.text.includes('Harbour closed.')&&!server.text.includes(code)&&!bridge.text.includes(code));
  await Promise.all(seats.map(async p=>{await p.waitForSelector('#menu');await text(p,'#note',/disconnected|rejoin|connection ended/);await p.waitForSelector('#launch:enabled');}));
  assert(!existsSync(saves)||!readdirSync(saves).length);
  pass('Enter ends the match, all three players can rejoin from menus, no solo progress written');
  assert.deepEqual(log.errors,[]);log.ok=true;
}catch(err){
  log.errors.push(clean(err));process.exitCode=1;
  for(const p of seats)if(!p.isClosed()){
    const clues=await p.evaluate(()=>['note','ownCode','berth','toast','alarm','speeds','target'].map(id=>document.getElementById(id)?.textContent));
    console.error(clean(clues));
  }
  console.error(clean(err));
}finally{
  try{
    if(browser)await browser.close();
    if(server&&!server.exited){
      if(!server.child.stdin.writableEnded)server.child.stdin.end('\n');
      try{await within(server.done,5000,'operator stop timeout');}
      catch{server.child.kill();await within(server.done,4000,'operator cleanup timeout');}
    }
    if(bridge&&!bridge.exited){bridge.child.kill();await within(bridge.done,5000,'bridge cleanup timeout');}
    log.released=Boolean(server?.exited&&bridge?.exited&&port&&await bind(port)===port);
    assert(log.released);assert.deepEqual(log.errors,[]);
  }catch(err){log.ok=false;process.exitCode=1;console.error(clean(err));}
  writeFileSync(join(out,'party.json'),JSON.stringify(log,null,2)+'\n');
}
