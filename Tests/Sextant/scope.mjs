// Replay unmodified in-memory match packets against the complete HUD, real fonts and current renderer.
import assert from 'node:assert/strict';
import {silhouette} from './visibility.mjs';
import {twins} from './twins.mjs';
import {createRequire} from 'node:module';
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';

const play=fileURLToPath(new URL('../../Playtest/',import.meta.url)),load=createRequire(join(play,'package.json'));
const dest=resolve(process.argv[2]),assets=resolve(process.argv[3]),pack=JSON.parse(readFileSync(resolve(process.argv[4])));
mkdirSync(dest);
const sight=process.argv.includes('--visibility'), depth=[];
const old=process.argv[5]&&!process.argv[5].startsWith('--')?JSON.parse(readFileSync(join(process.argv[5],'draw.json'))):null;
const app=await load('esbuild').build({absWorkingDir:play,write:false,minify:true,bundle:true,platform:'browser',target:'chrome110',
 stdin:{resolveDir:play,contents:`import {Ocean} from './src/stage.js'; import {Readout} from './src/hud.js';import * as T from 'three';
 import {attachCrest} from './src/heraldry.js';
 window.fleet={Ocean,Readout,attachCrest,Vector3:T.Vector3,T};`}});
const browser=await load('playwright-core').chromium.launch({headless:true,
 executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking']});
try{
 const errors=[],draw=[];
 const context=await browser.newContext({offline:true,serviceWorkers:'block',deviceScaleFactor:1});
 await context.route('**/*',route=>{
  const u=new URL(route.request().url()),name=u.pathname.slice(1)||'index.html';
  if(u.origin!=='https://crew.invalid'||!/^(?:(?:hull\/(?:lod\/)?|surface\/|fonts\/|cards\/)?[\w-]+\.(?:html|svg|jpg|js|css|json|woff2|png|hdr|glb))$/.test(name)){
   errors.push(name);return route.abort();
  }
  if(name==='flight.js')return route.fulfill({contentType:'text/javascript',body:app.outputFiles[0].text});
  const ui=['index.html','style.css'].includes(name);
  return route.fulfill({path:join(ui?join(play,'src'):assets,name)});
 });
 const page=await context.newPage();
 page.on('pageerror',e=>errors.push(e.message));page.on('console',msg=>{if(msg.type()==='error')errors.push(msg.text());});
 await page.goto('https://crew.invalid/');
 const gpu=await page.evaluate(async packets=>{
  const $=key=>document.getElementById(key),{Ocean,Readout,Vector3}=window.fleet;
  $('menu').hidden=true;$('game').hidden=false;
  const ro=new Readout(),stage=new Ocean($('sky'),$('scope'),1);
  await Promise.all([stage.prepare(()=>{}),document.fonts.load('14px Plex'),document.fonts.load('600 18px Barlow'),document.fonts.load('600 20px Cinzel')]);
  const ctx=stage.ctx,gl=stage.r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
  const rect=ctx.fillRect.bind(ctx),txt=ctx.fillText.bind(ctx),clear=ctx.clearRect.bind(ctx);
  const bars=[],gold=[],labels=[];
  ctx.fillRect=(x,y,w,h)=>{
   if(ctx.fillStyle==='#62fff4')bars.push([x,y,w,h]);
   if(ctx.fillStyle==='#ffce81')gold.push([x,y,w,h]);rect(x,y,w,h);
  };
  ctx.fillText=(t,...a)=>{labels.push([t,...a]);txt(t,...a);};
  ctx.clearRect=(...a)=>{bars.length=gold.length=labels.length=0;clear(...a);};
  const trim={x:0,y:0};
  window.paint=name=>{
   const p=structuredClone(packets[name]);
   const h=p.world.people.find(t=>t.id===p.id),s=p.world.ships.find(t=>t.id===h.ship);
   stage.reset();ro.reset();
   ro.paint({...p,online:true,host:h.id===1,channels:23},s,h,'Silent',0,trim);
   stage.snapshot(p,s,h);for(let j=0;j<8;j++)stage.draw(1/60,false,trim);
   const model=stage.people.get(h.id);
   function pix(y){const a=model.localToWorld(new Vector3(0,y,0)).project(stage.camera);return [(1+a.x)*innerWidth*.5,(1-a.y)*innerHeight*.5];}
   const masks=[...document.querySelectorAll('#hud > :not([hidden])')].map(e=>e.getBoundingClientRect()).filter(r=>r.width&&r.height);
   let hits=0,ink=0;
   for(const [x,y,w,h] of bars){
    if(masks.some(r=>x<r.right&&x+w>r.x&&y<r.bottom&&y+h>r.y)||x<0||y<0||x+w>innerWidth||y+h>innerHeight)hits++;
    const bytes=ctx.getImageData(x,y,w,h).data;
    for(let i=0;i<bytes.length;i+=4)if(bytes[i]===98&&bytes[i+1]===255&&bytes[i+2]===244&&bytes[i+3]===255)ink++;
   }
   if(gl.isContextLost()||gl.getError())throw Error('GPU fault');
   return {name,width:innerWidth,height:innerHeight,id:h.id,foe:p.ui.foe,present:!!model,head:model&&pix(2.12),foot:model&&pix(0),bars,gold,labels,hits,ink};
  };
  window.scan={stage,T:window.fleet.T};
  window.size=()=>stage.resize();
  return gl.getParameter(debug.UNMASKED_RENDERER_WEBGL);
 },pack);
 for(const [width,height] of [[800,520],[960,600],[1280,720],[1920,1080]]){
  await page.setViewportSize({width,height});await page.evaluate(()=>window.size());
  for(const name of Object.keys(pack)){
   const row=await page.evaluate(n=>window.paint(n),name);draw.push(row);
   if(sight&&width===1280&&row.foe)depth.push({name,...await page.evaluate(silhouette)});
   if((width===1280&&['24-board','24-deck','05-below','02-defend','10-cross','02-helm'].includes(name))||
      (width===800&&['05-cabin','24-defend','02-board'].includes(name)))await page.screenshot({path:join(dest,`${name}-${width}.png`)});
  }
 }
 const ships=await page.evaluate(twins);
 console.log('Deck return and twin isolation:',ships);
 writeFileSync(join(dest,'twins.json'),JSON.stringify(ships,null,1));
 if(sight)writeFileSync(join(dest,'sight.json'),JSON.stringify(depth,null,1));
 writeFileSync(join(dest,'draw.json'),JSON.stringify({gpu,version:browser.version(),errors,draw},null,1));
 assert.deepEqual(errors,[]);assert.equal(draw.length,192);
 // Use the same JSON representation on both sides: an unrendered body has no projection keys.
 const saved=JSON.parse(JSON.stringify(draw));
 if(old)for(let i=0;i<saved.length;i++)assert.deepEqual({...saved[i],bars:[],ink:0},old.draw[i],'changed HUD or projection: '+draw[i].name+' '+draw[i].width);
 const missing=[];let total=0;
 for(const r of draw){
  if(!['cross','helm','defend','board','deck','below','cabin'].includes(r.name.slice(3))){assert.equal(r.bars.length,0);continue;}
  total++;assert.ok(r.present&&r.foe);assert.equal(r.hits,0);
  if(!r.bars.length){missing.push(`${r.name}:${r.width}`);continue;}
  const sorted=r.bars.slice().sort((a,b)=>b[2]-a[2]);assert.deepEqual(sorted.map(b=>b[2]),[15,11,7,3]);
  const tip=sorted.at(-1),error=([x,y])=>Math.hypot(tip[0]+1.5-x,tip[1]+1-y);
  assert.ok(r.ink>65&&Math.min(error(r.head),error(r.foot))<9,'not visible or detached');
 }
 console.log(gpu,draw.length,'HUD frames;',total-missing.length,'local marks of',total,'; absent:',missing.slice(0,10));
 assert.equal(total,112);assert.equal(missing.length,0);
 if(sight){
  assert.equal(depth.length,28);
  for(const actor of ['own','target']){
   const hidden=depth.filter(o=>!o[actor].full||o[actor].vessel<o[actor].full*.45);
   console.log(actor,'less than 45% visible:',hidden.map(t=>[t.name,t[actor].vessel,t[actor].full]));
   assert.equal(hidden.length,0,'ship geometry covers '+actor);
   // Check both sides of the 12-v-12 replay. Other people may occlude a
   // shoulder. No model may fully hide us or the highlighted opponent.
   for(const sample of depth){
    const {full,vessel,crowded}=sample[actor];
    assert.ok(vessel>=.95*full&&crowded>=.50*full,`${sample.name} ${actor} visibility ${vessel}/${crowded}/${full}`);
    if(sample.name.endsWith(actor==='own'?'-defend':'-cross'))assert.equal(vessel,full,`${sample.name} blocked at stern`);
   }
  }
 }
}finally{await browser.close();}
