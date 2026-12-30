// Local asset fulfilment only. No server, game socket, player save, or published build.
import assert from 'node:assert/strict';
import {mkdirSync,writeFileSync} from 'node:fs';
import {execFileSync,spawn} from 'node:child_process';
import {once} from 'node:events';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/Grapnels');
const sequence=execFileSync('dotnet',[join(root,'Tests/Grapnels/bin/Release/net8.0/Check.dll'),'--web'],{encoding:'utf8',maxBuffer:4000000}).trim().split(/\r?\n/).map(row=>JSON.parse(row));
const bundle=await build({absWorkingDir:root,entryPoints:['Tests/Grapnels/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],bundle:true,write:false,platform:'browser',target:'chrome110',format:'esm'});
mkdirSync(out,{recursive:true});
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking']});
try{
 const tab=await browser.newPage({viewport:{width:1440,height:810},serviceWorkers:'block'}),errors=[];
 tab.on('pageerror',e=>errors.push(e.message));tab.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 await tab.route('**/*',async route=>{
  const u=new URL(route.request().url());if(u.origin!=='http://grapnels.test')return route.abort();
  if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><canvas></canvas><script type="module" src="/study.js"></script>'});
  if(u.pathname==='/study.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
  if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
  const m=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);if(!m)return route.abort();
  const [,type,file]=m,dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
  return route.fulfill({path:join(root,dir,file)});
 });
 await tab.goto('http://grapnels.test/');
 const ready=await tab.evaluate(()=>window.ready);assert(ready,errors.join('\n'));console.log(ready);
 const stats=await tab.evaluate(seq=>window.parity(seq),sequence);console.log('Managed vs WebGL',stats);
 assert.equal(stats.snapshots,sequence.length);assert(stats.maxError<.002);
 if(process.argv.includes('--clip')){
  const encoder=spawn('ffmpeg',['-y','-loglevel','error','-framerate','30','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0','-an','-c:v','libx264','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart',join(out,'crossing.mp4')],{stdio:['pipe','ignore','inherit']});
  const done=once(encoder,'close');let frames=0;
  try{
   for(const key of ['broadside','bow']){
    const rows=sequence.filter(x=>x.key===key);
    for(const row of [...Array(7).fill(rows[0]),...rows,...Array(7).fill(rows.at(-1))]){
     const img=await tab.evaluate(row=>window.video(row),row);
     if(!encoder.stdin.write(Buffer.from(img.split(',')[1],'base64')))await once(encoder.stdin,'drain');frames++;
    }
   }
  }finally{encoder.stdin.end();assert.equal((await done)[0],0);}
  console.log(`crossing.mp4: ${frames} real WebGL frames`);
 }else{
  for(const [name,key,tick,view,quality] of [['quiet','broadside',0,'pair',1],['spread','broadside',11,'pair',1],['latched','broadside',32,'pair',1],['released','broadside',43,'pair',1],['deck','broadside',22,'deck',1],['claw','broadside',23,'detail',1],['bow','bow',14,'pair',1],['boarding-lean','bow',21,'deck',0]]){
   const rows=sequence.filter(row=>row.key===key&&row.ticks<=tick);
   const {image,gl,calls,tris,draws,triangles}=await tab.evaluate(args=>window.study(...args),[rows,view,quality]);
   assert.equal(gl,0);assert(tris>100000);assert.equal(draws,tick&&tick<43?1:0);assert(triangles<=600);
   const frame=Buffer.from(image.split(',')[1],'base64');assert(frame.length>10000);writeFileSync(join(out,name+'.png'),frame);
   console.log(`${name}: +${draws} call, +${triangles} triangles; frame ${calls} calls, ${tris} triangles`);
  }
 }
 assert.deepEqual(errors,[]);
}finally{await browser.close();}
