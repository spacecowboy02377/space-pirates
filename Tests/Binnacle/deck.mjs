// Hold a single exposure over real deck frames. The only varying input is rail illumination.
import assert from 'node:assert/strict';
import {summary} from '../DeckShade/bench.mjs';
import {boarding} from './party.mjs';
import {compare} from './range.mjs';
import {createRequire} from 'node:module';
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const load=createRequire(join(play,'package.json'));
const frames=JSON.parse(readFileSync(resolve(process.argv[2]),'utf8')),dir=resolve(process.argv[3]);
const assets=resolve(process.argv[4]||join(root,'Builds/Playtest/Flight'));
mkdirSync(resolve(dir,'..'),{recursive:true});mkdirSync(dir);
const code=await load('esbuild').build({absWorkingDir:play,bundle:true,write:false,platform:'browser',target:'chrome110',minify:true,
  stdin:{resolveDir:play,contents:`import {Ocean} from './src/stage.js';import * as T from 'three';window.Ocean=Ocean;window.T=T;`}});
const browser=await load('playwright-core').chromium.launch({headless:true,
  executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking']});
try{
 const errors=[],captures=[];
 const size=process.argv.includes('--timing')?{width:1920,height:1080}:{width:1280,height:720};
 const context=await browser.newContext({viewport:size,deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
 await context.route('**/*',async route=>{
  const url=new URL(route.request().url()),name=url.pathname.slice(1);
  if(url.origin==='https://watch.invalid'){
   if(!name)return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope"></canvas>'});
   if(/^(?:hull\/(?:lod\/)?\w+\.(?:glb|json)|surface\/\w+\.(?:png|hdr))$/.test(name))
    return route.fulfill({body:readFileSync(join(assets,name)),contentType:name.endsWith('.png')?'image/png':'application/octet-stream'});
  }
  errors.push(`blocked ${url}`);return route.abort();
 });
 const page=await context.newPage();
 page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 await page.goto('https://watch.invalid/');await page.addScriptTag({content:code.outputFiles[0].text});
 const info=await page.evaluate(async frames=>{
  const o=new window.Ocean(document.querySelector('#sky'),document.querySelector('#scope'),1);
  const check=(p,msg)=>{if(!p)throw Error(msg);};
  await o.prepare(()=>{});
  const {r,scene,camera,post,canvas,cabin}=o,gl=r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
  check(gl instanceof WebGL2RenderingContext&&post.level===1,'requires HDR WebGL2');
  function render(){
   post.step=0;post.flow.reset();
   for(let t=0;t<(o.level?8:1);t++){r.info.reset();post.draw(scene,camera,1/60);}
   const buf=new Uint8Array(canvas.width*canvas.height*4);
   gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,buf);
   check(!gl.isContextLost()&&!gl.getError(),'GPU readback failed');
   return {buf,calls:r.info.render.calls,tris:r.info.render.triangles};
  }
  const timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');
  const {weather}=o,glass=o.yard.deck.filter(t=>t.tag==='lantern'),lamps=weather.children.filter(t=>t.isPointLight);
  check(glass.length===10,'wrong deck export');
  function enter(name,q,continuing=false){
   const packet=structuredClone(frames[name]),h=packet.world.people.find(p=>p.id===packet.id);
   const ship=packet.world.ships.find(s=>s.id===h.ship);
   if(!continuing){o.reset();o.quality(q);}check(post.level===q,'quality mismatch');
   let seed=311;const rand=Math.random;
   try{
    performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
    o.az=56;o.el=13;o.zoom=61;o.snapshot(packet,ship,h);o.draw(1/60,false,{x:0,y:0});
   }finally{Math.random=rand;delete performance.now;}
   check(weather.visible===(h.room===2||h.room===6||!!packet.ui.defending),name+' deck state');
   return h;
  }
  const png=()=>canvas.toDataURL().split(',')[1];
  function visible(group){let n=0;scene.traverseVisible(obj=>{if(obj.isPointLight&&obj.parent===group)n++;});return n;}
  // Isolated calibration only. Never used in acceptance or performance samples.
  window.probe=power=>{
   const temporary=[];
   for(const lamp of lamps)lamp.visible=false;
   try{
    if(power)for(const t of glass){
     const l=new window.T.PointLight(0xffca8a,power,8.4,2);
     l.position.set(-t.x,t.y,t.z);weather.add(l);temporary.push(l);
    }
    enter('05-deck',1);render();return png();
   }finally{for(const p of temporary)p.removeFromParent();for(const lamp of lamps)lamp.visible=true;}
  };
  function setup(name,q){
   const h=enter(name,q);
   check(lamps.length===glass.length&&visible(weather)===10&&visible(cabin)===0,`expected 10 rail lights, got ${visible(weather)}`);
   const points=glass.map(g=>new window.T.Vector3(-g.x,g.y,g.z));
   const ship=o.fleet.get(o.s.id).root;
   for(const lamp of lamps){
    const idx=points.findIndex(v=>lamp.position.distanceTo(v)<1e-5);
    check(idx>=0,'lamp not in its glass');
    const p=points.splice(idx,1)[0];
    check(lamp.getWorldPosition(new window.T.Vector3()).distanceTo(ship.localToWorld(p))<1e-4,'deck pose drift');
    check(!lamp.castShadow&&lamp.decay===2&&lamp.distance===8.4&&lamp.color.getHex()===0xffca8a,'wrong light or attenuation');
    check(lamp.intensity>0&&lamp.intensity===lamps[0].intensity,'power mismatch');
   }
   return h;
  }
  function power(on){for(const l of lamps)l.visible=on;}
  window.measure=(name,q,save)=>{
   const h=setup(name,q);render();
   power(false);const a=render(),before=save?png():null;
   power(true);const b=render(),after=save?png():null;
   const c=render(),pixels=canvas.width*canvas.height;
   check(a.calls===b.calls&&a.tris===b.tris,'geometry changed');
   let brighter=0,darker=0,noise=0,clip=0,raised=0,near=0,gain=0;
   for(let i=0;i<pixels;i++){
    const j=i*4,dx=Math.abs(i%canvas.width/canvas.width-.5);
    const dy=Math.abs(Math.floor(i/canvas.width)/canvas.height-.44);
    let delta=0,drift=0;
    for(let ch=j;ch<j+3;ch++){
     drift+=Math.abs(c.buf[ch]-b.buf[ch]);delta+=b.buf[ch]-a.buf[ch];
    }
    if(drift>9)noise++;
    if(delta< -9)darker++;
    if(delta>9){brighter++;if(b.buf[j]>=253&&a.buf[j]<253)clip++;}
    if(dx<.035&&dy<.08){near++;gain+=delta/3;if(delta>9)raised++;}
   }
   // A switch of room must retire this bank, not just turn down its intensity.
   for(const room of ['cabin','night']){
    enter(name.slice(0,3)+room,q);
    check(!visible(weather)&&visible(cabin)===(room==='cabin'?4:0),room+' unexpected lights');
   }
   o.reset();check(!visible(weather)&&!visible(cabin),'lingering lights');
   check(lamps.every(p=>p.parent===weather),'bank reallocated');
   return {name,q,before,after,level:lamps[0].intensity,room:h.room,pixels,calls:b.calls,tris:b.tris,brighter,darker,clip,noise,near,raised,gain:gain/near};
  };
  // Keep two independent histories at the same sample index. Match warmup and
  // alternate which variant draws first. No pixels queried during a sample.
  const alternate=new post.constructor(r);
  window.cost=async(name,q,same)=>{
   check(timer,'requires elapsed queries');setup(name,q);
   alternate.size(canvas.width,canvas.height,q);
   post.step=0;post.flow.reset();
   const raf=()=>new Promise(requestAnimationFrame),pending=[],pairs=[];
   function paint(key,query){
    power(same||key==='B');r.info.reset();
    if(query)gl.beginQuery(timer.TIME_ELAPSED_EXT,query);
    const start=performance.now();(key==='B'?post:alternate).draw(scene,camera,1/60);
    const ms=performance.now()-start;
    if(query)gl.endQuery(timer.TIME_ELAPSED_EXT);
    return {submit:ms,calls:r.info.render.calls,tris:r.info.render.triangles};
   }
   for(let i=0;i<12;i++){paint('A');paint('B');}
   await raf();gl.getParameter(timer.GPU_DISJOINT_EXT);
   for(let k=0;k<32;k++){
    await raf();const pair={order:k%2?'BA':'AB'};
    for(const key of pair.order){
     const query=gl.createQuery();pair[key]=paint(key,query);pending.push([query,pair[key]]);
    }
    check(pair.A.calls===pair.B.calls&&pair.A.tris===pair.B.tris&&alternate.step===post.step,'unmatched work or jitter');
    pairs.push(pair);
   }
   gl.flush();
   for(let k=0;k<120&&!gl.getQueryParameter(pending.at(-1)[0],gl.QUERY_RESULT_AVAILABLE);k++)await raf();
   check(!gl.getParameter(timer.GPU_DISJOINT_EXT),'disjoint timer');
   for(const [query,sample] of pending){
    check(gl.getQueryParameter(query,gl.QUERY_RESULT_AVAILABLE),'no result');
    sample.ns=gl.getQueryParameter(query,gl.QUERY_RESULT);gl.deleteQuery(query);check(sample.ns>0,'zero elapsed');
   }
   power(true);check(!gl.isContextLost()&&!gl.getError(),'GPU failure');
   return {name,q,same,w:canvas.width,h:canvas.height,batch:1,pairs};
  };
  window.bench={o,visible,enter,glass,lamps,render,check,power,png,alternate};
  return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),timer:!!timer,glasses:glass.length,lamps:lamps.length};
 },frames);
 console.log(info);
 if(process.argv.includes('--range')){
  const timed=process.argv.includes('--timing'),crowded=process.argv.includes('--crowded');
  const views=crowded?['24-board','10-helm','02-below']:['24-deck','05-deck','02-cabin'];
  const tiers=timed?[2]:[0,1,2];
  const trials=timed?['control','visible','radius']:['control','dark','visible','radius'];
  for(const q of tiers)for(const view of views)for(const mode of trials){
   const sample=await page.evaluate(compare,[view,q,mode,mode==='control',timed?3:0]);
   const stats=timed?summary(sample):null;captures.push({...sample,stats});
   const {over,noise,mean,worst}=sample.quality;
   console.log(`${view} Q${q} ${mode} mean ${mean.toFixed(5)}, max ${worst}, over 1 ${over} (AA ${noise})`+
    (stats?` GPU ${stats.before.p50.toFixed(3)} → ${stats.after.p50.toFixed(3)} ∆${stats.diff.p50.toFixed(3)} p95 ${stats.diff.p95.toFixed(3)}`:''));
  }
  writeFileSync(join(dir,'range.json'),JSON.stringify({browser:browser.version(),...info,captures,errors},null,2));
  assert.deepEqual(errors,[]);
  for(const {variant,quality:q} of captures){
   if(variant==='dark')assert.ok(q.mean>.02&&q.over>5000,'missing lamp negative control');
   else assert.ok(q.over<=q.noise+100&&q.mean<.001,`${variant} broke lighting`);
  }
 }else if(process.argv.includes('--party')){
  for(const q of [1,0,2])for(const id of ['02','05','10','24']){
   const {rows,images}=await page.evaluate(boarding,[id,q]);
   for(const [tag,data] of images)writeFileSync(join(dir,tag+'.png'),Buffer.from(data,'base64'));
   captures.push(...rows);
   console.log(`${id} Q${q}: `+rows.filter(r=>r.exposed).map(r=>`${r.name} ${r.raised}/${r.exposed} actor contrast, ∆${r.delta.toFixed(2)}, drift ${r.unstable}`).join('; '));
  }
  writeFileSync(join(dir,'party.json'),JSON.stringify({browser:browser.version(),...info,captures,errors},null,2));
  assert.deepEqual(errors,[]);assert.equal(captures.length,144);
  const samples=captures.filter(r=>r.exposed);assert.equal(samples.length,24);
  for(const r of samples){
   assert.ok(r.unstable<460&&r.exposed>2000,r.name+' unstable pose or missing actors');
   assert.ok(r.raised>.05*r.exposed&&r.delta>.5,r.name+' no light on boarding party');
  }
  console.log('PASS helm, lookout, opposing decks, lower decks and withdrawal');
 }else if(process.argv.includes('--probe')){
  for(const p of [0,9,12,14,16,18]){
   const data=await page.evaluate(p=>window.probe(p),p);
   writeFileSync(join(dir,`power-${p}.png`),Buffer.from(data,'base64'));
  }
  assert.deepEqual(errors,[]);console.log('Calibration only');
 }else if(process.argv.includes('--timing')){
  for(const q of [2,1,0])for(const id of ['05','24'])for(const same of [true,false]){
   const sample=await page.evaluate(args=>window.cost(...args),[id+'-deck',q,same]);
   const stats=summary(sample);captures.push({...sample,stats});
   const {before,after,diff}=stats;
   console.log(`${sample.w}x${sample.h} ${id} Q${q} ${same?'control':'rail'}: GPU p50 ${before.p50.toFixed(3)} → ${after.p50.toFixed(3)} ms; paired ∆ ${diff.p50.toFixed(3)} p95 ${diff.p95.toFixed(3)}`);
  }
  writeFileSync(join(dir,'timing.json'),JSON.stringify({browser:browser.version(),...info,captures,errors},null,2));
  assert.deepEqual(errors,[]);assert.equal(captures.length,12);
  console.log('PASS 32 AB/BA pairs per window, geometry and history matched');
 }else{
  for(const q of [1,0,2])for(const id of ['02','05','10','24']){
   const {before,after,...row}=await page.evaluate(args=>window.measure(...args),[id+'-deck',q,q===1]);
   if(after){writeFileSync(join(dir,id+'.png'),Buffer.from(after,'base64'));writeFileSync(join(dir,id+'-dark.png'),Buffer.from(before,'base64'));}
   console.log(`${id} Q${q} bright ${row.brighter}, clipped red ${row.clip}, central gain ${row.gain.toFixed(2)}, drift ${row.noise}`);
   captures.push(row);
  }
  writeFileSync(join(dir,'data.json'),JSON.stringify({browser:browser.version(),...info,captures,errors},null,2));
  assert.deepEqual(errors,[]);
  assert.equal(captures.length,12);
  for(const r of captures){
   assert.ok(r.noise<.0005*r.pixels&&r.darker<.001*r.pixels,r.name+' unstable controls');
   assert.ok(r.brighter>.10*r.pixels&&r.gain>4&&r.raised>.35*r.near,r.name+' insufficient central fill');
   assert.ok(r.clip<.01*r.brighter,r.name+' excessive highlight clipping');
  }
  console.log('PASS held deck, registered sources, room exits and matched controls');
 }
}finally{await browser.close();}
