// Invoked by check.py --stage-q, in the temporary folder holding the managed session frames.
// A real solo raid, then a separate isolated context replays the multi-actor C# recordings.
// The installed Stage-Q bundle, page, renderer, HUD, styles and assets are never rewritten.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {existsSync,mkdirSync,mkdtempSync,readFileSync,readdirSync,rmSync,writeFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import {createServer} from 'node:net';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

const root=fileURLToPath(new URL('../../',import.meta.url));
const load=createRequire(join(root,'Playtest/package.json'));
const {chromium}=load('playwright-core');
const stage=join(root,'Evidence/Builds/Stage-Q'),out=join(root,'Evidence/Placards/stage-q');
const host='127.0.0.1',port=39512,origin=`http://${host}:${port}`,socket=`ws://${host}:${port}/flight`;
const frames=readFileSync('frames.jsonl','utf8').trim().split(/\r?\n/).map(JSON.parse);
const manifest=JSON.parse(readFileSync(join(stage,'flight-build.json'),'utf8'));
const digest=body=>createHash('sha256').update(body).digest('hex');
const run={origin,started:new Date().toISOString(),result:'FAIL',build:{},live:[],replay:[],errors:[],closed:false};
const viewports=[{width:800,height:520},{width:960,height:600},{width:1280,height:800}];
const tags=['board','sidearm','repel','crew','below','switch','fallback','attack','repair','hatch','mutiny','redflag','keel','pressure','low','cabin'];
const exe=join(stage,'SolarCutthroats.exe');
for(const file of ['SolarCutthroats.exe','SolarCutthroats.dll','Flight/flight.js','Flight/index.html','Flight/style.css']){
 const hash=run.build[file]=digest(readFileSync(join(stage,file)));
 if(file.startsWith('Flight/'))assert.equal(hash,manifest[file.slice(7)]);
}
mkdirSync(out,{recursive:true});
let child,closed,browser,saves;
async function free(){
 const guard=createServer().listen({host,port,exclusive:true});await once(guard,'listening');
 await new Promise(resolve=>guard.close(resolve));
}
async function start(){
 await free(); // Never connect to a pre-existing listener.
 saves=mkdtempSync(join(out,'saves-'));assert.deepEqual(readdirSync(saves),[]);
 child=spawn(exe,['--no-browser','--port',String(port),'--saves',saves],{cwd:saves,windowsHide:true,stdio:['ignore','pipe','pipe']});
 run.hostPid=child.pid;
 closed=new Promise((resolve,reject)=>{child.once('exit',(status,signal)=>{run.exit={status,signal};resolve();});child.once('error',reject);});
 await new Promise((resolve,reject)=>{
  let log='';const timer=setTimeout(()=>reject(Error('Stage-Q startup timed out: '+log)),30000);
  for(const stream of [child.stdout,child.stderr])stream.on('data',chunk=>{
   log=(log+chunk).slice(-2000);
   if(log.includes('SOLAR CUTTHROATS   /   '+origin)){clearTimeout(timer);resolve();}
  });
  closed.then(()=>{clearTimeout(timer);reject(Error('Stage-Q stopped: '+log));},reject);
 });
 browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:[
  '--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader','--disable-background-networking','--disable-extensions',
  '--mute-audio','--disable-audio-input','--disable-audio-output','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']});
 run.chrome=browser.version();
}
async function stop(){
 try{await browser?.close();}finally{
  if(child?.pid&&!run.exit)child.kill();
  await closed;
  if(saves){rmSync(saves,{recursive:true,maxRetries:4});run.removedSaves=!existsSync(saves);}
  await free();run.closed=!!run.exit&&run.removedSaves;
 }
}
function watchCanvas(){
 const proto=CanvasRenderingContext2D.prototype;
 window.__ink={sequence:0,rects:[],text:[],transitions:[]};
 for(const name of ['clearRect','fillRect','fillText']){
  const draw=proto[name];
  proto[name]=function(...args){
   if(this.canvas.id==='scope'){
    const log=window.__ink;
    if(name==='clearRect'){log.rects=[];log.text=[];log.sequence++;}
    else if(name==='fillRect')log.rects.push({rect:args,tint:this.fillStyle});
    else {
     log.text.push({label:args[0],x:args[1],y:args[2],width:this.measureText(args[0]).width,tint:this.fillStyle});
     if(args[0].startsWith('› ')){
      const strip=document.getElementById('readiness').textContent.split('  /  ').slice(0,2).join('  ');
      const key=args[0]+' | '+strip;
      if(log.transitions.at(-1)?.key!==key)log.transitions.push({at:performance.now(),key,sequence:log.sequence});
     }
    }
   }
   return draw.apply(this,args);
  };
 }
}
async function open(viewport,replay){
 const context=await browser.newContext({viewport,permissions:[],serviceWorkers:'block',deviceScaleFactor:1});
 await context.route('**/*',route=>{
  const url=new URL(route.request().url());
  if(url.origin===origin&&!run.exit)return route.continue();
  run.errors.push('blocked unexpected request '+url.origin);return route.abort();
 });
 const page=await context.newPage();page.setDefaultTimeout(15000);
 const error=e=>run.errors.push(String(e).slice(0,500));
 page.on('pageerror',error);page.on('console',e=>{if(e.type()==='error')error(e.text());});
 page.on('response',res=>{if(res.status()>=400)error(`${res.status()} ${new URL(res.url()).pathname}`);});
 await page.addInitScript(watchCanvas);
 let stream,latest,started=false;
 if(replay){
  // No network peer and no forged game actions. Replay only real Probe.cs sessions locally.
  await page.routeWebSocket(socket,route=>{
   stream=route;route.onMessage(data=>{
    if(typeof data!=='string')return error('unexpected microphone data');
    const cmd=JSON.parse(data);
    if(cmd.op==='start'){assert.equal(cmd.mode,'solo');started=true;route.send(JSON.stringify(replay.packet));}
   });
  });
 }else page.on('websocket',ws=>{
  assert.equal(ws.url(),socket);
  ws.on('framereceived',({payload})=>{if(typeof payload==='string')latest=JSON.parse(payload);});
  ws.on('framesent',({payload})=>{
   if(typeof payload!=='string')return error('unexpected microphone data');
   const cmd=JSON.parse(payload);
   if(cmd.op==='start'){assert.equal(cmd.mode,'solo');run.solo=true;}
  });
 });
 const bundle=page.waitForResponse(origin+'/flight.js');await page.goto(origin+'/');
 assert.equal(digest(await (await bundle).body()),manifest['flight.js']);
 await page.waitForSelector('#launch:enabled');await page.click('#menu .sound');await page.locator('#menu .quality').dblclick({delay:80});
 assert.match(await page.innerText('#menu .sound'),/off/i);assert.match(await page.innerText('#menu .quality'),/lean/i);
 await page.click('[data-mode="solo"]');await page.click('[data-design="2"]');await page.click('[data-raid="1"]');
 await page.fill('#callsign','Beacon');await page.click('#launch');
 await page.waitForSelector('#game:visible',{timeout:80000});await page.evaluate(()=>document.fonts.ready);
 if(replay)assert(started&&stream);else assert(run.solo&&latest?.world&&!latest.online);
 return {page,context,send:frame=>stream.send(JSON.stringify(frame.packet)),current:()=>latest};
}
function inspect(){
 const ink=window.__ink,scope=document.getElementById('scope'),ctx=scope.getContext('2d');
 const masks=[...document.querySelectorAll('#hud > :not([hidden])')].map(el=>({id:el.id,...el.getBoundingClientRect().toJSON()})).filter(m=>m.width&&m.height);
 const errors=[],bounds=[];
 const overlaps=([x,y,w,h],b)=>x<b.x+b.width&&b.x<x+w&&y<b.y+b.height&&b.y<y+h;
 for(const {rect} of ink.rects){
  const [x,y,w,h]=rect;
  if(x<0||y<0||x+w>innerWidth||y+h>innerHeight)errors.push('clipped mark');
  for(const m of masks)if(overlaps(rect,m))errors.push('overlap with '+m.id);
 }
 for(const {label,x,y,width,tint} of ink.text){
  const plate=ink.rects.find(({rect:[l,t,w,h]})=>h>=20&&x===l+w/2+1&&y===t+h/2);
  if(!plate||width>plate.rect[2]-16)errors.push('unfitted caption '+label);
  else bounds.push({label,tint,box:plate.rect});
 }
 const corners=ink.rects.filter(({tint,rect:[,,w,h]})=>tint==='#ffce81'&&(w===8&&h===2||h===8&&w===2));
 for(const {rect:[x,y,w,h]} of corners){
  const rgba=ctx.getImageData(x+Math.floor(w/2),y+Math.floor(h/2),1,1).data;
  if(rgba.join()!=='255,206,129,255')errors.push('missing gold pixels');
 }
 const read=id=>document.getElementById(id).textContent.trim();
 const pressure=document.querySelector('#gauges .scale:nth-child(2) span');
 if(!pressure?.getClientRects().length)errors.push('no pressure');
 const hardware=()=>{const gl=document.querySelector('#sky').getContext('webgl2');return gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);};
 return {width:innerWidth,height:innerHeight,berth:read('berth'),readiness:read('readiness'),pressure:pressure?.textContent,
  heading:document.querySelector('#tray').hidden?'':read('sheet'),calls:Number(document.querySelector('#sky').dataset.calls),renderer:hardware(),
  marks:bounds,corners:corners.map(c=>c.rect),errors};
}
async function capture(page,tag,packet,visible,mode,photo=true){
 const row=await page.evaluate(inspect);row.tag=tag;row.frame=packet.world.frame;row.foe=packet.ui.foe;row.pick=packet.ui.pick;
 run[mode].push(row);
 if(photo){row.photo=`${mode}-${tag}-${row.width}x${row.height}.png`;await page.screenshot({path:join(out,row.photo)});}
 assert.deepEqual(row.errors,[],`${tag} ${row.width}: ${row.errors}`);assert(row.calls>0);
 const gold=row.marks.filter(m=>m.tint==='#ffce81');
 assert.equal(row.corners.length,visible?8:0,`${tag} ${row.width}: ${JSON.stringify(row)}`);
 assert.equal(gold.length,visible?1:0,tag);
 if(visible){
  const [name,hp]=packet.ui.duel.split(/\s*\/\s*/);
  assert.equal(gold[0].label,`› ${name}  ${hp}`);
  // A walking bot's range changes between packets. Require its ID and HP, plus exact range on replay.
  assert(row.readiness.startsWith(mode==='live'?`${name}  /  ${hp}  /  `:packet.ui.duel));
 }
 const own=packet.world.people.find(p=>p.id===packet.id),ship=packet.world.ships.find(s=>s.id===own.ship);
 if(mode==='replay')assert.equal(row.pressure,`${Math.ceil(ship.air)}% / ${Math.ceil(ship.pressure)} kPa`);
 if(tag==='board')assert(row.marks.some(m=>m.label==='FILLING  3 s'));
 if(tag==='repair')assert(row.marks.some(m=>m.label==='ENGAGING'));
 if(tag==='low')assert.equal(row.marks.filter(m=>m.label==='LEAK').length,2);
 if(tag==='mutiny'&&row.width>=960)assert(row.marks.some(m=>m.tint==='#ff8469'&&m.label==='P3 Rook  160 HP'));
 if(tag==='redflag'||tag==='keel')assert(row.marks.some(m=>m.label==='LEAK'));
 if(tag==='crew'||tag==='mutiny'||tag==='redflag')assert.match(row.heading,/crew/i);
 console.log(mode,tag,row.width,row.marks.map(m=>m.label).join(' | '),row.pressure);
 return row;
}
async function live(viewport){
 const {page,context,current}=await open(viewport);
 const see=(sel,re)=>page.locator(sel).filter({hasText:re}).waitFor({state:'visible'});
 const press=key=>page.keyboard.press(key);
 await see('#berth',/helm/i);await press('k');await page.click('#choices [data-key="area:4"]');await see('#sector',/ion drive/i);await press('k');
 await press('Space');await see('#detail',/disabled/i);await press('Enter');
 await page.waitForFunction(()=>parseFloat(document.getElementById('dist').textContent)<62);
 await press('b');await see('#berth',/boarding/i);await press('j');await see('#sheet',/crew/i);
 await page.waitForFunction(()=>window.__ink.text.some(m=>m.label.startsWith('› B')&&m.label.endsWith(' HP')));
 const before=current(),self=before.world.people.find(p=>p.id===before.id);
 const target=before.world.people.find(p=>p.ship===self.aboard&&p.rank===2).id;assert(target<0);
 const selected=page.locator(`#choices [data-key="pick:${target}"]`);
 await selected.click();
 await page.waitForFunction(id=>document.querySelector(`#choices [data-key="pick:${id}"].on`)&&window.__ink.text.some(m=>m.label.startsWith(`› B${-id} `)),target);
 await selected.evaluate(el=>el.scrollIntoView({block:'center'}));
 const chosen=current();assert.equal(chosen.ui.foe,target);assert.equal(chosen.ui.pick,target);
 const prior=chosen.world.people.find(p=>p.id===target).hp;
 await capture(page,'raid',chosen,true,'live');
 await press('f');await page.waitForFunction(({id,hp})=>{
  const label=window.__ink.text.find(m=>m.label.startsWith(`› B${-id} `))?.label;
  if(!label||parseInt(label.split('  ').at(-1))>=hp)return false;
  return document.getElementById('readiness').textContent.startsWith(label.slice(2).replace('  ','  /  '));
 },{id:target,hp:prior},{timeout:2500});
 const after=current();assert.equal(after.ui.foe,target);assert(after.world.people.find(p=>p.id===target).hp<prior);
 await selected.evaluate(el=>el.scrollIntoView({block:'center'}));
 const strike=await capture(page,'strike',after,true,'live');
 strike.transitions=await page.evaluate(()=>window.__ink.transitions);
 await press('Escape');await page.click('#leave');await page.waitForSelector('#menu:visible');await context.close();
}
async function replay(){
 const {page,context,send}=await open(viewports[0],frames[0]);
 for(const viewport of viewports){
  await page.setViewportSize(viewport);
  for(const tag of tags){
   const frame=frames.find(f=>f.width===viewport.width&&f.tag===tag);assert(frame,tag);
   const stamp=await page.evaluate(()=>({seq:window.__ink.sequence,time:performance.now()}));send(frame);
   const {ui,world,id}=frame.packet;
   const ship=world.ships.find(s=>s.id===world.people.find(p=>p.id===id).ship);
   // Let the 80ms HUD refresh and the actor/camera interpolators settle, even on fast GPUs.
   await page.waitForFunction(({seq,time,duel,room,tab,pressure})=>{
    if(performance.now()-time<410||window.__ink.sequence<seq+4||!document.querySelector('#berth').textContent.includes(room))return false;
    return document.querySelector('#readiness').textContent.startsWith(duel)&&document.querySelector('#tray').hidden===(tab===0)
      &&document.querySelector('#gauges .scale:nth-child(2) span')?.textContent===pressure;
   },{...stamp,duel:ui.duel,room:ui.roomName,tab:ui.tab,pressure:`${Math.ceil(ship.air)}% / ${Math.ceil(ship.pressure)} kPa`},{timeout:4000});
   if(ui.tab===5&&ui.foe===ui.pick)await page.locator(`#choices [data-key="pick:${ui.foe}"]`).scrollIntoViewIfNeeded();
   await capture(page,tag,frame.packet,frame.visible,'replay',['board','mutiny','redflag','cabin','low','pressure','keel'].includes(tag));
  }
 }
 await context.close();
}
try{
 await start();
 for(const view of [viewports[0],viewports[2]])await live(view);
 await replay();
 assert.equal(run.live.length,4);assert.equal(run.replay.length,tags.length*viewports.length);
 assert.deepEqual(run.errors,[]);run.result='PASS';
}catch(error){
 run.errors.push(String(error.stack||error));console.error(error);
 for(const ctx of browser?.contexts()??[])for(const page of ctx.pages()){
  console.error((await page.locator('body').innerText().catch(()=>'' )).slice(0,1800));
  await page.screenshot({path:join(process.cwd(),'fault.png'),timeout:5000}).catch(()=>{});
 }
}finally{
 try{await stop();}catch(e){run.errors.push(String(e));}
 if(!run.closed||run.errors.length||run.result!=='PASS'){run.result='FAIL';process.exitCode=1;}
 run.ended=new Date().toISOString();writeFileSync(join(out,'run.json'),JSON.stringify(run,null,2)+'\n');
 console.log('Stage-Q',run.result,'live',run.live.length,'C# replay',run.replay.length,'host and saves removed',run.closed);
}
