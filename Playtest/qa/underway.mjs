// A silent live take of the frozen Stage-M player. No game changes, clock overrides or packet access.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
import { spawn, execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { once } from 'node:events';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { appendFile } from 'node:fs/promises';
import { join } from 'node:path';
import { createInterface } from 'node:readline';
import { setTimeout as wait } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../../', import.meta.url));
const stage = join(root,'Evidence/Builds/Stage-M');
const evidence = join(root,'Evidence/Underway');
const site = join(stage,'Flight'), hostFile = 'SolarCutthroats.dll';
const url = 'http://127.0.0.1:39478';
const sha = file => createHash('sha256').update(readFileSync(join(stage,file))).digest('hex');
const manifest = JSON.parse(readFileSync(join(stage,'flight-build.json')));
for (const [file,digest] of Object.entries(manifest)) assert.equal(sha('Flight/'+file), digest, file);
const source = Object.fromEntries([hostFile,'Flight/flight.js','flight-build.json'].map(f=>[f,sha(f)]));
const viewport = {width:1920,height:1080};
const design = Number(process.argv[2] || 24);
assert([2,5,10,24].includes(design) && process.argv.length<=3);
mkdirSync(evidence,{recursive:true});
const run = mkdtempSync(join(evidence,'take-'));
const temp = mkdtempSync(join(run,'work-'));
const saves = mkdtempSync(join(temp,'solo-'));
process.env.TEMP = process.env.TMP = process.env.TMPDIR = temp;
const take = {stage:'Stage-M',source,verifiedFiles:Object.keys(manifest).length,mode:'Solo / Raid',design,viewport,inputs:[],errors:[]};
console.log('Recording:',run);
let host, browser, page, recording, start;
function error(e){ take.errors.push(String(e).slice(0,240)); }

async function open(){
  host = spawn('dotnet',[join(stage,hostFile),'--site',site,'--no-browser','--port','39478','--saves',saves],
               {cwd:temp,windowsHide:true,stdio:['ignore','pipe','inherit']});
  // A busy port means abort. Never probe the process that happens to own a URL.
  await new Promise((resolve,reject)=>{
    const timer = setTimeout(()=>reject(Error('No local startup banner')),15000);
    host.once('error',reject);
    host.once('exit',code=>{clearTimeout(timer); reject(Error('Private host exited '+code));});
    createInterface({input:host.stdout}).on('line',line=>{
      if (line.trim() === 'SOLAR CUTTHROATS   /   '+url) {clearTimeout(timer);resolve();}
    });
  });
  browser = await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--no-proxy-server','--disable-component-update',
      '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--mute-audio','--enable-webgl',
      '--disable-background-timer-throttling','--disable-renderer-backgrounding','--ignore-gpu-blocklist']});
  const context = await browser.newContext({viewport, permissions:[], serviceWorkers:'block',acceptDownloads:false});
  await context.route('**/*',route=>{
    if(new URL(route.request().url()).origin===url && host.exitCode===null) return route.continue();
    error('Blocked non-player request');return route.abort();
  });
  page = await context.newPage();
  page.setDefaultTimeout(12000);
  page.on('pageerror',error);
  page.on('response',r=>{if(!r.ok()) error(`${r.status()} ${new URL(r.url()).pathname}`);});
  page.on('console',msg=>{if(msg.type()==='error') error(msg.text());});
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
  // Compile the boarding deck, sparks and cloth shaders by playing a short, separate practice raid.
  await launch();
  await press('k'); await page.locator('[data-key="area:4"]').click();
  await page.waitForFunction(()=>document.querySelector('#sector').textContent.includes('Ion drive'));
  await press('k'); await wait(260); await press('Space');
  await page.waitForFunction(()=>/disabled/i.test(document.querySelector('#detail').textContent));
  await press('Enter');
  await page.waitForFunction(()=>parseFloat(document.querySelector('#dist').textContent)<59);
  await press('b');await wait(920);await press('Space');await wait(600);
  await press('Escape'); await page.click('#leave');await page.waitForSelector('#menu');
  await wait(500);await launch();
  await page.waitForFunction(()=>document.querySelector('#sector').textContent.includes('Hull'));
  await page.keyboard.press('F2');
  await page.waitForSelector('#hud[hidden]',{state:'attached'});
  await page.mouse.move(880,560);
  await page.mouse.wheel(0,-340);
  await orbit(-298,-137,720);
  await wait(850);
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
  // Clear Anchorage on the same heading during the hardware-encoder leader.
  start=performance.now();
  await until(430);await press('w',1250);
  await until(2800);await press('s',918);
  await until(3830);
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
async function raid(){
  await until(140);
  await Promise.all([orbit(252,81,5280),(async()=>{
    await until(1550);await press('d',199);
    await until(5580);await press('f');
  })()]);
  await until(6840); await press('f');
  await until(7250); await press('4');
  await until(7750); await press('x');
  await until(8410); await press('Space');
  await until(10600); await press('y');
  await until(10900); await press('1');
  await until(11400); await press('Enter');
  await until(12100);
  if(!/disabled/i.test(await text('detail')))await press('f');
  await orbit(-218,18,1740);
  await until(14400);await press('y');
  await orbit(119,-16,3720);
  while(performance.now()-start<27400){
    if(/disabled/i.test(await text('detail'))&&parseFloat(await text('dist'))<57)break;
    await wait(160);
  }
  if(/disabled/i.test(await text('detail'))&&parseFloat(await text('dist'))<64){
    await wait(900);await press('b');
    await wait(620);await press('s',240);
    for(let i=0;i<6;i++){
      if(/terms/i.test(await text('primary')))break;
      await press(i%2?'f':'Space');await wait(890);
    }
    await wait(600);
  }
  await until(21100);
}

try {
  await open();await roll();await raid();const src=await cut();
  const probe=JSON.parse(execFileSync('ffprobe',['-v','error','-show_entries','packet=pts_time','-of','json',src]));
  const pts=probe.packets.map(p=>+p.pts_time).sort((a,b)=>a-b);
  take.sourcePts=pts.filter(t=>t>=take.leaderMs/1000);
  const delta = pts.slice(1).map((t,i)=>[t,t-pts[i]]);
  console.log('Source PTS gaps over 52 ms',delta.filter(([_,d])=>d>.052));
  // Do not resample to a nominal frame rate. Preserve every packet's elapsed time, including any stalls.
  execFileSync('ffmpeg',['-nostdin','-v','error','-xerror','-i',src,'-ss',String(take.leaderMs/1000),
    '-map','0:v:0','-an','-vf','scale=out_range=tv,format=yuv420p','-c:v','libx264','-crf','16','-preset','fast',
    '-enc_time_base','1/30000','-fps_mode','passthrough','-movflags','+faststart',join(run,'Underway.mp4')],{stdio:'inherit'});
  assert.deepEqual(take.errors,[]);
} catch(e){error(e);throw e;}
finally {
  try {await browser?.close();} finally {
    if(host?.pid && host.exitCode===null && host.signalCode===null){
      const stopped=once(host,'exit');host.kill();await stopped;
    }
    rmSync(temp,{recursive:true,force:true,maxRetries:4,retryDelay:250});
    writeFileSync(join(run,'take.json'),JSON.stringify(take,null,2)+'\n');
  }
}
