// Offline Stage-Q replay. No listener, live server, browser profile, save slot or mic.
// The only incoming frames are the real Bridge.Frame outputs saved by run.py.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync,mkdirSync,mkdtempSync,rmSync} from 'node:fs';
import {resolve,join} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=resolve(root,'Evidence/KeelMove');
const folder=join(out,'screens'),stage=resolve(root,'Evidence/Builds/Stage-Q'),site=join(stage,'Flight');
const json=p=>JSON.parse(readFileSync(p,'utf8')),hash=b=>createHash('sha256').update(b).digest('hex');
const manifest=json(join(stage,'flight-build.json'));
const before=json(join(out,'before.json')),after=json(join(out,'after.json'));
assert.equal(after.summary.failed,0);assert(before.summary.failed>0);
assert.equal(after.patch,hash(readFileSync(new URL('candidate.patch',import.meta.url))));
assert.deepEqual(Object.keys(before.hashes).filter(k=>before.hashes[k]!==after.hashes[k]),['Unity/Assets/Scripts/Session/GameSession.cs']);
const meta={kind:'Offline Stage-Q bundle, paired Bridge.Frame replay',bundle:manifest['flight.js'],patch:after.patch,files:{},frames:[],errors:[]};
mkdirSync(folder,{recursive:true});const tmp=mkdtempSync(join(out,'browser-'));
Object.assign(process.env,{TMP:tmp,TEMP:tmp,TMPDIR:tmp});
const {chromium}=await import('../../Playtest/node_modules/playwright-core/index.mjs');
let browser;
try {
 browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-sync',
        '--disable-gpu-shader-disk-cache','--no-first-run','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND']});
 meta.browser=browser.version();
 const context=await browser.newContext({viewport:{width:1366,height:768},deviceScaleFactor:1,permissions:[],offline:true,serviceWorkers:'block'});
 await context.route('**/*',async r=>{
  try{
   const url=new URL(r.request().url());assert.equal(url.origin,'https://keel.invalid');
   const file=decodeURIComponent(url.pathname.slice(1))||'index.html';assert(Object.hasOwn(manifest,file)&&!file.includes('..'));
   const body=readFileSync(join(site,file));assert.equal(hash(body),manifest[file],file);meta.files[file]=manifest[file];
   await r.fulfill({path:join(site,file)});
  }catch(e){meta.errors.push(String(e));await r.abort();}
 });
 const page=await context.newPage();
 page.on('pageerror',e=>meta.errors.push(e.message));page.on('websocket',()=>meta.errors.push('unexpected real socket'));
 page.on('console',m=>{if(m.type()==='error')meta.errors.push(m.text().slice(0,280));});
 await page.addInitScript(()=>{
  window.sent=[];
  window.WebSocket=class Tape {
   constructor(url){if(url!=='ws://keel.invalid/flight')throw Error('Unexpected endpoint');this.readyState=1;window.feed=p=>this.onmessage({data:JSON.stringify(p)});queueMicrotask(()=>this.onopen());}
   send(payload){window.sent.push(JSON.parse(payload));}
  };
 });
 await page.goto('https://keel.invalid/');await page.waitForSelector('#launch:enabled');
 await page.click('[data-design="5"]');await page.click('#menu .sound');
 assert.match(await page.innerText('#menu .quality'),/High/i);assert.match(await page.innerText('#menu .sound'),/off/i);
 const feed=p=>page.evaluate(x=>window.feed(x),p);
 const clear=()=>page.evaluate(()=>window.sent.splice(0));
 async function settle(){
  await page.evaluate(()=>new Promise(resolve=>{
   let n=0;const start=performance.now();function next(){if(++n>=7&&performance.now()-start>500)resolve();else requestAnimationFrame(next);}requestAnimationFrame(next);
  }));
 }
 async function frame(id,side,phase,p){
  await settle();
  const screen=await page.evaluate(()=>{
   const canvas=document.querySelector('#scope'),{width:w,height:h}=canvas;
   const a=canvas.getContext('2d').getImageData(0,0,w,h).data;
   const amber=i=>a[i]===255&&a[i+1]===173&&a[i+2]===120&&a[i+3]===255;
   // An 8x8 amber frame and dark 4x4 centre is the fixed repair socket marker,
   // unlike the movable text box above or beside it. Device pixel ratio = 1.
   const pins=[];
   for(let i=0;i<a.length;i+=4){if(!amber(i))continue;
    let ok=true;
    for(let y=0;y<8&&ok;y++)for(let x=0;x<8;x++)if(amber(i+4*(x+y*w))!==(x<2||x>=6||y<2||y>=6)){ok=false;break;}
    if(ok)pins.push([(i/4)%w+4,Math.floor(i/(4*w))+4]);
   }
   const text=id=>{const el=document.querySelector('#'+id);return el.getClientRects().length?el.innerText.replace(/\s+/g,' ').trim():'';};
   return {pins,berth:text('berth'),guide:text('guide'),meter:text('meterText'),width:w,height:h};
  });
  const h=p.world.people.find(h=>h.id===p.id),socket=p.world.holes.find(b=>b.ship===h.ship);
  const file=`${id}-${side}-${phase}.jpg`;
  const shot=await page.screenshot({path:join(folder,file),type:'jpeg',quality:96});
  const row={file,id,side,phase,...screen,frame:p.world.frame,x:h.x,site:socket.at.x,worker:socket.worker,digest:hash(shot)};
  console.log(file,screen.pins,screen.guide,screen.meter);meta.frames.push(row);
  assert.match(screen.berth,/Keel EVA/i);
  if(phase!=='use')assert.equal(screen.pins.length,1,'expected one orange repair pin');
  return row;
 }
 for(const [side,key] of [['left','a'],['right','d']]){
  const tape=run=>run.cases.find(c=>c.id==='camera.manual.'+side).tape;
  assert.deepEqual(tape(before)[2],tape(after)[2]);
  for(const [id,run] of [['before',before],['after',after]]){
   const p=tape(run);await clear();await page.click('#launch');
   await page.waitForFunction(()=>window.sent.some(e=>e.op==='start'),null,{timeout:75000});
   await feed(p[0]);await page.waitForSelector('#game:visible');await clear();
   await page.keyboard.press('6');assert.equal((await clear())[0]?.key,'belly');await feed(p[2]);
   const entry=await frame(id,side,'entry',p[2]);
   await page.keyboard.down(key);await feed(p[3]);await settle();await feed(p[4]);await page.keyboard.up(key);
   const held=await clear(),sign=side==='left'?-1:1;
   assert(held.length>=2&&held.slice(0,-1).every(e=>e.op==='move'&&e.x===sign&&e.y===0&&e.z===0));assert.equal(held.at(-1).x,0);
   await feed(p[5]);const step=await frame(id,side,'walk',p[5]);step.controls=held;
   assert.equal(p[5].world.frame-p[2].world.frame,15);
   const gap=r=>(r.pins[0][0]-r.width/2)*sign;
   assert(gap(entry)>0&&gap(step)>0&&(id==='after'?gap(step)<gap(entry):gap(step)>gap(entry)));
   assert.equal(/E\s+Patch Keel/i.test(step.guide),id==='after');
   await page.keyboard.press('e');assert.equal((await clear())[0]?.op,'lift');await feed(p[7]);
   const use=await frame(id,side,'use',p[7]);assert.equal(use.worker===p[7].id,id==='after');
   assert.equal(/deploying tool/i.test(use.meter),id==='after');
   await page.keyboard.press('Escape');await page.click('#leave');await page.waitForSelector('#menu:visible');
  }
 }
 assert.deepEqual(meta.errors,[]);assert.equal(meta.frames.length,12);meta.passed=true;
} finally {
 try{await browser?.close();}finally{rmSync(tmp,{recursive:true,force:true,maxRetries:5,retryDelay:150});}
 if(meta.errors.length)console.error(meta.errors.slice(0,6));
 writeFileSync(join(out,'visual.json'),JSON.stringify(meta,null,2)+'\n');
}
