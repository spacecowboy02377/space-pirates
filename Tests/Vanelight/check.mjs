// Run via run.py in a fresh stage. Real Flight input and HUD; local pipes in place of sockets.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createHash} from 'node:crypto';
import {readFileSync as read, writeFileSync as write,realpathSync} from 'node:fs';
import {createRequire} from 'node:module';
import {join,relative,resolve} from 'node:path';
import {createInterface} from 'node:readline';
import {once} from 'node:events';
import {guides,follow,compact,station} from './eyes.mjs';

const [root,out,dll,mode]=process.argv.slice(2), proof=mode==='proof';
const play=join(root,'Playtest'), src=resolve('Playtest/src');
const load=createRequire(join(play,'package.json')), {chromium}=load('playwright-core'), {build}=load('esbuild');
const origin='http://127.0.0.1:39788', art=realpathSync(join(root,'Evidence/Builds/Stage-P/Flight'));
const sha=b=>createHash('sha256').update(b).digest('hex');
const errors=[],failures=[],trace=[],assets={},shots={},trials=[];
const expect=(condition,msg)=>{if(!condition)failures.push(msg);};
const bundle=await build({absWorkingDir:src,entryPoints:['flight.js'],nodePaths:[join(play,'node_modules')],
 bundle:true,format:'esm',target:'chrome110',write:false,plugins:[{name:'offline',setup(b){
  // No platform audio devices, voice code, music or player storage.
  b.onLoad({filter:/[/\\]audio\.js$/},()=>({contents:'export class Foley {begin(){} start(){} end(){} setMute(){} update(){} release(){} play(){}}'}));
  if(!proof)b.onLoad({filter:/[/\\]stage\.js$/},()=>({contents:'export class Ocean {prepare(){} reset(){} snapshot(){} draw(){} resize(){}}'}));
 }}]});
const script=Buffer.from(bundle.outputFiles[0].contents);
const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:[
 '--disable-background-networking','--disable-component-update','--disable-sync','--disable-breakpad','--no-first-run',
 '--disable-audio-input','--mute-audio','--host-resolver-rules=MAP * ~NOTFOUND','--disable-gpu-shader-disk-cache',
 '--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--enable-webgl','--ignore-gpu-blocklist']});
const sim=spawn('dotnet',[dll],{stdio:['pipe','pipe','inherit'],windowsHide:true});
const closed=once(sim,'close');
const lines=createInterface({input:sim.stdout})[Symbol.asyncIterator]();
async function request(cmd){
 sim.stdin.write(JSON.stringify(cmd)+'\n');const line=await lines.next();assert(!line.done,'C# stopped');return JSON.parse(line.value);
}
const packet=(seed,keys,ticks)=>request({op:seed!=null?'new':'advance',seed:seed??0,design:2,ticks,keys});
let page,adapter;
async function setup(){
 const context=await browser.newContext({viewport:{width:1280,height:720},deviceScaleFactor:1,permissions:[],offline:true,serviceWorkers:'block'});
 await context.route('**/*',async r=>{
  try{
   const url=new URL(r.request().url());assert.equal(url.origin,origin);
   const name=decodeURIComponent(url.pathname.slice(1))||'index.html';
   if(name==='flight.js')return await r.fulfill({body:script,contentType:'application/javascript'});
   if(name==='card')return await r.fulfill({path:resolve('Docs/Fire-control.html'),contentType:'text/html'});
   if(['index.html','style.css','mark.svg'].includes(name))return await r.fulfill({path:join(src,name)});
   assert(/^(?:hull|surface|fonts|cards)\/[\w/.-]+\.(?:hdr|png|glb|json|woff2|jpg)$/.test(name),name);
   const path=realpathSync(resolve(art,name));assert(!relative(art,path).startsWith('..'));
   const body=read(path);assets[name]=sha(body);await r.fulfill({body});
  }catch(e){errors.push(String(e));await r.abort();}
 });
 context.on('page',p=>{
  p.on('pageerror',e=>errors.push(e.message));p.on('websocket',()=>errors.push('unexpected socket'));
  p.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,300));});
 });
 page=await context.newPage();
 await page.addInitScript(()=>{
  Object.defineProperty(window,'localStorage',{value:{getItem:()=>null,setItem(){}}});
  let now=0,frame,socket,renew;const orders=[];
  const raf=requestAnimationFrame,interval=setInterval,clear=clearInterval;
  window.requestAnimationFrame=cb=>cb.name==='frame'?(frame=cb,1):raf(cb);
  window.setInterval=(cb,period,...rest)=>cb.name==='publishMove'?(renew=cb,-77):interval(cb,period,...rest);
  window.clearInterval=id=>id===-77?(renew=null):clear(id);
  window.WebSocket=class{
   constructor(){socket=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
   send(text){orders.push(JSON.parse(text));}
   close(){this.readyState=3;}
  };
  let seed=428;
  Math.random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
  window.deck={orders,flush:()=>orders.splice(0),renew:()=>renew?.(),
   arm(){Object.defineProperty(performance,'now',{value:()=>now});},
   show({data,ms}){now+=ms;socket.onmessage({data:JSON.stringify(data)});frame(now);}};
 });
 await page.goto(origin);await page.focus('#launch');await page.keyboard.press('Enter');
 await page.waitForFunction(()=>deck.orders.some(o=>o.op==='start'),null,{timeout:60000,polling:100});
 const start=await flush();assert.equal(start[0]?.op,'start');await page.evaluate(()=>deck.arm());
 if(proof){
  adapter=await page.evaluate(()=>{const gl=document.querySelector('#sky').getContext('webgl2');return gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);});
  assert.match(adapter,/SwiftShader/);
 }
}
const flush=()=>page.evaluate(()=>deck.flush());
const press=k=>page.keyboard.press(k);
async function show(label,data,ms=100,capture=false){
 await page.evaluate(p=>deck.show(p),{data,ms});
 await page.evaluate(()=>document.fonts.ready);
 const hud=await page.evaluate(()=>{
  const el=id=>document.getElementById(id),read=id=>el(id).innerText;
  const boxes={};for(const id of ['speeds','advice','guide','readiness','lock','vessel','dockbar','tray']){
   const box=el(id).getBoundingClientRect();boxes[id]=[box.x,box.y,box.right,box.bottom,el(id).scrollWidth-el(id).clientWidth];
  }
  // Read the actual painted vane rather than intercepting drawing calls.
  const pixels=el('radar').getContext('2d').getImageData(0,0,370,370).data;
  let vane=[0,0],radius=0;
  for(let i=0;i<pixels.length;i+=4){
   if(pixels[i]!==123||pixels[i+1]!==255||pixels[i+2]!==232||pixels[i+3]!==255)continue;
   const x=(i/4)%370-184.5,y=Math.floor(i/(4*370))-184.5;
   if(Math.hypot(x,y)>radius){radius=Math.hypot(x,y);vane=[x,y];}
  }
  const scope=el('scope'),ink=scope.getContext('2d').getImageData(0,0,scope.width,scope.height).data;
  let sx=0,sy=0,n=0;
  for(let i=0;i<ink.length;i+=4){
   if(ink[i+3]<45||Math.abs(ink[i]-141)>3||Math.abs(ink[i+1]-255)>3||Math.abs(ink[i+2]-239)>3)continue;
   sx+=(i/4)%scope.width;sy+=Math.floor(i/4/scope.width);n++;
  }
  return {speed:read('speeds'),advice:read('advice'),guide:read('guide'),ready:read('readiness'),reticle:n?[sx/n,sy/n,n]:null,
   rows:el('tray').hidden?[]:Array.from(el('choices').children,e=>e.innerText),vane,boxes,
   calls:Number(el('sky').dataset.calls||0),size:[innerWidth,innerHeight]};
 });
 const [x,y]=hud.vane,{ui,world}=data,ship=world.ships[0],target=world.ships[1];
 assert.ok(!proof||hud.calls>0,'blank scene');
 if(Math.abs(ui.windX)>.4){
  assert.ok(Math.hypot(x,y)>15 && x*ui.windX-y*ui.windZ>0&&Math.abs(x*ui.windZ+y*ui.windX)<3,'radar flow reversed or lost');
 }
 const z=Math.round(Math.abs(ui.windZ)*100),prefix=z?(ui.windZ<0?'-':'+')+z:'0';
 assert.equal(hud.speed.split(/\s+/)[1],prefix,'SOL sign or scale');
 for(const id of ['guide','readiness','speeds','advice']){
  const [l,t,r,b,overflow]=hud.boxes[id];assert(l>=0&&t>=0&&r<=hud.size[0]+1&&b<=hud.size[1]+1&&overflow<=1,`${id} clipped ${label}`);
 }
 assert(hud.boxes.speeds[0]>hud.boxes.vessel[2]&&hud.boxes.speeds[2]<hud.boxes.lock[0],`wind overlaps rails: ${label}`);
 trace.push({label,frame:world.frame,ship:ship.p,target:target.p,room:ui.room,windX:ui.windX,windZ:ui.windZ,...hud});
 if(capture&&proof){const image=await page.screenshot();write(join(out,`${label}.png`),image);shots[label]=sha(image);}
 return hud;
}
async function fresh(seed,label,capture=false){
 if(trace.length){
  await press('Escape');await page.focus('#leave');await press('Enter');
  assert((await flush()).some(k=>k.op==='stop'));
  await page.focus('#launch');await press('Enter');
  await page.waitForFunction(()=>deck.orders.some(o=>o.op==='start'),null,{polling:20});await flush();
 }
 await press('Backspace');await flush();
 const p=await packet(seed,[],0);const hud=await show(label,p,100,capture);
 await flush();assert.equal(await page.evaluate(()=>document.activeElement.id),'sky');
 return {p,hud};
}
async function steer(seed,label){
 const {p,hud}=await fresh(seed,label+'-helm',true);
 const west=p.ui.windX<0,side=west?'PORT':'STARBOARD',key=west?'a':'d';
 assert(Math.abs(p.ui.windX)>.5&&Math.abs(p.ui.windZ)<.25);
 expect(hud.speed.includes('TO '+side),`${label}: strong crosswind has no named flow side: ${hud.speed}`);
 await page.keyboard.down(key);let q;
 for(let i=0;i<3;i++){
  const keys=await flush();assert(keys.some(k=>k.op==='move'&&k.x===(west?-1:1)));
  q=await packet(null,keys,3);await show(`${label}-turn-${i}`,q,100,i===2);if(i<2)await page.evaluate(()=>deck.renew());
 }
 await page.keyboard.up(key);const neutral=await flush();assert.equal(neutral[0].x,0);await packet(null,neutral,0);
 assert(q.ui.windZ>p.ui.windZ+.12,'yaw toward flow did not raise SOL');
 console.log(label,hud.speed,key.toUpperCase(),'SOL after yaw',Math.round(q.ui.windZ*100));
}
function correction(sight){
 const [distance,wind,lead]=sight.split(' · ');assert(wind.startsWith('Wind ')&&lead.startsWith('Lead '),sight);
 const component=(value,axis)=>{
  const m=value.match(new RegExp(`([${axis}])(\\d+)m`));return m?Number(m[2])*(m[1]===axis[0]?-1:1):0;
 };
 const delta=axis=>component(lead,axis)-component(wind,axis);
 return {m:parseInt(distance),x:delta('LR'),y:delta('DU')};
}
async function fire(seed,label){
 await fresh(seed,label+'-entry');
 await press('4');await press('k');const enter=await flush();
 assert.deepEqual(enter.map(k=>k.key),['gun','tab:3']);
 const k=await packet(null,enter,0);assert.equal(k.ui.room,3);
 const gun=await show(label+'-K',k,100,true);
 assert(!gun.speed.includes('WIND TO'),'do not confuse helm and sight axes');
 const planned=correction(gun.rows[0]);
 await press('k');const close=await flush();const locked=await packet(null,close,0);
 const centre=await show(label+'-centre',locked,100,true);
 assert.equal(centre.advice,gun.rows[0]);assert(!centre.ready.includes('AIM'));
 expect(/Lead (?:minus|−|-) Wind/i.test(centre.guide),`${label}: no correction rule on the live battery: ${centre.guide}`);
 const signs=[Math.sign(planned.x),Math.sign(planned.y)];
 const arrows=[signs[0]<0?'ArrowLeft':'ArrowRight',signs[1]<0?'ArrowDown':'ArrowUp'];
 // Simultaneous, slightly coarse human holds; keep both ships sailing as the sight changes.
 // One tick here is one simulation step. Refresh the display after each 100 ms interval.
 const holds=[planned.x,planned.y].map(v=>Math.round(Math.abs(v)/(.22*planned.m)*30));
 let elapsed=0,adjusted=centre,view=locked;
 for(const i of [0,1])if(holds[i])await page.keyboard.down(arrows[i]);
 while(elapsed<Math.max(...holds)){
  const next=Math.min(elapsed+3,...holds.filter(n=>n>elapsed));
  view=await packet(null,[],next-elapsed);
  adjusted=await show(`${label}-t${next}`,view,(next-elapsed)*1000/30);
  elapsed=next;
  for(const i of [0,1])if(holds[i]===elapsed)await page.keyboard.up(arrows[i]);
 }
 view=await packet(null,[],3);adjusted=await show(label+'-aim',view,100,true);
 const live=correction(adjusted.advice);
 if(proof){
  assert(adjusted.reticle&&centre.reticle,'no reticle');
  for(const i of [0,1])if(holds[i])assert((adjusted.reticle[i]-centre.reticle[i])*signs[i]*(i?-1:1)>5,`reticle went wrong way: ${label}`);
 }
 await press('Space');const shot=await flush();assert.equal(shot.length,1);assert.equal(shot[0].key,'primary');
 assert(Math.abs(shot[0].x-holds[0]/30*signs[0])<.001&&Math.abs(shot[0].y-holds[1]/30*signs[1])<.001);
 const trimmed=await request({op:'resolve',keys:shot,ticks:0});
 // Range on K is rounded. Read the actual launch position before converting input to metres.
 assert.equal(Math.round(trimmed.muzzleRange),live.m);
 const display=[['L','R'],['D','U']].map(([neg,pos],i)=>{
  const mag=Math.round(holds[i]/30*.22*trimmed.muzzleRange);return mag?(signs[i]<0?neg:pos)+mag+'m':'';
 });
 expect(display.every(token=>adjusted.ready.toLowerCase().includes(token.toLowerCase())),`${label}: arrows not labelled in sight metres (wanted ${display.join(' ')}): ${adjusted.ready}`);
 await press('Backspace');const reset=await flush();assert.deepEqual(reset,[]);
 // Match time, formation and keys. Only the trim changes. No search for a hit.
 const control=await packet(seed,[...enter,...close],elapsed+3);
 assert.deepEqual(control.world.ships,view.world.ships);
 const resetHud=await show(label+'-reset',control,100);assert(!resetHud.ready.includes('AIM'));
 await press('Space');const zero=await flush();assert.equal(zero[0].x,0);assert.equal(zero[0].y,0);
 const neutral=await request({op:'resolve',keys:zero,ticks:0});
 trials.push({label,seed,arrows,holds,planned,live,order:shot[0],trimmed,neutral});
 console.log(label,adjusted.advice,adjusted.ready,'hold ticks',holds,'zero / trimmed contact',neutral.contact,trimmed.contact);
 assert(!neutral.contact&&trimmed.contact,`paired crossing not improved ${label}`);
}
try{
 await setup();
 await steer(2,'north');await steer(13,'south');
 await fire(2,'north');await fire(13,'south');
 const controls={page,fresh,press,packet,flush,show,expect,correction,request,trials};
 await follow(48,controls);await follow(53,controls);
 await compact(controls);
 await station(controls);
 await guides({...controls,origin,out,sha,shots,proof});
 assert.deepEqual(errors,[]);assert.deepEqual(failures,[]);
}finally{
 sim.stdin.end();await browser.close();const [exit]=await closed;
 const report={mode,adapter,bundle:sha(script),assets,shots,errors,failures,trace,trials,exit};
 write(join(out,'screen.json'),JSON.stringify(report,null,2));
 if(errors.length)console.error(errors);assert.equal(exit,0);
}
