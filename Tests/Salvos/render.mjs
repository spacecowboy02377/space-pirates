// Bundle in memory and fulfil approved local art only. No HTTP server or game process.
import assert from 'node:assert/strict';
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url));
const out=join(root,'Evidence/Salvos'),obj=join(root,'Tests/Salvos/obj');
mkdirSync(out,{recursive:true});mkdirSync(join(obj,'tmp'),{recursive:true});
process.env.TMP=process.env.TEMP=process.env.TMPDIR=join(obj,'tmp');
const trace=readFileSync(join(obj,'volley.jsonl'),'utf8').trim().split(/\r?\n/).map(s=>JSON.parse(s));
const cap=JSON.parse(readFileSync(join(obj,'cap.json'),'utf8'));
const sample=(design,frame,step=0)=>trace.find(w=>w.design===design&&w.frame===frame&&w.step===step);
const bundle=await build({absWorkingDir:root,entryPoints:['Tests/Salvos/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],
 bundle:true,write:false,platform:'browser',target:'chrome110',format:'esm'});
const chrome=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 headless:true,args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking']});
const errors=[];
try{
 const tab=await chrome.newPage({viewport:{width:1600,height:900},serviceWorkers:'block'});
 tab.on('pageerror',e=>{console.error(e);errors.push(e.message);});
 tab.on('console',m=>{if(m.type()==='error'){console.error(m.text());errors.push(m.text());}});
 await tab.route('**/*',route=>{
  const u=new URL(route.request().url());if(u.hostname!=='salvos.test')return route.abort();
  if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas></canvas><script type="module" src="/studio.js"></script>'});
  if(u.pathname==='/studio.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
  if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
  const match=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);if(!match)return route.abort();
  const [,type,file]=match;
  const dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
  return route.fulfill({path:join(root,dir,file)});
 });
 await tab.goto('http://salvos.test/');
 const device=await tab.evaluate(()=>window.ready);console.log(device);assert.ok(device.hdr);
 const study=(p)=>tab.evaluate(p=>window.shot(p),p);
 const decode=image=>Buffer.from(image.split(',')[1],'base64');
 const save=(file,image)=>{const data=decode(image);assert.ok(data.length>1000);writeFileSync(file,data);};
 const views=[
  ['02-port',2,1,[26,6,-27],[8,1,1],38],
  ['05-gallery',5,1,[27,4,22],[9,1,1],38],
  ['10-flash',10,1,[14,2,13],[7,0,5],39],
  ['24-broadside',24,2,[36,13,-38],[16,1,0],40.5],
  ['24-bow',24,1,[18,6,36],[0,3,25],33],
  ['24-lean',24,2,[36,13,-38],[16,1,0],40.5,0],
  ['10-orbit',10,3,[34,58,-48],[15,5,2],46]
 ];
 const report={device,stills:{},rounds:[]};
 if(!process.argv.includes('--clip-only')){
  for(const [name,design,frame,eye,center,fov,quality=1] of views){
   const args={w:sample(design,frame),eye,center,fov,quality};
   const off=await study({...args,skip:true});const {image,...data}=await study(args);
   save(join(out,name+'.png'),image);save(join(obj,name+'-off.png'),off.image);
   assert.equal(data.calls-off.calls,1);assert.equal(data.tris-off.tris,args.w.count/2);
   assert.equal(data.gain,quality?3.8:1.06);assert.equal(data.writesVelocity,false);
   report.stills[name]={...data,extraTris:data.tris-off.tris,extraCalls:data.calls-off.calls};
   console.log(`${name}: ${data.tris} tris, ${data.calls} draws, +${data.tris-off.tris} tris / +1 draw`);
  }
  for(let k=0;k<5;k++){
   const {image,...data}=await tab.evaluate(p=>window.detail(p),{w:sample(24,9),k});
   save(join(obj,`round-${k}.png`),image);assert.equal(data.extraCalls,1);assert.equal(data.extraTris,data.expectedTris);report.rounds.push(data);
  }
  const flights=readFileSync(join(obj,'moving.jsonl'),'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
  report.hits=flights.map(({kind,design,speed,start,launch,muzzle,snapshots,impact,path,atHit,travelled,worst,frames})=>{
   const first=snapshots[0].ships[1],last=snapshots.at(-1).ships[1];
   const travel=Math.hypot(atHit.x-start.x,atHit.y-start.y,atHit.z-start.z);
   assert.ok(travel>3&&Math.abs(travel-travelled)<.001);
   assert.equal(last.lastHit,snapshots[0].ships[0].id);assert.ok(last.hull<first.hull);
   return {kind,design,speed,start,atHit,muzzle,launch,packets:snapshots.length,travel,impact,ticks:path.length,
    hullBefore:first.hull,hullAfter:last.hull,referenceTicks:frames,maxPredictionErrorM:worst};
  });
  const missile=flights.find(row=>row.kind===1);report.crossing=[];
  for(const {image,control,...data} of await tab.evaluate(t=>window.crossing(t),missile)){
   const name=`crossing-${data.frame}`;save(join(obj,name+'.png'),image);save(join(obj,name+'-off.png'),control);
   assert.equal(data.extraCalls,data.head?1:0);assert.equal(data.visible,!!data.head);
   report.crossing.push(data);
  }
  assert.equal(report.crossing.length,4);assert.equal(report.crossing.at(-1).head,null);
 }
 if(process.argv.includes('--clip')||process.argv.includes('--clip-only')){
  const encoder=spawn('ffmpeg',['-y','-loglevel','error','-framerate','30','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0',
   '-an','-c:v','libx264','-threads','4','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart',join(out,'salvos-flight.mp4')],{stdio:['pipe','ignore','inherit']});
  const done=once(encoder,'close');let frames=0;
  try{
   for(const [design,eye,center,fov] of [[2,[26,6,-27],[8,1,1],38],[5,[27,4,22],[9,1,1],38],[10,[13,1.2,11],[7,0,5],36],[24,[35,12,-33],[13,2,1],38]]){
    for(let i=0;i<36;i++){
     const w=sample(design,Math.floor(i/4),i%4),d=i/35;
     const {image}=await study({w,eye:[eye[0]+16*d,eye[1]+4*d,eye[2]-7*d],center:[center[0]+23*d,center[1],center[2]],fov:fov+5*d,movie:true});
     if(!encoder.stdin.write(decode(image)))await once(encoder.stdin,'drain');frames++;
    }
   }
  }finally{encoder.stdin.end();assert.equal((await done)[0],0);}
  console.log(`${frames} silent WebGL frames, 120 Hz sampling played at 30 fps`);
 }
 report.cap=await tab.evaluate(w=>window.cost(w),cap);const m=report.cap;
 assert.equal(m.calls,1);assert.equal(m.idleCalls,0);assert.equal(m.quietCalls,0);assert.equal(m.tris,cap.count/2);assert.equal(m.error,0);assert.deepEqual(errors,[]);
 console.log(`96 shots, 1280x720 FX only: ${m.ms.toFixed(3)} ms/draw (${m.reps} frames incl. final readback), ${m.tris} tris, ${m.calls} call; idle ${m.idleCalls}, stable resources`);
 if(!process.argv.includes('--clip-only'))writeFileSync(join(out,'webgl.json'),JSON.stringify(report,null,2));
}finally{await chrome.close();}
