// Compare the real Flight renderer to a private stage/livery pair, never the game's entry point.
import {createRequire} from 'node:module';
import {capture} from './capture.mjs';
import {readFileSync,writeFileSync,existsSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {resolve,join,relative,basename} from 'node:path';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest'),work=resolve('.'),out=resolve('..');
assert.equal(resolve(out,'..'),resolve(root,'Evidence/Colours'));
const read=createRequire(join(play,'package.json')),hash=bytes=>createHash('sha256').update(bytes).digest('hex');
const release=join(root,'Evidence/Release045'),assets=join(release,'Staging/Flight/Builds/Playtest/Flight');
const inputs={},file=p=>{const data=readFileSync(p);inputs[relative(root,p).replaceAll('\\','/')]=hash(data);return data;};
const packets=file(join(release,'Source/Build 04.5/Evidence/Deck/Crew.json'));
assert.equal(hash(packets),hash(file(join(root,'Evidence/Binnacle/DayD.json'))));
const source=join(play,'src');
const app=await read('esbuild').build({absWorkingDir:play,write:false,metafile:true,minify:true,bundle:true,platform:'browser',target:'chrome110',
 stdin:{resolveDir:play,contents:`import {Ocean} from './src/stage.js';import {fitLivery} from './src/livery.js';
 import {Ocean as Trial} from 'private-stage';import * as T from 'three';import {Readout,$} from './src/hud.js';
 import {marker} from '../Tests/Boardblade/points.mjs';
 import {fitLivery as fitTrial, clearLiveryCache as clearTrial} from 'private-livery';
 import {check} from '../Tests/Colours/check.mjs';window.lab={Ocean,Trial,fitLivery,fitTrial,clearTrial,T,Readout,$,check,marker};`},
 plugins:[{name:'private-stage',setup(b){
  b.onResolve({filter:/^private-stage$/},()=>({path:'stage.js',namespace:'trial'}));
  b.onResolve({filter:/^private-livery$/},()=>({path:'livery.js',namespace:'trial'}));
  b.onResolve({filter:/^\.\/livery\.js$/,namespace:'trial'},()=>({path:'livery.js',namespace:'trial'}));
  b.onLoad({filter:/.*/,namespace:'trial'},args=>({contents:readFileSync(join(work,'Playtest/src',basename(args.path))),resolveDir:source,loader:'js'}));
 }}]});
for(const f of Object.keys(app.metafile.inputs))if(f.startsWith('src/')||f.startsWith('../Art/')||f.startsWith('../Tools/'))file(join(play,f));
assert.ok(app.metafile.inputs['trial:livery.js']&&app.metafile.inputs['trial:stage.js']);
const browser=await read('playwright-core').chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--disable-background-networking','--disable-gpu-shader-disk-cache','--disable-component-update','--disable-sync','--disable-breakpad','--no-first-run','--host-resolver-rules=MAP * ~NOTFOUND','--enable-webgl','--ignore-gpu-blocklist','--mute-audio']});
try{
 const errors=[],context=await browser.newContext({offline:true,serviceWorkers:'block',deviceScaleFactor:1,permissions:[]});
 await context.route('**/*',async route=>{
  try{
   const u=new URL(route.request().url()),key=u.pathname.slice(1)||'index.html';
   assert.equal(u.origin,'https://colours.invalid');
   assert.match(key,/^(?:(?:hull\/(?:lod\/)?|surface\/|fonts\/|cards\/)?[\w-]+\.(?:html|svg|jpg|js|css|json|woff2|png|hdr|glb))$/);
   const mime={html:'text/html; charset=utf-8',js:'text/javascript',css:'text/css',woff2:'font/woff2',png:'image/png',jpg:'image/jpeg',json:'application/json',svg:'image/svg+xml'};
   const body=key==='flight.js'?app.outputFiles[0].contents:file(join(['index.html','style.css'].includes(key)?source:assets,key));
   await route.fulfill({body:Buffer.from(body),contentType:mime[key.split('.').at(-1)]||'application/octet-stream'});
  }catch(e){errors.push(String(e));await route.abort();}
 });
 const page=await context.newPage();
 page.on('pageerror',e=>errors.push(e.message));page.on('websocket',()=>errors.push('socket'));
 page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 await page.goto('https://colours.invalid/');
 const meta=await page.evaluate(async packets=>{
  const {Trial,Readout,$}=window.lab;
  $('menu').hidden=true;$('game').hidden=false;$('scope').getContext('2d',{willReadFrequently:true});
  const hud=new Readout(),stage=new Trial($('sky'),$('scope'),1);
  await Promise.all([stage.prepare(()=>{}),document.fonts.load('14px Plex'),document.fonts.load('600 18px Barlow'),document.fonts.load('600 20px Cinzel')]);
  const gl=stage.r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
  Object.assign(window.lab,{stage,hud,packets});
  return {gpu:gl.getParameter(debug.UNMASKED_RENDERER_WEBGL),quality:stage.post.level};
 },JSON.parse(packets));
 assert.equal(meta.quality,1);console.log(meta);
 const contracts=await page.evaluate(()=>{const {stage,packets,fitLivery,check,T}=window.lab;return check(stage,packets,fitLivery,T);});
 assert.equal(contracts.all.length,48);console.log('PASS recorded snapshots:',contracts.all.length,'challenge refits:',contracts.cases.length);
 writeFileSync(join(out,'contracts.json'),JSON.stringify(contracts,null,1));
 if(existsSync(join(out,'swatches.json'))){
  const {rows,materials,textures}=await page.evaluate(()=>{
   const {fitTrial,clearTrial,T}=window.lab,actor=new T.Group(),rows=[],mats=new Set(),maps=new Set();
   for(let i=0;i<13;i++)for(const foe of [null,false,true]){
    fitTrial(actor,{id:1,rank:2,ship:i+1,rebel:i===12},{id:i+1},foe);
    const m=actor.getObjectByName('Livery').material;
    mats.add(m);maps.add(m.map);maps.add(m.emissiveMap);
    rows.push([m.map,m.emissiveMap].map(t=>Array.from(t.image.data)));
   }
   const counts=[...mats,...maps].map(item=>{const tally={n:0};item.addEventListener('dispose',()=>tally.n++);return tally;});
   actor.clear();clearTrial();clearTrial();
   if(counts.some(t=>t.n!==1))throw Error('material or map disposal');
   return {rows,materials:mats.size,textures:maps.size};
  });
  assert.deepEqual(rows,JSON.parse(readFileSync(join(out,'swatches.json'))));
  assert.equal(materials,39);assert.equal(textures,78);
  meta.parity={materials,textures,hash:hash(JSON.stringify(rows)),releasedOnce:true};
  console.log('PASS JS/managed: '+materials+' shared finishes / '+textures+' identical RGBA maps, released once');
 }
 if(process.argv[2]!=='quick')await capture(page,out,hash,process.argv[2]==='preview');
 assert.deepEqual(errors,[]);
 writeFileSync(join(out,'web.json'),JSON.stringify({meta,errors,version:browser.version(),bundle:hash(app.outputFiles[0].contents),inputs},null,1));
}finally{await browser.close();}
