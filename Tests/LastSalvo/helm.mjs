// Solo capture only. All play goes through the packaged game's regular keyboard and mouse input.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { appendFile } from 'node:fs/promises';
import { join } from 'node:path';
import { setTimeout as wait } from 'node:timers/promises';

assert.equal(process.env.OWNED_TAKE,'Flight-04.2','Use film.py with an isolated retail copy');
const url='http://127.0.0.1:39494', design=Number(process.argv[2]), practice=process.argv[3]==='practice';
assert([2,5,10,24].includes(design));
const temp=process.cwd(), run=join(temp,'captures');
mkdirSync(run);
const viewport={width:1920,height:1080};
const take={stage:process.env.OWNED_TAKE,mode:'Solo / Raid',design,viewport,practice,inputs:[],errors:[],marks:[],world:[],events:[]};
let browser,page,recording,start,lastSignal=0,watching=false;
function error(e){ take.errors.push(String(e).slice(0,240)); }

// Read-only corroboration: whitelist game fields. Never record a launch payload or credentials.
function observe(socket){
  socket.on('framereceived',({payload})=>{
    if(!watching||typeof payload!=='string')return;
    const {world:w,ui:u,id}=JSON.parse(payload);
    if(!w||!u)return;
    const you=w.people.find(p=>p.id===id), own=w.ships.find(s=>s.id===you?.ship);
    const enemy=w.ships.find(s=>s.id!==own?.id);
    if(!own||!enemy)return;
    const ms=Math.round(performance.now()-start);
    const wounds=w.holes.filter(b=>b.ship===enemy.id).map(b=>[b.id,b.zone,b.loss]);
    const bolts=w.shots.filter(b=>b.owner===own.id).map(b=>[b.id,b.kind,b.target,b.area]);
    take.world.push({ms,t:w.frame,hand:id,ship:own.id,design:own.design,station:u.roomName,
      zone:u.zone,ammo:own.ammo,lock:u.locked,enemy:enemy.id,rival:enemy.design,
      hull:enemy.hull,mode:enemy.mode,distance:Math.round(u.distance*10)/10,wounds,bolts});
    for(const {frame,id,ship,who,text,kind} of w.events)if(id>lastSignal){
      lastSignal=id;take.events.push({ms,frame,id,ship,who,text,kind});
    }
  });
}

async function open(){
  browser = await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER,
    args:['--disable-background-networking','--no-proxy-server','--disable-component-update',
      '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--mute-audio','--enable-webgl',
      '--disable-background-timer-throttling','--disable-renderer-backgrounding','--ignore-gpu-blocklist']});
  const context = await browser.newContext({viewport, permissions:[], serviceWorkers:'block',acceptDownloads:false});
  await context.route('**/*',route=>{
    if(new URL(route.request().url()).origin===url) return route.continue();
    error('Blocked non-player request');return route.abort();
  });
  page = await context.newPage();
  page.setDefaultTimeout(12000);
  page.on('pageerror',error);
  page.on('response',r=>{if(!r.ok()) error(`${r.status()} ${new URL(r.url()).pathname}`);});
  page.on('console',msg=>{if(msg.type()==='error') error(msg.text());});
  page.on('websocket',observe);
  await page.goto(url+'/');
  await page.waitForSelector('#launch:enabled');
  await page.click('#menu .sound');
  assert.match(await page.innerText('#menu .sound'), /sound off/i);
  await page.click('#menu .quality');
  take.quality = await page.innerText('#menu .quality');
  assert.match(take.quality,/cinema/i);
  await page.click('[data-mode="solo"]');
  await page.click(`[data-design="${design}"]`);
  await page.click('[data-raid="1"]');
  const launch=async()=>{
    await page.click('#launch');
    await page.waitForFunction(()=>!document.querySelector('#game').hidden && document.querySelector('#sky').dataset.craft
      && document.querySelector('#berth').textContent.includes('Helm'),null,{timeout:70000});
  };
  await launch();
  await page.waitForFunction(()=>/Hull/.test(document.querySelector('#sector').textContent));
  await page.keyboard.press('F2');
  await page.waitForSelector('#hud[hidden]',{state:'attached'});
  await page.mouse.move(880,560);
  await page.mouse.wheel(0,-270);
}

// Canvas captureStream is video-only: no microphone, desktop, tab sharing or drawing into the game.
async function roll(){
  recording = await page.evaluateHandle(()=>{
    const canvas=document.querySelector('#sky'), gl=canvas.getContext('webgl2');
    const mimeType=['video/mp4;codecs=avc1.64002a','video/mp4;codecs=avc1.4d002a','video/mp4;codecs=avc1.42002a',
      'video/webm;codecs=vp9'].find(v=>MediaRecorder.isTypeSupported(v));
    const stream=canvas.captureStream(60);
    const recorder=new MediaRecorder(stream,{mimeType,videoBitsPerSecond:34000000});
    const chunks=[],hud=[],errors=[];
    recorder.ondataavailable=e=>{if(e.data.size)chunks.push(e.data);};
    recorder.onerror=e=>errors.push(e.error.message);
    const capture={canvas:[canvas.width,canvas.height],audioTracks:stream.getAudioTracks().length,
      renderer:gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL),
      mimeType,requestedFps:60,browser:navigator.userAgent};
    const started=performance.now();
    function read(){
      const $=id=>document.getElementById(id);
      const row={ms:Math.round(performance.now()-started),clean:$('hud').hidden && $('scope').hidden && !$('game').hidden && $('pause').hidden};
      for (const id of ['ownName','target','dist','bearing','detail','berth','speeds','readiness','primary','secondary','sector','alarm','health'])
        row[id]=$(id).textContent.trim().replace(/\s+/g,' ');
      row.log=Array.from($('log').children,n=>n.textContent).join(' | ');
      hud.push(row);
    }
    recorder.start(1000); read();
    const timer=setInterval(read,120);
    return {capture,hud,errors,chunks,recorder,started,timer,stream};
  });
  // Allow for first-visit shader compilation. Keep the leader entirely before the first input.
  await wait(1120);
  take.leaderMs=await recording.evaluate(r=>Math.round(performance.now()-r.started));
  for(const event of take.inputs)event.ms-=take.leaderMs;
  start = performance.now();
  take.capture=await recording.evaluate(r=>r.capture);
  console.log(take.capture);
}
async function cut(){
  const data=await recording.evaluate(async r=>{
    const elapsedMs=Math.round(performance.now()-r.started);
    clearInterval(r.timer);
    await new Promise(resolve=>{r.recorder.onstop=resolve; r.recorder.stop();});
    r.stream.getTracks().forEach(track=>track.stop());
    r.blob=new Blob(r.chunks,{type:r.capture.mimeType});
    return {elapsedMs,bytes:r.blob.size,hud:r.hud,errors:r.errors};
  });
  take.elapsedMs=data.elapsedMs-take.leaderMs;
  take.hud=data.hud.filter(h=>h.ms>=take.leaderMs).map(h=>({...h,ms:h.ms-take.leaderMs}));
  take.errors.push(...data.errors);
  const src=join(temp,'canvas.'+(take.capture.mimeType.includes('mp4')?'mp4':'webm'));
  const size=1024*1024;
  for(let pos=0;pos<data.bytes;pos+=size){
    const chunk=await recording.evaluate(async(r,[a,b])=>{
      const reader=new FileReader();
      return new Promise((resolve,reject)=>{
        reader.onerror=reject;reader.onload=()=>resolve(reader.result.split(',')[1]);reader.readAsDataURL(r.blob.slice(a,b));
      });
    },[pos,pos+size]);
    await appendFile(src,Buffer.from(chunk,'base64'));
  }
  await recording.dispose();
  console.log('Elapsed',take.elapsedMs,'ms;',data.bytes,'bytes');
  for (const [i,h] of take.hud.entries()) if(i%8===0||h.log!==take.hud[i-1]?.log)
    console.log(h.ms,h.dist,h.bearing,h.speeds,h.berth,h.detail,h.log);
  return src;
}
function input(action){if(start) take.inputs.push({ms:Math.round(performance.now()-start),action});}
async function press(key,duration=87){
  assert(!/^v$/i.test(key));input('down '+key);await page.keyboard.down(key);await wait(duration);
  await page.keyboard.up(key);input('up '+key);
}
async function orbit(dx,dy,duration){
  const x=860,y=550;
  await page.mouse.move(x,y);await page.mouse.down({button:'right'});input(`orbit ${dx} ${dy}`);
  const t=performance.now();
  for(;;){
    const phase=Math.min(1,(performance.now()-t)/duration),k=(1-Math.cos(Math.PI*phase))/2;
    await page.mouse.move(Math.round(x+dx*k),Math.round(y+dy*k));
    if(phase===1)break;
  }
  await page.mouse.up({button:'right'}); input('release orbit');
}
const text = id=>page.locator('#'+id).textContent();
const until = (ms)=>wait(Math.max(0,start+ms-performance.now()));

async function cue(label){
  const view=await page.evaluate(()=>['target','dist','bearing','detail','berth','readiness','sector','primary','alarm','log']
    .map(id=>document.getElementById(id).textContent.trim().replace(/\s+/g,' ')));
  const ms=Math.round(performance.now()-start);
  take.marks.push({ms,label,view});
  console.log(ms,label,view.join(' | '));
  if(practice)await page.screenshot({path:join(run,`${String(take.marks.length).padStart(2,'0')}-${label}.jpg`),quality:87});
}
async function check(id,pattern,timeout=6000){
  await page.waitForFunction(([id,pattern])=>new RegExp(pattern,'i').test(document.getElementById(id).textContent),
    [id,pattern.source],{timeout});
}
async function cycle(count){for(let i=0;i<count;i++){await press('z',68);await wait(78);}}
async function raid(){
  if(practice)start=performance.now();
  watching=true;
  await orbit(34,-18,1150);await cue('opening');
  await press('Space');
  await orbit(-177,-12,1700);await cue('salvo');
  await press('y');await wait(300);await press('Enter');
  await page.waitForFunction(()=>parseFloat(document.querySelector('#dist').textContent)<119,null,{timeout:7000});
  // The autopilot stops at 100 m from a sailing foe. Take the wheel to close for a broadside.
  await press('w',810);
  await page.waitForFunction(()=>parseFloat(document.querySelector('#dist').textContent)<77,null,{timeout:2300});
  await press('c');await cue('approach');
  const facing=await text('bearing');
  const degrees=(/port/i.test(facing)?-1:1)*parseFloat(facing.replace(/[^0-9]+/g,''));
  await press('a',Math.max(140,(110-(degrees||0))/(design===10?.79:.99)*Math.PI*1000/180));
  await wait(490);await cue('turn');
  await cycle(4);await press('4');await check('sector',/Fore curtain/);await wait(380);
  await cue('rig');
  const gun=performance.now()-start;
  await press('Space');await until(gun+1250);await cue('torn');
  await press('1');await cycle(3);await check('sector',/Hull/);
  await until(gun+3000);await press('4');
  for(let i=0;i<2;i++){
    const clock=gun+3800*(i+1);
    await until(clock);await press('Space');await until(clock+1150);await cue('hit'+(i+1));
  }
  // Ease out of the gun while the barrel cools. Frame both hulls before returning to the post.
  const broad=await text('bearing'), yaw=(/port/i.test(broad)?-1:1)*parseFloat(broad.replace(/[^0-9]+/g,''));
  const dx=Math.round(((yaw||0)+26-(88-143*.26))/.26);
  await press('y');await orbit(dx,-53,210);await press('1');
  await orbit(32,26,1140);await cue('return');
  await press('4');await check('berth',/Starboard 1/);
  await until(gun+10700);await press('x');
  await until(gun+11400);await press('Space');await wait(93);await press('1');
  await cue('finisher');await wait(490);await cue('impact');
  await wait(380);await cue('smoke');
  await orbit(13,-8,1410);await cue('split');
  await orbit(-25,28,2940);await cue('wreck');
  watching=false;
}

try {
  await open();
  if(!practice)await roll();
  await raid();
  if(!practice){
    const src=await cut();
    const probe=JSON.parse(execFileSync('ffprobe',['-v','error','-show_entries','packet=pts_time','-of','json',src]));
    const pts=probe.packets.map(p=>+p.pts_time).sort((a,b)=>a-b);
    take.sourcePts=pts.filter(t=>t>=take.leaderMs/1000);
    const delta = pts.slice(1).map((t,i)=>[t,t-pts[i]]);
    console.log('Source PTS gaps over 52 ms',delta.filter(([_,d])=>d>.052));
    // Do not resample to a nominal frame rate. Preserve every packet's elapsed time, including any stalls.
    execFileSync('ffmpeg',['-nostdin','-v','error','-xerror','-i',src,'-ss',String(take.leaderMs/1000),
      '-map','0:v:0','-an','-vf','scale=out_range=tv,format=yuv420p','-c:v','libx264','-crf','16','-preset','fast',
      '-enc_time_base','1/30000','-fps_mode','passthrough','-movflags','+faststart',join(run,'Last-Salvo.mp4')],{stdio:'inherit'});
  }
  assert.deepEqual(take.errors,[]);
} catch(e){error(e);throw e;}
finally {
  watching=false;
  try {await browser?.close();} finally {
    writeFileSync(join(run,'take.json'),JSON.stringify(take,null,2)+'\n',{flag:'wx'});
  }
}
