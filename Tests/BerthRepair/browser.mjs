// Child of run.py only. Private Kestrel + real WebSocket to Bridge; in-memory Direct transport.
import assert from 'node:assert/strict';
import {join,resolve,dirname,basename} from 'node:path';
import {fileURLToPath} from 'node:url';
import {copyFileSync,mkdirSync,readFileSync,readdirSync,realpathSync,writeFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {createInterface} from 'node:readline';
import {spawn} from 'node:child_process';
import {once,EventEmitter} from 'node:events';
import {createServer} from 'node:net';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url)), tmp=realpathSync('.');
const evidence=realpathSync(join(root,'Evidence/BerthRepair')), mode=process.argv[2];
assert(['baseline','candidate','integrated'].includes(mode)&&dirname(tmp)===evidence&&basename(tmp).startsWith('isolated-'));
const out=process.argv[3]==='scratch'?tmp:evidence;
const site=join(tmp,'site'), src=join(tmp,'Playtest/src'), modules=join(root,'Playtest/node_modules');
const hash=b=>createHash('sha256').update(b).digest('hex');
const port=39493, origin='http://127.0.0.1:'+port;
const report={mode,origin,checks:[],requests:[],shots:{},states:{},binary:0,errors:[],blocked:[],console:[],sockets:[]};
const check=(ok,label)=>{report.checks.push({label,ok:!!ok});console.log((ok?'PASS ':'FAIL ')+label);};
function asset(file,dst){const path=join(site,dst);mkdirSync(dirname(path),{recursive:true});copyFileSync(file,path);}
for(const name of ['index.html','style.css'])asset(join(src,name),name);
asset(join(root,'Art/Insignia/framed.svg'),'mark.svg');
for(const [name,weight] of [['cinzel',600],['barlow-condensed',600],['ibm-plex-mono',400]])
  asset(join(modules,'@fontsource',name,'files',`${name}-latin-${weight}-normal.woff2`),'fonts/'+name+'.woff2');
for(const [dir,dst,re] of [['Art/Fitout','hull',/^(deck|cabin|robot)\.json$/],['Art/Shipyard/Web','hull',/^(02|05|10|24)\.glb$/],
    ['Art/ShipLOD/Web','hull/lod',/^(02|05|10|24)\.glb$/],['Art/Harbor/Web','hull',/\.glb$/],
    ['Unity/Assets/Resources/Surface','surface',/\.(hdr|png)$/],['Unity/Assets/Resources/Foley','fx',/\.wav$/],['Unity/Assets/Resources/Cards','cards',/\.jpg$/]])
  for(const f of readdirSync(join(root,dir)).filter(n=>re.test(n)))asset(join(root,dir,f),join(dst,f));
await build({absWorkingDir:src,entryPoints:['flight.js','pcm.js'],bundle:true,format:'esm',platform:'browser',target:'chrome110',minify:true,outdir:site,nodePaths:[modules],legalComments:'eof'});
report.bundle=hash(readFileSync(join(site,'flight.js')));
async function available(){const s=createServer();s.listen({host:'127.0.0.1',port,exclusive:true});await once(s,'listening');await new Promise(ok=>s.close(ok));}
await available();
const child=spawn('dotnet',['Probe.dll','web'],{cwd:tmp,windowsHide:true,stdio:['pipe','pipe','inherit']});
const closed=once(child,'exit'), lines=createInterface({input:child.stdout})[Symbol.asyncIterator]();
const alive=()=>child.exitCode===null&&child.signalCode===null;
const stop=()=>{if(alive())child.kill();};process.on('exit',stop);
async function read(){let timer;try{const line=await Promise.race([lines.next(),new Promise((_,reject)=>{timer=setTimeout(()=>reject(Error('sandbox timeout')),15000);})]);assert(!line.done,'private sandbox exited');return line.value;}finally{clearTimeout(timer);}}
async function state(key,command='state'){child.stdin.write(command+'\n');return report.states[key]=JSON.parse(await read());}
let browser,page,current,label='',idle=true;
const events=new EventEmitter();
async function observed(ready){const signal=AbortSignal.timeout(45000);while(!ready())await once(events,'change',{signal});}
async function shot(name){
  const file=mode+'-'+name+'.jpg';const bytes=await page.screenshot({path:join(out,file),type:'jpeg',quality:91});
  report.shots[name]={file,sha256:hash(bytes)};
}
async function menu(berth='1'){await page.selectOption('#join',berth);}
async function number(num){await page.fill('#joinId',String(num));}
async function launch(key){
  label=key;const n=report.requests.length;
  await page.click('#launch');
  await observed(()=>report.requests.length>n&&(current.accepted||current.denied&&idle));
  assert.equal(report.requests.length,n+1);
  if(current.accepted)await page.waitForFunction(id=>!document.querySelector('#game').hidden&&document.querySelector('#ownCode').textContent.endsWith('#'+id)&&+document.querySelector('#sky').dataset.craft>0,current.accepted.ship);
  else await page.waitForSelector('#menu #note.bad');
  return current;
}
async function options(){await page.keyboard.press('Escape');await page.waitForSelector('#pause #leave');}
async function leave(){if(!await page.isVisible('#pause'))await options();await page.click('#leave');await page.waitForSelector('#menu');await observed(()=>idle);}
async function field(){return page.evaluate(()=>{
  const q=id=>document.getElementById(id), f=q('joinId');
  return {active:document.activeElement.id,disabled:f.disabled,required:f.required,valid:f.validity.valid,validates:f.willValidate,
    value:f.value,hidden:q('numberLabel').hidden,loading:!q('loading').hidden,note:q('note').textContent,bad:q('note').classList.contains('bad'),
    clean:q('commission').checkValidity(),visible:!!f.getClientRects().length};
});}
const precise=s=>/90 s/i.test(s)&&s.includes('#1')&&s.includes('#38')&&/resum/i.test(s)&&/officer/i.test(s);
async function test(){
  assert.equal(await read(),'PRIVATE '+origin,'never attach to another process');
  const ready=await state('ready');assert.equal(ready.Home,1);assert.equal(ready.Other,38);
  browser=await chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,args:[
    '--disable-background-networking','--disable-component-update','--disable-sync','--no-proxy-server','--disable-audio-input','--disable-audio-output',
    '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--mute-audio','--enable-webgl','--ignore-gpu-blocklist','--disable-renderer-backgrounding']});
  report.browser=browser.version();const ctx=await browser.newContext({viewport:{width:1366,height:768},serviceWorkers:'block',permissions:[],acceptDownloads:false});
  await ctx.route('**/*',r=>{const url=r.request().url();if(url.startsWith(origin+'/')||url.startsWith('blob:'+origin+'/'))return r.continue();report.blocked.push(url);return r.abort();});
  page=await ctx.newPage();page.setDefaultTimeout(20000);
  page.on('pageerror',e=>report.errors.push(e.message));page.on('console',m=>{if(m.type()==='error')report.console.push(m.text().slice(0,200));});
  page.on('response',r=>{if(!r.ok()&&r.status()!==304)report.errors.push(r.status()+' '+r.url());});
  page.on('websocket',ws=>{
    report.sockets.push(ws.url());
    ws.on('framesent',({payload})=>{
      if(typeof payload!=='string'){report.binary++;return;}
      const p=JSON.parse(payload);if(p.op==='start'){
        current={label,join:p.join,mode:p.mode,fresh:p.fresh??false};report.requests.push(current);idle=false;
      }else if(p.op==='stop'&&current)current.stopped=true;
      events.emit('change');
    });
    ws.on('framereceived',({payload})=>{
      if(typeof payload!=='string'){report.binary++;return;}
      const p=JSON.parse(payload),h=p.world?.people.find(h=>h.id===p.id);
      if(current){if(current.stopped&&!p.world&&!p.online)idle=true;
        else if(!current.stopped&&h)current.accepted??={id:h.id,ship:h.ship,rank:h.rank,notice:p.notice,credits:h.credits};
        else if(!current.stopped&&(p.notice||p.status&&p.status!=='Joining the crew…'))current.denied??=p.notice||p.status;
      }
      events.emit('change');
    });
  });
  const [response]=await Promise.all([page.waitForResponse(origin+'/flight.js'),page.goto(origin+'/')]);assert.equal(hash(await response.body()),report.bundle);
  await page.waitForSelector('#launch:enabled');await page.click('#menu .sound');
  for(let i=0;i<2&&!/lean/i.test(await page.innerText('#menu .quality'));i++)await page.click('#menu .quality');
  assert.match(await page.innerText('#menu .sound'),/off/i);
  await page.click('[data-mode=join]');await page.fill('#callsign','Drift');await page.fill('#port',String(port));await page.fill('#code','lab-only');await menu();
  report.field=await field();check(report.field.required&&report.field.value===''&&report.field.validates,'No implied #1; active numbered join required');
  async function invalid(bad){
    label='invalid ['+bad+']';await number(bad);const before=report.requests.length;
    await page.click('#launch');const view=await field();
    check(!view.loading&&view.active==='joinId'&&before===report.requests.length&&(!view.valid||view.bad),'Reject before loading: ['+bad+']');
    if(view.loading||report.requests.length>before){
      await observed(()=>report.requests.length>before&&(current.accepted||idle));
      if(current.accepted){await page.waitForSelector('#game');await leave();await state('cleanup-'+bad,'expire');}
      else await page.waitForSelector('#menu');
    }
  }
  for(const bad of ['0','-1','1.5','2147483648','99999999999999999999','1e2'])await invalid(bad);
  await number(0);
  for(const selector of ['-1','0','solo','host']){
    if(selector==='solo'||selector==='host')await page.click('[data-mode='+selector+']');else await menu(selector);
    const v=await field();check(v.hidden&&!v.required&&v.disabled&&!v.validates&&v.clean,'Hidden number not validated: '+selector);
  }
  await page.click('[data-mode=join]');await menu();await number(2147483647);
  const edge=await launch('edge');check(edge.join===2147483647&&edge.denied?.includes('#2147483647'),'Max Int32 reaches captain untruncated');
  await number(24);
  const wrong=await launch('wrong');assert(wrong.denied&&!wrong.accepted);
  report.refusal=await field();const denied=await state('denied');
  check(denied.Connections===3&&denied.drift.length===0&&report.refusal.active==='joinId'&&/#24.*HUD/i.test(report.refusal.note),'#24 rejected, no hand, focus number and explain HUD');
  await shot('denial');await page.keyboard.press('1');const edited=await field();
  check(!edited.bad&&edited.value==='1','Type 1 to replace selected 24 and clear denial');
  if(edited.value!=='1')await number(1);
  const first=await launch('initial');assert.equal(first.accepted.ship,1);const old=first.accepted.id;
  check(first.accepted.notice===''&&first.join===1&&first.accepted.rank===1,'Fresh numbered admission is not a reclaim');await leave();
  assert.equal((await state('held')).held,1);
  await number(38);await shot('correction');const retry=await launch('corrected');
  const seated=await state('returned');assert.equal(retry.join,38);assert.equal(retry.accepted.id,old);assert.equal(retry.accepted.ship,1);
  assert.equal(seated.held,0);assert.equal(seated.drift.length,1);assert.equal(seated.drift[0].id,old);assert.equal(seated.ships,denied.ships);
  report.toast=await page.textContent('#toast');check(precise(report.toast)&&await page.isVisible('#toast'),'Visible 90 s receipt: resumed officer #1, not #38');
  await shot('returned');await options();report.pause=await page.textContent('#pauseTip');check(precise(report.pause),'Receipt retained in options');await shot('options');await leave();
  const after=await state('expired','expire');assert.equal(after.held,0);assert.equal(after.Connections,3);
  const next=await launch('expired');assert.notEqual(next.accepted.id,old);assert.equal(next.accepted.ship,38);
  check(/new hand/i.test(next.accepted.notice)&&!/90 s/i.test(next.accepted.notice),'After 2701 host ticks: new hand on #38, not a transfer');
  await shot('fresh');await leave();await number(0);await menu('-1');
  if((await field()).clean){
    const back=await launch('alternate');check(back.join===-1&&back.accepted.id===next.accepted.id&&back.accepted.ship===38,'Hidden zero permits host crew, ordinary reconnect wins');await leave();
  }else check(false,'Hidden zero permits host crew, ordinary reconnect wins');
  // These two launch actual hands on the baseline. Run last to avoid a stray rival in the expiry case.
  await menu();await state('before-rounding','expire');await invalid('1.00000000000000001');await invalid('');
  const before=await state('before-rival');await number(0);await menu('0');
  if(!(await field()).clean){await menu();await number(1);await menu('0');}
  const own=await launch('explicit-rival'), afterRival=await state('rival');
  check(own.join===0&&own.accepted?.rank===2&&afterRival.ships===before.ships+1,'Explicit rival launches exactly one new hull');
  await leave();const loss=await state('wreck','wreck');assert.equal(loss.held,1);
  await menu();await number(1);const wreck=await launch('return-to-wreck');
  assert.equal(wreck.accepted.id,own.accepted.id);assert.equal(wreck.accepted.ship,own.accepted.ship);
  await page.waitForSelector('#loss');report.wreck=await page.innerText('#loss');
  check(/90 s.*wreck/i.test(report.wreck)&&report.wreck.includes('#'+own.accepted.ship)&&report.wreck.includes('not #1.')&&/rescue in/i.test(report.wreck),'Reservation on visible wreck card; rescue countdown intact');
  await shot('wreck');await leave();await state('finished');assert(report.requests.every(a=>!a.fresh));assert.equal(report.binary,0);
  assert.deepEqual(report.sockets,[origin.replace('http:','ws:')+'/flight']);assert.deepEqual(report.blocked,[]);assert.deepEqual(report.errors,[]);
  await ctx.close();
}
try{await test();}
finally{
  try{await browser?.close();if(alive()){child.stdin.write('end\n');assert.equal(await read(),'CLOSED / no saves');}assert.equal((await closed)[0],0);await available();report.rebound=true;}
  finally{stop();process.off('exit',stop);writeFileSync(join(out,mode+'-browser.json'),JSON.stringify(report,null,2)+'\n');}
}
const failures=report.checks.filter(c=>!c.ok);console.log('Browser checks:',report.checks.length,'failed:',failures.length,'/ 39493 released; saves empty');
if(failures.length)process.exitCode=2;
