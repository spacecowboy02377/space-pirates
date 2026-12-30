// Render real ships in an isolated Chromium tab. Fulfil local files in memory:
// no game server, gameplay socket, network access or writes to Builds/.
import assert from 'node:assert/strict';
import {mkdirSync, readFileSync, writeFileSync} from 'node:fs';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url));
const evidence=join(root,'Evidence/Wakes');mkdirSync(evidence,{recursive:true});
const bundle=await build({absWorkingDir:root,entryPoints:['Tests/Wakes/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],
 bundle:true,write:false,platform:'browser',target:'chrome110',format:'esm'});
const chrome=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 headless:true,args:['--enable-webgl','--ignore-gpu-blocklist']});
try {
 const tab=await chrome.newPage({viewport:{width:1440,height:810},serviceWorkers:'block'});
 const errors=[];
 tab.on('pageerror',e=>{console.error(e);errors.push(e.message);});
 tab.on('console',m=>{if(m.type()==='error'){console.error(m.text());errors.push(m.text());}});
 await tab.route('**/*',async route=>{
  const u=new URL(route.request().url());if(u.hostname!=='wakes.test')return route.abort();
  if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><canvas></canvas><script type="module" src="/studio.js"></script>'});
  if(u.pathname==='/studio.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
  if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
  const match=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);
  if(!match)return route.abort();
  const [,type,file]=match;
  const dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
  return route.fulfill({path:join(root,dir,file)});
 });
 await tab.goto('http://wakes.test/');
 const renderer=await tab.evaluate(()=>window.ready);console.log(renderer);
 const studies=[
  ['24-transom',24,[0,-1.72,-33],[0,-1.72,-20.4],34,1,0,0],
  ['24-quarter',24,[16,1,-31],[0,-1.6,-20.5],31,1,1,0],
  ['24-side',24,[20,-2.8,-21.3],[0,-1.8,-19],32,1,0,-1],
  ['24-high',24,[-8,11,-29],[0,-1.7,-21.5],35,.62,0,0],
  ['24-trim',24,[11,-3.6,9.4],[3.85,-2.5,14.9],32,0,1,0],
  ['24-trim-off',24,[11,-3.6,9.4],[3.85,-2.5,14.9],32,0,-1,0],
  ['24-trim-pulse',24,[11,-3.6,9.4],[3.85,-2.5,14.9],32,0,1,0,1,.135],
  ['24-sailing',24,[46,1,-47],[0,9,-2],44,1,0,-1],
  ['02-quarter',2,[17,-2,-34],[0,-3.1,-21.5],34,1,1,0],
  ['05-quarter',5,[17,-.35,-34],[0,-.8,-21.5],35,1,1,0],
  ['10-quarter',10,[17,-.35,-34],[0,-.8,-21.5],35,1,1,0],
  ['02-trim',2,[12,-3.6,10],[4.45,-2.6,15.5],32,0,1,0],
  ['24-idle',24,[16,1,-31],[0,-1.6,-20.5],31,0,0,0],
  ['24-lean',24,[16,1,-31],[0,-1.6,-20.5],31,1,1,0,0]
 ];
 const requested=process.argv.slice(2);
 const shots=studies.filter(([name])=>!requested.length||requested.includes(name));
 if(requested[0]==='--clip'){
  const trace=readFileSync(requested[1],'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
  const encoder=spawn('ffmpeg',['-y','-loglevel','error','-framerate','30','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0',
   '-an','-c:v','libx264','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart',join(evidence,'24-helm.mp4')],{stdio:['pipe','ignore','inherit']});
  const done=once(encoder,'close');
  try{
   for(const row of trace){
    const image=await tab.evaluate(sample=>window.fly(sample),row);
    if(!encoder.stdin.write(Buffer.from(image.split(',')[1],'base64')))await once(encoder.stdin,'drain');
   }
  }finally{encoder.stdin.end();assert.equal((await done)[0],0);}
  console.log(`${trace.length} frames: 30 Hz World input → Unity and Three.js length, opacity, gain within 0.001`);
 }else assert(shots.length>0);
 for(const [name,...args] of shots){
  const result=await tab.evaluate(args=>window.study(...args),args);
  assert.equal(result.error,0);assert.ok(result.tris>100000);
  const frame=Buffer.from(result.image.split(',')[1],'base64');assert.ok(frame.length>10000);
  writeFileSync(join(evidence,name+'.png'),frame);console.log(`${name}: ${result.tris} triangles / ${result.calls} draws / ${frame.length} B`);
 }
 assert.deepEqual(errors,[]);
}finally{await chrome.close();}
