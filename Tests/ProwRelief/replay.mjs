// Offline readback of the 04.4 release renderer. No game UI, socket, audio, user data or host.
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {gunzipSync} from 'node:zlib';
import assert from 'node:assert/strict';
import {unzipSync} from '../../Playtest/node_modules/three/examples/jsm/libs/fflate.module.js';
const root=fileURLToPath(new URL('../../',import.meta.url)),base=join(root,'Evidence/ProwRelief');
const [label,arm,...args]=process.argv.slice(2);
for(const a of [label,arm])assert.match(a,/^[a-zA-Z][\w-]{0,38}$/);
const out=join(base,label);mkdirSync(out);const inputs=join(base,'source');
const write=(name,b)=>writeFileSync(join(out,name),b,{flag:'wx'});
const sha=data=>createHash('sha256').update(data).digest('hex');
const manifest=JSON.parse(readFileSync(join(base,'input-sha256.json')));
const paths=Object.keys(manifest.flight),prefix='Builds/Playtest/Flight/';
const zip=unzipSync(readFileSync(join(root,'Builds/Milestones/Flight-04-4.zip')),{filter:t=>t.name.startsWith(prefix)&&paths.includes(t.name.slice(prefix.length))});
for(const name of paths)assert.equal(sha(zip[prefix+name]),manifest.flight[name],name);
const source=Buffer.from(zip[prefix+'flight.js']).toString('utf8');
const sentinel=';var Lr=new mc,p4=["Lean","High","Cinema"],ls=Number(localStorage';
assert.equal(source.split(sentinel).length,2);assert.equal(source.split('pu=class{constructor(e,t,n){this.canvas=e,this.scope=t').length,2);
const body=source.split(sentinel)[0]+';window.Ocean=pu;';
assert(!/new WebSocket|localStorage|sessionStorage/.test(body));
const packets=JSON.parse(readFileSync(join(inputs,'witness.json')));
const fleetRaw=readFileSync(join(root,'Evidence/FleetPerf/Release04-B/replay.tsv.gz'));
assert.equal(sha(fleetRaw),'97f59fac64f1d2a500cc4c14b1ca61ead2455c725b71dbfb1644e624818e3fcd');
const fleetLines=gunzipSync(fleetRaw).toString().split('\n');
packets.flash=JSON.parse(fleetLines[0].split('\t')[1]);
packets.noon=JSON.parse(fleetLines[12].split('\t')[1]);
const replay=readFileSync(join(root,'Evidence/Breakup/tape.jsonl.gz'));assert.equal(sha(replay),manifest.record['Evidence/Breakup/tape.jsonl.gz']);
packets.eye=gunzipSync(replay).toString().trim().split('\n').map(JSON.parse).find(row=>row.name==='coast'&&row.tag==='torn').eye;
const source24=readFileSync(join(base,arm,'Art/Shipyard/Web/24.glb'));
const far24=readFileSync(join(base,args.includes('--baked-lod')?arm:'source','Art/ShipLOD/Web/24.glb'));
const tool=createRequire(join(root,'Playtest/package.json'))('playwright-core');
const errors=[],served={};
for(const x of ['TEMP','TMP','TMPDIR'])process.env[x]=out;
const browser=await tool.chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-sync','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND','--disable-features=MediaRouter,Translate']});
try{
 const ctx=await browser.newContext({offline:true,viewport:{width:1600,height:900},deviceScaleFactor:1,serviceWorkers:'block',acceptDownloads:false,permissions:[]});
 await ctx.route('**/*',async route=>{
   try{
    const url=new URL(route.request().url()),name=url.pathname.slice(1);assert.equal(url.origin,'https://prow.invalid');
    if(!name)return await route.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope"></canvas>'});
    assert(paths.includes(name)&&name!=='flight.js',name);
    const bytes=name==='hull/24.glb'?source24:name==='hull/lod/24.glb'?far24:Buffer.from(zip[prefix+name]);
    served[name]=sha(bytes);return await route.fulfill({contentType:name.endsWith('.png')?'image/png':'application/octet-stream',body:bytes});
   }catch(e){errors.push(String(e));return route.abort();}
 });
 const page=await ctx.newPage();
 page.on('pageerror',ex=>{console.error(ex);errors.push(ex.message)});page.on('websocket',()=>errors.push('unexpected socket'));
 page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text().slice(0,450))}});
 await page.goto('https://prow.invalid/');
 await page.evaluate(()=>{for(const key of ['AudioContext','webkitAudioContext','WebSocket'])Object.defineProperty(window,key,{value:class{constructor(){throw Error('disallowed '+key)}}})});
 await page.addScriptTag({content:body});
 const driver=await page.evaluate(async packets=>{
  const o=window.o=new window.Ocean(document.querySelector('#sky'),document.querySelector('#scope'),1);
  await o.prepare(()=>{});const gl=o.r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
  window.packets=packets;
  return {renderer:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),webgl:gl.getParameter(gl.VERSION),size:[o.canvas.width,o.canvas.height],quality:o.level,post:o.post.level,lods:o.yard.lods.size};
 },packets);
 console.log(driver);assert.equal(driver.lods,4);assert.equal(driver.post,1);
 const reports={};
 const plans={helm:{orbit:[180,-4,32]},quarter:{orbit:[163,-6,35]},face:{eye:[0,1.95,25.92],look:[0,1.86,21.36]},oblique:{eye:[3.4,2.45,24.3],look:[.4,1.94,20.82]},
  broad:{eye:[6.6,2.12,23.04],look:[1.35,1.82,19.8]},hull:{orbit:[145,8,61]},belly:{orbit:[156,-32,45]},
  sun:{eye:[-.9,2.05,26.2],look:[0,1.8,21.5],tags:['noon']},
  flash:{eye:[-.9,2.05,26.2],look:[0,1.8,21.5],tags:['flash']},
  split:{orbit:[88,-5,124],tags:['sail36','approach21','lost','age24']},fracture:{eye:[1.8,2.3,26.55],look:[0,1.88,21.5],tags:['sail36','approach21','lost','age24','age60']},
  far:{orbit:[49,25,152],tags:['eye']},reenter:{orbit:[49,25,152],tags:['eye'],reenter:true}};
 const views=args.filter(k=>!k.startsWith('--'));if(!views.length)views.push(...Object.keys(plans));
 for(const name of views){
  const plan=plans[name];assert(plan,`unknown ${name}`);
  const {data,scope,...meta}=await page.evaluate(({eye,look,orbit=[180,-4,32],tags=['sail36'],reenter})=>{
   const {o,packets}=window,{camera,scene,r,canvas,post}=o,gl=r.getContext();
   let seed=385;const original=Math.random;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);performance.now=()=>1000;
   try{
    o.reset();[o.az,o.el,o.zoom]=orbit;
    const frames=[],trim={x:0,y:0};
    for(const tag of tags){
     const p=structuredClone(packets[tag]);const hand=p.world.people.find(a=>a.id===p.id);const home=p.world.ships.find(a=>a.id===hand.ship);
     o.snapshot(p,home,hand);o.draw(1/60,false,trim);frames.push(p.world.frame);
    }
    const ghost=o.fleet.get(['noon','flash'].includes(tags[0])?36:1),swaps=[ghost.distant];
    if(tags[0]==='eye'){
      o.draw(1/60,false,trim);swaps.push(ghost.distant);
      if(reenter){o.zoom=36;for(let i=0;i<12;i++){o.draw(1/60,false,trim);swaps.push(ghost.distant)}}
    }
    const bow=ghost.sections[0],cp=bow.position.clone(),local=(x,y,z)=>cp.clone().set(x,y,z).applyMatrix4(bow.matrixWorld);
    if(eye){camera.position.copy(local(...eye));camera.up.set(0,1,0).transformDirection(bow.matrixWorld);camera.lookAt(local(...look));camera.updateMatrixWorld()}
    const label=ghost.distant?'Bow_laminate':'Bow_brass',key=bow.getObjectByName(label);
    if(!key||!ghost.root.visible||!bow.visible||ghost.design!==24||!key.visible)throw Error('wrong model');
    const onScreen=(x,y,z)=>{const p=local(x,y,z).project(camera);return [(p.x+1)*canvas.width/2,(1-p.y)*canvas.height/2,p.z]};
    const anchor=onScreen(0,2.15,21.84);
    if(!(anchor[0]>0&&anchor[0]<canvas.width&&anchor[1]>0&&anchor[1]<canvas.height&&Math.abs(anchor[2])<1))throw Error('mask outside frame '+anchor);
    const use=new Set();ghost.model.traverseVisible(m=>{if(m.isMesh)use.add(m)});
    const draw=r.renderBufferDirect,tally={main:[0,0],bow:[0,0],shadow:[0,0],batch:{}};
    // Unmodified camera and pose, reset temporal history. Include a full matched jitter sequence.
    post.step=0;post.flow.reset();
    for(let j=0;j<7;j++){r.info.reset();post.draw(scene,camera,1/60)}
    r.renderBufferDirect=function(cam,sc,g,mat,obj,group){
     if(use.has(obj)){
       const count=(group?.count??g.index?.count??g.attributes.position.count)/3;
       const total=cam===camera?tally.main:tally.shadow;total[0]++;total[1]+=count;
       if(cam===camera&&obj.parent===bow){tally.bow[0]++;tally.bow[1]+=count;tally.batch[obj.name]=count}
     }
     return draw.apply(this,arguments);
    };
    try{r.info.reset();post.draw(scene,camera,1/60)}finally{r.renderBufferDirect=draw;}
    const data=canvas.toDataURL('image/png').split(',')[1],scope=!eye?o.scope.toDataURL('image/png').split(',')[1]:null;
    const glError=gl.getError();if(glError||gl.isContextLost())throw Error('GL '+glError);
    const {calls,triangles}=r.info.render;
    const packet=packets[tags.at(-1)],subject=ghost.s.id;
    const witness={subject,controlled:packet.ui.ship,room:packet.ui.room,ships:packet.world.ships.length,worldBreaches:packet.world.holes.length,source:tags,mode:eye?'inspection':'Orbit'};
    return {data,scope,anchor,frames,swaps,witness,tier:ghost.distant?'far':'near',state:ghost.s.mode,remaining:ghost.s.wreck,section:bow.name,sections:ghost.sections.map(p=>p.name),local:bow.matrix.toArray(),world:bow.matrixWorld.toArray(),camera:camera.matrixWorld.toArray(),projection:camera.projectionMatrix.toArray(),distance:camera.position.distanceTo(ghost.root.position),fov:camera.fov,tally,total:{calls,triangles},glError,holes:ghost.damage.rev,screenEyes:[onScreen(-.446,2.447,22.13),onScreen(.446,2.447,22.13)]};
   }finally{Math.random=original;delete performance.now}
  },plan);
  const png=Buffer.from(data,'base64');write(name+'.png',png);
  if(scope){const bytes=Buffer.from(scope,'base64');write(name+'-scope.png',bytes);meta.scopeSha=sha(bytes)}
  reports[name]={...meta,plan,sha:sha(png)};
  console.log(name,meta.tier,meta.state,meta.tally.main,meta.tally.bow,'at',meta.anchor.slice(0,2).map(Math.round),meta.swaps);
  assert(meta.tally.bow[0]>0&&meta.section==='Bow');assert.equal(meta.tier,name==='far'?'far':'near');
  if(name==='reenter')assert(meta.swaps.includes(true));
 }
 assert.deepEqual(errors,[]);assert.equal(Object.keys(served).length,paths.length-1);
 write('report.json',JSON.stringify({arm,browser:browser.version(),script:sha(readFileSync(fileURLToPath(import.meta.url))),driver,served,errors,shipyardSha:sha(source24),releaseSha:sha(source),prefixSha:sha(body),breakup:sha(replay),fleetPerf:sha(fleetRaw),packets:sha(JSON.stringify(packets)),reports},null,2));
}finally{await browser.close()}
