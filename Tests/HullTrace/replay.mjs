// A single interactive replay. All commands after the controlled shot are sent
// by Flight's UI and executed by the C# session over a private pipe.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {createInterface} from 'node:readline';
import {mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
const base=fileURLToPath(new URL('./',import.meta.url)),root=join(base,'../..'),play=join(root,'Playtest');
const stage=join(root,'Evidence/Release045/Staging/Flight'),site='Builds/Playtest/Flight/';
const arm=process.argv[2]||'stock',quick=process.argv[3]==='preview';
assert(['stock','trial'].includes(arm));
const work=join(base,'.work'),out=join(quick?work:join(root,'Evidence/HullTrace'),arm);
mkdirSync(out,{recursive:true});const temp=mkdtempSync(join(work,'browser-'));
process.env.TMPDIR=process.env.TEMP=process.env.TMP=temp;
const require=createRequire(join(play,'package.json')),{chromium}=require('playwright-core');
const origin='http://127.0.0.1:39752',sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const hashes=Object.fromEntries(readFileSync(join(stage,'SHA256SUMS.txt'),'utf8').trim().split(/\r?\n/).map(x=>x.split('  ').reverse()));
const types={html:'text/html',js:'text/javascript',css:'text/css',jpg:'image/jpeg',png:'image/png',svg:'image/svg+xml',woff2:'font/woff2',glb:'model/gltf-binary',json:'application/json',wav:'audio/wav'};
const audit={arm,assets:{},errors:[],captures:[],completed:false},dll=join(work,arm,'app/Trace.dll');
audit.dll=sha(readFileSync(dll));
async function bundle(which){
  const src=join(work,which,'Playtest');
  const hulls=Object.fromEntries(['02','05','10','24'].map(id=>[id,'data:image/png;base64,'+readFileSync(join(src,'../Unity/Assets/Resources/HullPortraits',id+'.png')).toString('base64')]));
  const result=await require('esbuild').build({define:{__HULL_PORTRAITS__:JSON.stringify(hulls)},absWorkingDir:src,nodePaths:[join(play,'node_modules')],entryPoints:[join(src,'src/flight.js'),join(src,'src/pcm.js')],bundle:true,format:'esm',platform:'browser',target:'chrome110',minify:true,outdir:join(work,which,'bundle'),write:false,metafile:true,legalComments:'eof'});
  return result.outputFiles.find(x=>x.path.endsWith('flight.js')).contents;
}
const release=await bundle('stock');audit.rebuilt=sha(release);assert.equal(audit.rebuilt,hashes[site+'flight.js'],'stock rebuild differs from release');
const candidate=arm==='trial'?Buffer.from(await bundle('trial')):null;
if(candidate)assert.notEqual(sha(candidate),audit.rebuilt);
const proc=spawn('dotnet',[dll],{cwd:base,stdio:['pipe','pipe','inherit'],windowsHide:true});
const lines=createInterface({input:proc.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
let browser,page,packet,design,record,drop,controls;
const hand=()=>packet.world.people.find(p=>p.id===packet.id),ship=()=>packet.world.ships.find(s=>s.id===hand().ship),hole=()=>packet.world.holes[0],tick=()=>packet.world.frame;
const raf=n=>page.evaluate(async n=>{while(n-->0)await new Promise(r=>requestAnimationFrame(r));},n);
async function execute(cmd,label){
  proc.stdin.write(cmd+'\n');const raw=(await lines.next()).value;
  assert(raw,'C# session ended unexpectedly');packet=JSON.parse(raw);const u=packet.ui,h=hand(),s=ship(),b=hole();
  assert(!packet.notice,packet.notice);assert.equal(s.design,design);
  await page.evaluate(data=>window.pipe.onmessage({data}),raw);
  await page.waitForFunction(u=>{
    const $=id=>document.getElementById(id);
    return !$('game').hidden && $('advice').textContent===u.advice && $('alarm').textContent===u.warning &&
      $('tray').hidden===!u.tab && $('berth').textContent.includes(u.roomName) && (!u.tab||u.items.every((item,i)=>{
        const row=$('choices').children[i];return row?.dataset.key===item.key&&row.firstChild.textContent===item.text&&row.lastChild.textContent===item.sub;
      }));
  },u);
  const r={cmd,label,frame:tick(),world:sha(JSON.stringify(packet.world)),room:u.roomName,x:h.x,z:h.z,tank:h.tank,hp:h.hp,walk:h.walk,job:h.job,
    hull:s.hull,air:s.air,pressure:s.pressure,leaks:u.leaks,id:b?.id,at:b?.at,open:b?.open,skin:b?.skin,inside:b?.inside,loss:b?.loss,worker:b?.worker,install:b?.install,done:b?.done,
    warning:u.warning,advice:u.advice,tip:u.tip,activity:u.activity,tab:u.tab,choices:u.items.map(x=>[x.key,x.text,x.sub])};
  record.push(r);return r;
}
async function capture(name,keep=true){
  await raf(12);await page.evaluate(()=>document.fonts.ready);
  const info=await page.evaluate(()=>{
    const read=id=>document.getElementById(id).innerText;
    const gl=document.getElementById('sky').getContext('webgl2');
    return {pins:window.pins,gauges:read('gauges'),suit:read('suit'),health:read('health'),log:read('log'),alarm:read('alarm'),advice:read('advice'),calls:document.getElementById('sky').dataset.calls,lost:gl.isContextLost(),error:gl.getError()};
  });
  assert(!info.lost&&info.error===0&&+info.calls>0);const cap={design,name,frame:tick(),...info};
  if(keep){const file=String(design).padStart(2,'0')+'-'+name+'.jpg';const bytes=await page.screenshot({path:join(out,file),type:'jpeg',quality:96});Object.assign(cap,{file,sha:sha(bytes)});}
  audit.captures.push(cap);console.log(design,name,tick(),JSON.stringify(info.pins),info.advice);return cap;
}
async function dispatch(key,label,click=false){
  if(click)await page.locator(`#choices button[data-key="${key}"]`).click();else await page.keyboard.press(key);
  const commands=await page.evaluate(()=>window.keys.splice(0));
  const expected=click?key:({h:'tab:4',2:'cabin',3:'deck',6:'belly'})[key];
  assert.deepEqual(commands.map(m=>m.key),[expected]);controls.push({at:tick(),input:click?'click':key,sent:commands[0]});
  return execute(commands[0].key,label);
}
async function pick(kind){
  const b=hole(),key='repair:'+b.id;assert.equal(b.id,drop.id);
  const row=page.locator(`#choices button[data-key="${key}"]`);await page.keyboard.press('End');
  await row.scrollIntoViewIfNeeded();assert(await row.isVisible());const text=await row.innerText();
  assert(kind==='cabin'?/air leak\s*·\s*2/i.test(text):/outer skin\s*·\s*6/i.test(text),text);
  await capture(kind+'-choice',design===2||kind==='skin');
  await dispatch(key,kind+'-route',true);assert.equal(hand().walk,b.id);assert.equal(hand().room,kind==='cabin'?0:7);
  await dispatch('h');assert.equal(packet.ui.tab,0);const pos=[hand().x,hand().z];
  await execute('+8',kind+'-approach');assert.notDeepEqual([hand().x,hand().z],pos);assert.equal(hand().walk,b.id);
  if(kind==='skin')await capture('underway',design===2);
  await execute('arrive',kind+'-deploy');assert.equal(hand().job,b.id);assert.equal(hole().inside,kind==='cabin');assert.equal(hole().install,tick()+90);
  const point=[hand().x,hand().z];await execute('+60');await capture(kind+'-deploy',design===2);
  await execute('+29');assert.deepEqual([hand().x,hand().z],point);assert.equal(hand().job,b.id);
  await execute('+1',kind+'-release');assert.equal(hole().done,tick()+450);assert.equal(hand().job,0);assert.match(packet.ui.activity,/hands free/i);
}
async function voyage(id){
  design=id;record=[];controls=[];audit[id]={record,controls};
  await page.locator(`[data-design="${id}"]`).click();await page.locator('#launch').click();
  await page.waitForFunction(()=>window.cfg,null,{timeout:120000});const cfg=await page.evaluate(()=>window.cfg);
  assert(cfg.mode==='solo'&&cfg.raid&&cfg.design===id&&cfg.crew===4);
  await execute('start '+cfg.design);await dispatch('h');await dispatch('assist',null,true);assert(ship().hold);await dispatch('h');
  await execute('fire','cannon');assert.equal(packet.world.holes.length,1);drop=hole();assert(drop.zone===3&&drop.open&&drop.skin&&ship().hull<100);
  const structure=ship().hull;await dispatch('6');await execute('+21');await capture('vent',true);await dispatch('2');await execute('+4');
  await dispatch('h');await pick('cabin');await execute('+270');await capture('cabin-weave',design===2);
  await execute('+179','last-leak');assert(hole().open&&hole().done===tick()+1&&ship().hull===structure);
  await execute('+1','sealed');assert(hole().inside&&!hole().open&&hole().skin&&packet.ui.leaks===0&&ship().hull===structure);
  const gas=ship().air,pressure=ship().pressure;assert(gas<100&&pressure<100);await capture('sealed',true);
  await execute('+180','repressurised');assert(ship().pressure===100&&ship().air===gas&&ship().hull===structure);
  await dispatch('3','upper');const upper=await capture('upper',true);await dispatch('2');
  assert.equal(upper.pins.some(p=>p.text==='OUTER SKIN'),arm==='stock');
  await dispatch('6','inspect');assert.equal(hand().tank,30);const eva=tick(),hp=hand().hp;
  const scar=await capture('skin');assert(scar.pins.some(p=>p.text==='OUTER SKIN'));
  await execute('+750','warning');assert.match(packet.ui.advice,/refill before Keel skin/i);await capture('warning',design===2);
  await execute('+150','empty');assert.equal(tick()-eva,900);assert.equal(hand().tank,0);assert.equal(hand().hp,hp);
  await execute('+1','hurt');assert(hand().hp<hp);await execute('+5');const hurt=hand().hp;await capture('empty',design===2);
  await dispatch('2','return');await execute('+45','refilling');assert.equal(hand().tank,15);await capture('refill',design===2);
  await execute('+44');assert(hand().tank<30);await execute('+1','refilled');assert.equal(hand().tank,30);assert.equal(hand().hp,hurt);
  await dispatch('h');await pick('skin');await dispatch('2','safe');await execute('+240','offsite');
  assert(hand().tank===30&&hand().hp===hurt&&hole().done===tick()+210&&ship().hull===structure);
  await dispatch('6');await capture('weld');await execute('+209','last-weld');assert(hole().done===tick()+1&&ship().hull===structure&&!hole().open);
  await execute('+1','restored');assert.equal(packet.world.holes.length,0);assert(ship().hull===100&&ship().pressure===100&&ship().air===gas);
  const clean=await capture('clear');assert(!clean.pins.some(p=>/OUTER SKIN|FILLING|LEAK|ENGAGING/.test(p.text)));
  await dispatch('2');await dispatch('h','verified');assert(packet.ui.items.some(i=>i.text==='NO DAMAGE REPORTED'));
  assert.equal(await page.evaluate(()=>window.manual),0);await page.keyboard.press('Escape');await page.locator('#leave').click();
  await page.waitForFunction(()=>!window.cfg);
}
try{
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--mute-audio','--no-proxy-server','--disable-background-networking','--disable-component-update','--disable-audio-input','--enable-webgl','--host-resolver-rules=MAP * ~NOTFOUND']});
  audit.chrome=browser.version();page=await browser.newPage({viewport:{width:1440,height:900},offline:true,permissions:[],serviceWorkers:'block'});page.setDefaultTimeout(20000);
  page.on('pageerror',e=>audit.errors.push(String(e)));page.on('websocket',w=>audit.errors.push(w.url()));page.on('console',m=>{if(m.type()==='error')audit.errors.push(m.text())});
  await page.route('**/*',async r=>{
    const u=new URL(r.request().url()),file=u.pathname.slice(1)||'index.html';
    if(u.origin!==origin||!hashes[site+file]){audit.errors.push(u.href);return r.abort();}
    const staged=readFileSync(join(stage,site,file));assert.equal(sha(staged),hashes[site+file],file);
    const body=file==='flight.js'&&candidate?candidate:staged;audit.assets[file]=sha(body);
    return r.fulfill({body,contentType:types[file.split('.').pop()]||'application/octet-stream'});
  });
  await page.addInitScript(()=>{
    localStorage.setItem('sc-quality','1');localStorage.setItem('sc-muted','1');window.keys=[];window.pins=[];window.manual=0;
    window.WebSocket=class {constructor(){window.pipe=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
      send(data){const d=JSON.parse(data);if(d.op==='start')window.cfg=d;if(d.op==='press')window.keys.push(d);if(d.op==='stop')window.cfg=null;if(d.op==='move'&&(d.x||d.y||d.z))window.manual++;}
      close(){this.readyState=3;}};
    // Observe only: capture the text stamps actually painted into the scope.
    const ctx=CanvasRenderingContext2D.prototype,{fillText,clearRect}=ctx;
    ctx.clearRect=function(...args){if(this.canvas.id==='scope')window.pins=[];return clearRect.apply(this,args)};
    ctx.fillText=function(text,x,y,...args){if(this.canvas.id==='scope')window.pins.push({text,x,y});return fillText.call(this,text,x,y,...args)};
  });
  await page.goto(origin);for(const id of quick?[2]:[2,5,10,24])await voyage(id);
  audit.webgl=await page.evaluate(()=>{const gl=document.getElementById('sky').getContext('webgl2'),e=gl.getExtension('WEBGL_debug_renderer_info');return {version:gl.getParameter(gl.VERSION),renderer:gl.getParameter(e?e.UNMASKED_RENDERER_WEBGL:gl.RENDERER),quality:localStorage.getItem('sc-quality'),float:!!gl.getExtension('EXT_color_buffer_float'),width:gl.drawingBufferWidth,height:gl.drawingBufferHeight};});
  for(const path of ['flight.js','hull/02.glb','hull/05.glb','hull/10.glb','hull/24.glb','hull/robot.json','hull/cabin.json','surface/Sky.hdr'])assert(audit.assets[path],path);
  assert.deepEqual(audit.errors,[]);assert(audit.webgl.float&&audit.webgl.quality==='1');audit.completed=true;console.log(audit.webgl);
}finally{
  proc.stdin.end();if(proc.exitCode===null)await once(proc,'exit');await browser?.close();rmSync(temp,{recursive:true,force:true,maxRetries:5});
  audit.exit=proc.exitCode;writeFileSync(join(out,'trace.json'),JSON.stringify(audit,null,2)+'\n');assert.equal(proc.exitCode,0);if(audit.errors.length)console.error(audit.errors);
}
