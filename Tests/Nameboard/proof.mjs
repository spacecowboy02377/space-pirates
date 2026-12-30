// Full 04.5 presentation, no host, no external art. Intercept every asset in an offline Playwright context.
import {readFileSync, existsSync, writeFileSync, mkdirSync, rmSync, mkdtempSync} from 'node:fs';
import {join,resolve,dirname} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createRequire} from 'node:module';
import {createHash} from 'node:crypto';
import {gzipSync} from 'node:zlib';
import assert from 'node:assert/strict';
import {silhouette} from '../Sextant/visibility.mjs';
const here=dirname(fileURLToPath(import.meta.url)),root=resolve(here,'../..');
const base=join(root,'Evidence/Release045/Source/Build 04.5'),site=join(base,'Builds/Playtest/Flight'),play=join(base,'Playtest');
const ev=join(root,'Evidence/Nameboard'),candidate=join(ev,'Applied/Playtest/src'),deps=join(root,'Playtest');
const get=createRequire(join(deps,'package.json')),json=f=>JSON.parse(readFileSync(f,'utf8'));
const hash=bytes=>createHash('sha256').update(bytes).digest('hex');
const baseline=process.argv.includes('--base'),quick=process.argv.includes('--quick');
const out=join(ev,baseline?'Before':quick?'Pilot':'After');mkdirSync(out,{recursive:true});
const original=join(play,'src/stage.js');
const overlay=!baseline&&existsSync(join(candidate,'nameboard.js'));
const scripts=await get('esbuild').build({absWorkingDir:play,nodePaths:[join(deps,'node_modules')],bundle:true,write:false,minify:true,platform:'browser',target:'chrome110',
 stdin:{resolveDir:play,contents:`import {Ocean} from './src/stage.js';import {Readout} from './src/hud.js';import * as T from 'three';window.fleet={Ocean,Readout,T};`},
 plugins:overlay?[{name:'isolated',setup(build){
  build.onLoad({filter:/[\\/]stage\.js$/},args=>{assert.equal(args.path,original);return {contents:readFileSync(join(candidate,'stage.js'),'utf8'),resolveDir:dirname(original)};});
  build.onResolve({filter:/^\.\/nameboard\.js$/},()=>({path:join(candidate,'nameboard.js')}));
 }}]:[]});
const app=scripts.outputFiles[0].contents;
const tape=json(join(ev,'tape.json')),party=json(join(root,'Evidence/Binnacle/DayB.json')),trouble=json(join(root,'Evidence/RedWatch/releaseTrial/frames.json'));
const pack={...tape,'24-boarded':party['24-below'],'02-defence':party['02-cabin'],'02-breach':trouble.breach,'02-weld':trouble.weaving};
const temp=mkdtempSync(join(ev,'chrome-'));for(const k of ['TEMP','TMP','TMPDIR'])process.env[k]=temp;
const browser=await get('playwright-core').chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-sync','--disable-breakpad','--no-first-run','--disk-cache-dir='+join(temp,'local-cache')]});
try{
 const errors=[],captures=[],requests=[];
 const context=await browser.newContext({viewport:{width:1280,height:720},offline:true,serviceWorkers:'block',deviceScaleFactor:1});
 await context.route('**/*',route=>{
  const url=new URL(route.request().url()),name=url.pathname.slice(1)||'index.html';
  if(url.origin!=='https://nameboard.invalid'||!/^(?:(?:hull\/(?:lod\/)?|surface\/|fonts\/|cards\/)?[\w-]+\.(?:html|svg|jpg|js|css|json|woff2|png|hdr|glb))$/.test(name)){
   errors.push(name);return route.abort();
  }
  requests.push(name);return name==='flight.js'?route.fulfill({body:Buffer.from(app),contentType:'text/javascript'}):route.fulfill({path:join(site,name)});
 });
 const page=await context.newPage();page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 await page.goto('https://nameboard.invalid/');
 const info=await page.evaluate(async packets=>{
  const $=k=>document.getElementById(k),{Ocean,Readout,T}=window.fleet;
  $('menu').hidden=true;$('game').hidden=false;
  const ro=new Readout(),o=new Ocean($('sky'),$('scope'),1),gl=o.r.getContext(),ext=gl.getExtension('WEBGL_debug_renderer_info');
  await Promise.all([o.prepare(()=>{}),document.fonts.load('14px Plex'),document.fonts.load('600 18px Barlow'),document.fonts.load('600 20px Cinzel')]);
  if(!(gl instanceof WebGL2RenderingContext)||!o.post.hdr)throw Error('WebGL2 / HDR target unavailable');
  const trim={x:0,y:0};window.scan={stage:o,T};
  window.paint=(name,quality)=>{
   const packet=structuredClone(packets[name]),w=packet.world,h=w.people.find(a=>a.id===packet.id),home=w.ships.find(s=>s.id===h.ship);
   o.reset();ro.reset();o.quality(quality);
   if(o.post.level!==quality||innerWidth!==o.canvas.width||innerHeight!==o.canvas.height)throw Error('not a native-resolution render');
   let seed=157;const rand=Math.random;
   try{
    performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
    ro.paint({...packet,host:true,online:w.people.length===24,channels:w.people.length===24?23:0},home,h,'Silent',0,trim);
    o.snapshot(packet,home,h);for(let i=0;i<(quality?8:2);i++)o.draw(1/60,false,trim);
   }finally{Math.random=rand;delete performance.now;}
   const mark=o.cabin.getObjectByName('Companionway / commission');
   const board=!!mark&&mark.visible&&o.cabin.visible;
   const offset=o.cabin.worldToLocal(o.camera.position.clone()).toArray();
   const project=(x,y,z)=>{const p=o.cabin.localToWorld(new T.Vector3(-x,y,z)).project(o.camera);return [(1+p.x)*innerWidth*.5,(1-p.y)*innerHeight*.5];};
   const corners=[[-1.38,2.10],[-1.38,3.41],[1.38,2.10],[1.38,3.41]].flatMap(([x,z])=>[0,.028].map(y=>project(x,y,z)));
   const box=[Math.min(...corners.map(p=>p[0])),Math.min(...corners.map(p=>p[1])),Math.max(...corners.map(p=>p[0])),Math.max(...corners.map(p=>p[1]))];
   let tris=0,bytes=0,mats=[],lights=0;
   o.cabin.traverseVisible(m=>{if(m.isPointLight)lights++;});
   if(board)mark.traverseVisible(m=>{
    if(!m.isMesh)return;
    for(const a of Object.values(m.geometry.attributes))bytes+=a.array.byteLength;
    bytes+=m.geometry.index.array.byteLength;tris+=m.geometry.index.count/3;
    for(const a of [m.material].flat()){
     if(!a.isMeshStandardMaterial||a.transparent||!a.depthWrite||!a.depthTest||!a.normalMap||!a.roughnessMap||!a.map||!a.aoMap)throw Error('non-PBR plate');
     mats.push([a.color.getHexString(),a.metalness,a.roughness,a.emissiveIntensity]);
    }
   });
   const png=o.canvas.toDataURL('image/png').split(',')[1],scope=o.scope.toDataURL('image/png').split(',')[1];
   if(gl.isContextLost()||gl.getError())throw Error('WebGL failure');
   const s=o.s,cap=w.people.find(p=>p.ship===s.id&&p.rank===2);
   return {png,scope,hud:$('hud').innerHTML,name,quality,width:innerWidth,height:innerHeight,at:[h.x,h.z],room:h.room,player:h.name,occupied:s.name,captain:cap?.name,aboard:h.aboard,
    frame:w.frame,calls:o.r.info.render.calls,triangles:o.r.info.render.triangles,lights,offset,fov:o.camera.fov,box,board,tris,bytes,mats};
  };
  return {gpu:gl.getParameter(ext.UNMASKED_RENDERER_WEBGL),webgl:gl.getParameter(gl.VERSION),dpr:devicePixelRatio};
 },pack);
 const solos=['02-hatch','05-hatch','10-hatch','24-hatch'];
 const cases=quick?[[1280,720,1,[...solos,'24-hatch-long']],[1920,1080,1,['24-hatch','24-hatch-long']]]:[
  [1280,720,1,[...solos,'24-hatch-long','24-offset','24-boarded','02-defence','02-breach','02-weld','24-deck','24-helm','24-gun']],
  [1920,1080,1,[...solos,'24-hatch-long']],[1280,720,0,['24-hatch']],[1920,1080,2,['24-hatch']]];
 for(const [width,height,q,names] of cases){
  await page.setViewportSize({width,height});
  for(const name of names){
   const {png,scope,hud,...row}=await page.evaluate(([n,q])=>window.paint(n,q),[name,q]);
   assert.equal(row.lights,row.room===0?4:0);assert.equal(row.board,!baseline&&row.room===0,`cabin commissioning mesh ${name}`);
   const key=`${name}-${width}-q${q}`,img=Buffer.from(png,'base64');
   row.key=key;row.hash=hash(img);row.scope=hash(Buffer.from(scope,'base64'));row.hud=hash(hud);
   writeFileSync(join(out,key+'.png'),img);
   if(q===1&&['24-hatch','02-hatch','24-boarded'].includes(name))await page.screenshot({path:join(out,key+'-hud.png')});
   if(['24-boarded','02-defence'].includes(name))row.sight=await page.evaluate(silhouette);
   captures.push(row);console.log(key,row.occupied,row.captain,row.calls,row.triangles,row.board,row.tris);
  }
 }
 const data={...info,browser:browser.version(),bundleBytes:app.length,gzip:gzipSync(app).length,bundleSha256:hash(app),originalStageHash:hash(readFileSync(original)),cabinHash:hash(readFileSync(join(site,'hull/cabin.json'))),errors,requests:requests.sort(),captures};
 writeFileSync(join(out,'captures.json'),JSON.stringify(data,null,2));assert.deepEqual(errors,[]);console.log('PASS',info,captures.length,'offline WebGL2 frames');
}finally{await browser.close();rmSync(temp,{force:true,recursive:true,maxRetries:5});}
