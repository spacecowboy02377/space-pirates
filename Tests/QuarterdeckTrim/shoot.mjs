// Offline 04.3 renderer, unmodified walk camera + UI, actual .NET game snapshots.
import assert from 'node:assert/strict';
import {timeScene} from './time.mjs';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {readFileSync,writeFileSync,mkdirSync,mkdtempSync,rmSync} from 'node:fs';
const root=fileURLToPath(new URL('../../',import.meta.url)),load=createRequire(join(root,'Playtest/package.json'));
const [label,series,...choose]=process.argv.slice(2);
for(const id of [label,series])assert(/^[a-zA-Z0-9_-]+$/.test(id)&&id);
const dir=join(root,'Evidence/QuarterdeckTrim',label),work=join(dir,'lab'),out=join(dir,series);
const pathFor=arm=>join(dir,arm,'Builds/Playtest/Flight');
const bytes=f=>readFileSync(f),digest=b=>createHash('sha256').update(b).digest('hex');
const save=(name,data)=>{writeFileSync(join(out,name),data,{flag:'wx'});return digest(data);};
const arms=['before','after'];
const [a,b]=arms.map(arm=>bytes(join(dir,arm+'-views.json')));
assert(a.equals(b),'world changed');
const rows=JSON.parse(a).filter(p=>choose.length?choose.includes(p.name):p.name!=='Entry02');
rows.sort((p,q)=>Number(p.name==='Deck')-Number(q.name==='Deck'));
assert(rows.length===(choose.length||14));
mkdirSync(out);
const scratch=mkdtempSync(join(work,'tmpChrome-'));
for(const k of ['TMP','TEMP','TMPDIR'])process.env[k]=scratch;
const web='https://quarterdeck.invalid';
const errors=[];let browser;
try {
 const bundle=(await load('esbuild').build({absWorkingDir:work,platform:'browser',bundle:true,write:false,target:'chrome110',
  nodePaths:[join(root,'Playtest/node_modules')],stdin:{resolveDir:work,contents:`
   import * as T from 'three';import {Ocean} from './Playtest/src/stage.js';import {Readout} from './Playtest/src/hud.js';
   const $=id=>document.getElementById(id);
   $('menu').hidden=true;$('game').hidden=false;
   $('scope').getContext('2d',{willReadFrequently:true});$('radar').getContext('2d',{willReadFrequently:true});
   const o=new Ocean($('sky'),$('scope'),1);window.deckLab={o,T,hud:new Readout()};window.ready=o.prepare(()=>{});
  `}})).outputFiles[0].contents;
 browser=await load('playwright-core').chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-component-update','--disable-sync']});
 const full={browser:browser.version(),world:digest(a),bundle:digest(bundle),arms:{}};
 for(const arm of arms){
  const context=await browser.newContext({viewport:{width:1920,height:1080},deviceScaleFactor:1,serviceWorkers:'block',offline:true});
  const images={},files={}; const page=await context.newPage();
  page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,512));});
  page.on('websocket',()=>errors.push('socket prohibited'));
  await context.route('**/*',async route=>{
   const url=new URL(route.request().url()),path=url.pathname.slice(1)||'index.html';
   if(url.origin!==web||!(/^(?:index\.html|style\.css|mark\.svg|cards\/02\.jpg|flight\.js|fonts\/[\w-]+\.woff2|hull\/(?:lod\/)?\w+\.(?:glb|json)|surface\/\w+\.(?:png|hdr))$/.test(path))){errors.push(`blocked ${url}`);return route.abort();}
   const body=path==='flight.js'?Buffer.from(bundle):bytes(join(pathFor(arm),path));files[path]=digest(body);
   const type=({html:'text/html; charset=utf-8',css:'text/css',js:'text/javascript',json:'application/json',png:'image/png',jpg:'image/jpeg',woff2:'font/woff2',svg:'image/svg+xml'})[path.split('.').at(-1)]||'application/octet-stream';
   await route.fulfill({body,contentType:type});
  });
  await page.goto(web+'/',{waitUntil:'domcontentloaded',timeout:45000}).catch(e=>{console.error(Object.keys(files),errors);throw e});assert.deepEqual(errors,[]);
  const metrics=await page.evaluate(async()=>{
   await window.ready;await document.fonts.ready;
   const {o}=window.deckLab,r=o.r,gl=r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
   const meshes=o.weather.children.filter(m=>m.isMesh),parts=o.yard.deck;
   const total=fn=>meshes.reduce((n,m)=>n+fn(m.geometry),0);
   return {size:[gl.drawingBufferWidth,gl.drawingBufferHeight],gl:gl.getParameter(gl.VERSION),gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),
    quality:o.post.level,meshes:meshes.length,lods:o.yard.lods.size,parts:parts.length,triangles:total(g=>g.index.count/3),vertices:total(g=>g.attributes.position.count),
    largest:Math.max(...meshes.map(m=>m.geometry.attributes.position.count)),bufferBytes:total(g=>[g.index,...Object.values(g.attributes)].reduce((n,a)=>n+a.array.byteLength,0))};
  });
  assert.equal(metrics.quality,1);assert.equal(metrics.meshes,7);assert.equal(metrics.lods,4);assert.deepEqual(metrics.size,[1920,1080]);
  assert(metrics.triangles<=10500);assert.equal(files['hull/deck.json'],digest(bytes(join(dir,arm,'export/deck.json'))));
  console.log(arm,metrics);full.arms[arm]={metrics,files,images};
  for(const row of rows){
   const data=await page.evaluate(async p=>{
    const {o,hud,T}=window.deckLab;const trim={x:0,y:0},r=o.r,gl=r.getContext(),w=o.canvas.width,h=o.canvas.height;
    const hero=p.world.people.find(x=>x.id===p.id),ship=p.world.ships.find(x=>x.id===hero.ship);
    o.reset();hud.reset();hud.paint(p,ship,hero,'',0,trim);await document.fonts.ready;
    const random=Math.random;let seed=317;
    try{
     performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
     o.snapshot(p,ship,hero);
     for(let i=0;i<8;i++)o.draw(1/60,false,trim);
    }finally{delete performance.now;Math.random=random;}
    const {calls,triangles}=r.info.render,post=o.post;
    function projected(x,y,z){const q=o.weather.localToWorld(new T.Vector3(-x,y,z)).project(o.camera);return [Math.round((q.x+1)*w/2),Math.round((1-q.y)*h/2)];}
    const pins={};for(const tag of ['course','socket','airlock','lookout pedestal','station id','sheet fairlead'])pins[tag]=o.yard.deck.filter(p=>p.tag===tag).map(p=>projected(p.x,p.y+p.h/2,p.z));
    const holes=p.world.holes.map(b=>({xy:projected(b.outlet.x,b.outlet.y+.13,b.outlet.z),worker:b.worker,done:b.done,visible:o.fx.scars.get(b.id)?.visible}));
    const scope=o.ctx.getImageData(0,0,w,h).data;
    return {design:ship.design,frame:p.world.frame,view:p.name,crew:o.people.size,room:hero.room,position:[hero.x,hero.z],eye:o.camera.position.toArray(),
     pose:o.camera.quaternion.toArray(),fov:o.camera.fov,weather:o.weather.visible,near:!o.fleet.get(ship.id).distant,signals:o.stations.upper.mesh.visible,holes,pins,
     calls,triangles,gl:gl.getError(),step:post.step,hud:document.querySelector('#hud').innerText,scope:await crypto.subtle.digest('SHA-256',scope).then(b=>[...new Uint8Array(b)].map(v=>v.toString(16).padStart(2,'0')).join(''))};
   },row);
   const name=`${row.name}-${arm}.png`;
   data.png=save(name,await page.screenshot({animations:'disabled'}));
   // After the actual capture, remove only gameplay indicators and count pixels they won in the depth test.
   data.witness=await page.evaluate(async()=>{
    const {o}=window.deckLab,{r,camera,scene,post}=o,w=o.canvas.width,h=o.canvas.height;
    const depth=()=>{const b=new Uint16Array(w*h*4);r.readRenderTargetPixels(post.b,0,0,w,h,b);return b;};
    const signals=o.stations.upper.mesh;const hidden=[signals,...o.fx.scars.values()].filter(x=>x.visible);
    const a=depth();const mask=new Uint8Array(w*h),byKind={};let won=0;
    for(const m of hidden){
     const kind=m===signals?'station':m.userData.drone.visible?'robot':'ring';
     m.visible=false;post.step=7;post.draw(scene,camera,.25);const b=depth();m.visible=true;
     let count=0;const id=1+Object.keys(byKind).length;
     for(let i=3;i<a.length;i+=4)if(a[i]<b[i]){mask[i>>2]=id;won++;count++;}
     byKind[kind]=(byKind[kind]||0)+count;
    }
    return {won,byKind,mask:await crypto.subtle.digest('SHA-256',mask).then(b=>[...new Uint8Array(b)].map(v=>v.toString(16).padStart(2,'0')).join('')),gl:r.getContext().getError()};
   });
   assert.deepEqual(errors,[]);assert.equal(data.gl,0);assert.equal(data.witness.gl,0);assert.equal(data.step,8);
   assert(data.near&&data.crew>0);
   if(row.name.startsWith('Hull')){
    assert(!data.weather&&data.room===1&&!data.signals);assert.equal(data.fov,51);assert.equal(data.witness.won,0);
   }else{
    assert(data.weather&&data.room===2);assert.equal(data.fov,56);assert(data.witness.won>30);
    if(['AtSocket','Repair'].includes(row.name))assert(data.witness.byKind.ring>50);
    if(['Robot','Repair'].includes(row.name))assert(data.witness.byKind.robot>50);
   }
   images[row.name]=data;console.log(row.name,data.calls,data.triangles,'visible marker pixels:',data.witness.won);
  }
  if(arm==='before'&&rows.at(-1).name==='Deck'){
   const time=await page.evaluate(timeScene,JSON.parse(bytes(join(dir,'after/export/deck.json'))));
   save('timer.json',JSON.stringify(time,null,2)+'\n');console.log('GPU:',time.pass??time.reason);
  }
  await context.close();
 }
 const aa=full.arms.before,bb=full.arms.after;
 assert.deepEqual(Object.keys(aa.files).sort(),Object.keys(bb.files).sort());
 assert.deepEqual(Object.keys(aa.files).filter(k=>aa.files[k]!==bb.files[k]),['hull/deck.json']);
 save('readings.json',JSON.stringify(full,null,2)+'\n');
 for(const n of Object.keys(aa.images)){
  const left=aa.images[n],right=bb.images[n];
  for(const k of ['eye','pose','fov','position','hud','scope','step','calls','holes','signals','witness'])assert.deepEqual(left[k],right[k],`${n}: ${k} drift`);
  for(const tag of ['socket','airlock','course','station id','lookout pedestal'])assert.deepEqual(left.pins[tag],right.pins[tag],`${n}: ${tag} drift`);
  if(left.weather){assert.notEqual(left.png,right.png);assert.equal(right.triangles-left.triangles,2*(bb.metrics.triangles-aa.metrics.triangles));}
  else {assert.equal(left.png,right.png,`${n}: exterior changed`);assert.equal(left.triangles,right.triangles);}
 }
 assert.deepEqual(errors,[]);
 console.log('Matched frames, camera, HUD, scope and depth-tested station / repair coverage.');
}finally{try{await browser?.close();}finally{rmSync(scratch,{recursive:true,force:true,maxRetries:5});}}
