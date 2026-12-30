// Test proposed Vessel hooks in-memory; never modify or serve the live app.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/CanvasWind');
const surveys=JSON.parse(readFileSync(join(out,'managed.json')));
const integration={name:'canvas-wind-vessel',setup(builder){
 builder.onLoad({filter:/[/\\]ships\.js$/},({path})=>{
  let text=readFileSync(path,'utf8');
  if(text.includes('new CanvasWind('))return;
  for(const [before,after] of [
   ['this.damage=new Damage(this.root,this.sections);','$&this.canvasWind=new CanvasWind(this.model,this.damage);'],
   ['frame(w,dt,hidden,overhead,local){','frame(w,dt,hidden,overhead,local,range=local?0:Infinity){'],
   ['if(k>=5&&!split)part.rotateX(.008*Math.sin(t*1.8+k)+.03*a.pitch);',''],
   ['this.damage.update(w,a.id);','this.canvasWind.update(w,a,overhead?Infinity:range,dt);'],
   ['this.damage.dispose();','this.canvasWind.dispose();$&']]){
   assert.ok(text.includes(before),'Refresh integration hook: '+before);text=text.replace(before,after);
  }
  return {contents:`import {CanvasWind} from './canvas-wind.js';\n${text}`,loader:'js'};
 });
}};
const bundle=await build({absWorkingDir:root,entryPoints:['Tests/CanvasWind/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],
 plugins:[integration],bundle:true,write:false,platform:'browser',target:'chrome110',format:'esm'});
const scratch=join(root,'Tests/CanvasWind/obj');
process.env.TMP=process.env.TEMP=process.env.TMPDIR=scratch;
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
 args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking','--disable-sync','--disable-component-update',
  '--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio']});
try{
 const tab=await browser.newPage({viewport:{width:1280,height:720},serviceWorkers:'block'}),errors=[];
 tab.on('pageerror',e=>{console.error(e);errors.push(e.message);});
 tab.on('console',e=>{if(e.type()==='error'){console.error(e.text());errors.push(e.text());}});
 await tab.route('**/*',route=>{
  const u=new URL(route.request().url());if(u.hostname!=='canvaswind.test')return route.abort();
  if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas></canvas><script type="module" src="/studio.js"></script>'});
  if(u.pathname==='/studio.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
  if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
  const match=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);if(!match)return route.abort();
  const [,type,file]=match,dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
  return route.fulfill({path:join(root,dir,file)});
 });
 await tab.goto('http://canvaswind.test/');
 const result={renderer:await tab.evaluate(()=>window.ready),shots:[],uploads:[],errors};console.log(result.renderer);
 const image=async spec=>{
  const {url,...info}=await tab.evaluate(q=>window.capture(q),spec);
  assert.equal(info.error,0);assert.ok(info.triangles>100000);
  return [Buffer.from(url.split(',')[1],'base64'),info];
 };
 if(process.argv.includes('--clip')){
  const actual=surveys.find(s=>s.design===24).actual;
  await tab.evaluate(a=>window.setup(a),actual);
  const encoder=spawn('ffmpeg',['-y','-hide_banner','-loglevel','error','-framerate','30','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0',
    '-an','-c:v','libx264','-crf','15','-threads','4','-pix_fmt','yuv420p','-movflags','+faststart',join(out,'24-gust-impact.mp4')],{stdio:['pipe','ignore','inherit']});
  const done=once(encoder,'close');
  try{
   for(let frame=0;frame<120;frame++){
    const [bytes]=await image({frame,torn:frame>=actual.frame,quality:1,clip:true});
    if(!encoder.stdin.write(bytes))await once(encoder.stdin,'drain');
   }
  }finally{encoder.stdin.end();assert.equal((await done)[0],0);}
  console.log('120 fixed-camera frames with actual lance breach on frame '+actual.frame);
 }else{
  for(const {design,actual,panels} of surveys){
   const code=String(design).padStart(2,'0');await tab.evaluate(a=>window.setup(a),actual);
   for(const [name,frame,torn,off,quality,wide] of [
    ['rest',12,false,true],['gust-a',12,false],['gust-b',37,false],
    ['hole-rest',69,true,true],['hole-a',69,true],['hole-b',93,true],['repaired',12,false],
    ['profile',37,false,false,1,true]
   ]){
    const [bytes,info]=await image({frame,torn,off,quality,wide});
    writeFileSync(join(out,`${code}-${name}.png`),bytes);result.shots.push({code,name,frame,...info});
   }
   const test=await tab.evaluate(()=>window.exercise());assert.equal(test.status,'pass');
   assert.equal(test.streams,2*panels.length);assert.equal(test.bytesPerPose,panels.reduce((total,p)=>total+p.count*24,0));
   result.uploads.push({design,...test});
   console.log(code,'capture set, split, deck, distance and release OK');
  }
  writeFileSync(join(out,'render.json'),JSON.stringify(result,null,2));
 }
 assert.deepEqual(errors,[]);
}finally{await browser.close();}
