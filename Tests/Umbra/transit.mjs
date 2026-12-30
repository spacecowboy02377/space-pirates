// Record the unchanged Flight renderer at the game's 30 Hz with real Free mode input tapes.
// Only the orbit camera changes, as in a mouse drag. Warm TAA for 16 ticks before each take.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const load=createRequire(join(play,'package.json'));
const frames=JSON.parse(readFileSync(resolve(process.argv[2]),'utf8')),dir=resolve(process.argv[3]);
const assets=resolve(process.argv[4]||join(root,'Builds/Playtest/Flight'));
mkdirSync(dir);
const code=await load('esbuild').build({absWorkingDir:play,bundle:true,write:false,platform:'browser',target:'chrome110',minify:true,
  stdin:{resolveDir:play,contents:`import {Ocean} from './src/stage.js';window.Ocean=Ocean;`}});
const browser=await load('playwright-core').chromium.launch({headless:true,
  executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking']});
try{
 const errors=[],captures=[];
 const context=await browser.newContext({viewport:{width:1920,height:1080},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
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
  const o=new window.Ocean(document.querySelector('#sky'),document.querySelector('#scope'),2);
  const check=(p,msg)=>{if(!p)throw Error(msg);};
  await o.prepare(()=>{});
  const {r,scene,camera,post,canvas,cabin}=o,gl=r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
  check(gl instanceof WebGL2RenderingContext&&post.level===2,'requires HDR WebGL2');
  check(canvas.width===1920&&canvas.height===1080,'incorrect framebuffer');
  let seed=359,now=1000,last=-1;
  performance.now=()=>now;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
  const orbit={'02-dusk':[46,69,27,21,59],'24-dawn':[120,145,28,21,60],'05-dusk':[84,51,17,24,61],'10-dawn':[142,105,18,24,78]};
  window.at=(name,i,save)=>{
   if(!i){o.reset();last=-1;}
   const packet=frames[name][i],h=packet.world.people.find(p=>p.id===packet.id),home=packet.world.ships.find(s=>s.id===h.ship);
   const tick=packet.world.frame;
   check(h.room===1&&home.design===Number(name.slice(0,2))&&(!i||last===tick-1),'bad helm frame');
   last=tick;now+=1000/30;
   const [a,b,c,d,zoom]=orbit[name],t=(i-16)/119;
   o.az=a+(b-a)*t;o.el=c+(d-c)*t;o.zoom=zoom;
   o.snapshot(packet,home,h);o.draw(1/30,false,{x:0,y:0});
   check(!gl.isContextLost()&&!gl.getError()&&post.step===i+1,'render or history error');
   return {name,tick,calls:r.info.render.calls,triangles:r.info.render.triangles,angle:o.az,tilt:o.el,zoom:o.zoom,
    image:save?canvas.toDataURL('image/jpeg',.987).split(',')[1]:null};
  };
  return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),quality:o.level,width:canvas.width,height:canvas.height};
 },frames);
 const proof=process.argv.includes('--proof');
 for(const name of ['02-dusk','24-dawn','05-dusk','10-dawn']){
  assert.equal(frames[name].length,136);
  for(let i=0;i<136;i++){
   const save=i>=16&&(!proof||[16,76,135].includes(i));
   const {image,...row}=await page.evaluate(args=>window.at(...args),[name,i,save]);
   if(image){const filename=proof?`${name}-${i}.jpg`:String(captures.length).padStart(4,'0')+'.jpg';
    writeFileSync(join(dir,filename),Buffer.from(image,'base64'),{flag:'wx'});captures.push({...row,filename});}
   if(errors.length)throw Error(errors.join('\n').slice(0,2200));
  }
  console.log(name,frames[name][16].world.frame,'to',frames[name][135].world.frame);
 }
 assert.equal(captures.length,proof?12:480);
 writeFileSync(join(dir,'frames.json'),JSON.stringify({browser:browser.version(),...info,captures,errors},null,2));
 assert.deepEqual(errors,[]);console.log('PASS',info,captures.length,'WebGL frames');
}finally{await browser.close();}
