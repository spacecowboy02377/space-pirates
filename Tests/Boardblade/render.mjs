// No port, URL fetches, stored profile, audio or saves. Intercept local assets from
// the same source paths as build.mjs, and resolve ONLY the two exercise modules privately.
import {readFileSync,writeFileSync,mkdtempSync,mkdirSync,rmSync} from 'node:fs';
import {createRequire} from 'node:module';
import {createHash} from 'node:crypto';
import {join,resolve,basename} from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest'),out=join(root,'Evidence/Boardblade');
const load=createRequire(join(play,'package.json')),{chromium}=load('playwright-core'),{build}=load('esbuild');
const hash=b=>createHash('sha256').update(b).digest('hex');
const tag=process.argv[2],selector=process.argv.slice(3);assert.ok(['stock','trial','live'].includes(tag));
const dest=join(out,tag,'shots');mkdirSync(dest,{recursive:true});
const files={},errors=[],takes={},site='https://boardblade.invalid';
const data=readFileSync(join(out,'takes.jsonl'),'utf8');
for(const row of data.trim().split(/\r?\n/)){const a=JSON.parse(row);(takes[a.key]??={})[a.t]=a;}
const recordedRead=path=>{const b=readFileSync(path);files[path.slice(root.length).replaceAll('\\','/')]=hash(b);return b;};
const privateDir=tag==='live'?join(play,'src'):join(out,tag,'Playtest/src');
const bundle=await build({bundle:true,platform:'browser',format:'esm',target:'chrome110',write:false,minify:true,absWorkingDir:play,metafile:true,
 stdin:{contents:readFileSync(new URL('view.js',import.meta.url),'utf8'),resolveDir:play,sourcefile:'offline.js'},
 plugins:[{name:'boardblade',setup(b){
  b.onLoad({filter:/[\\/](?:fencing|PoseRig)\.js$/},args=>({contents:recordedRead(join(privateDir,basename(args.path))),resolveDir:join(play,'src')}));
 }}]});
for(const f of Object.keys(bundle.metafile.inputs))if(f.startsWith('src/')&&!/\/(?:fencing|PoseRig)\.js$/.test(f))recordedRead(join(play,f));
const resources=join(root,'Unity/Assets/Resources');
function location(name){
 const fixed={'':'Playtest/src/index.html','mark.svg':'Art/Insignia/framed.svg','style.css':'Playtest/src/style.css','cards/02.jpg':'Unity/Assets/Resources/Cards/02.jpg'};
 if(Object.hasOwn(fixed,name))return resolve(root,fixed[name]);
 if(/^surface\/\w+\.(png|hdr)$/.test(name))return join(resources,'Surface',basename(name));
 if(/^hull\/(deck|cabin|robot)\.json$/.test(name))return join(root,'Art/Fitout',basename(name));
 if(/^hull\/(Captain|Officer|Crew|Market|Port)\.glb$/.test(name))return join(root,'Art/Harbor/Web',basename(name));
 if(/^hull\/(lod\/)?(02|05|10|24)\.glb$/.test(name))return join(root,name.startsWith('hull/lod')?'Art/ShipLOD/Web':'Art/Shipyard/Web',basename(name));
 const font=name.match(/^fonts\/(cinzel|barlow-condensed|ibm-plex-mono)\.woff2$/)?.[1];
 if(font)return join(play,'node_modules/@fontsource',font,'files',`${font}-latin-${font==='ibm-plex-mono'?400:600}-normal.woff2`);
 throw Error('not a local input: '+name);
}
const scratch=mkdtempSync(join(out,'browser-'));process.env.TMP=process.env.TEMP=process.env.TMPDIR=scratch;
let browser;
try{
 browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--disable-background-networking','--disable-gpu-shader-disk-cache','--disable-component-update','--disable-sync','--disable-breakpad','--no-first-run','--host-resolver-rules=MAP * ~NOTFOUND','--enable-webgl','--ignore-gpu-blocklist','--mute-audio']});
 const ctx=await browser.newContext({viewport:{width:1600,height:900},deviceScaleFactor:1,offline:true,permissions:[],serviceWorkers:'block'});
 await ctx.route('**/*',async r=>{try{
  const u=new URL(r.request().url());assert.equal(u.origin,site);const name=decodeURIComponent(u.pathname.slice(1));
  const body=name==='flight.js'?Buffer.from(bundle.outputFiles[0].contents):recordedRead(location(name));
  const type=({'':'text/html; charset=utf-8',css:'text/css',js:'application/javascript',woff2:'font/woff2',svg:'image/svg+xml',jpg:'image/jpeg',json:'application/json',png:'image/png'})[name.split('.').at(-1)]||'application/octet-stream';
  await r.fulfill({body,contentType:type});
 }catch(e){errors.push(String(e));console.error(String(e));await r.abort();}});
 const page=await ctx.newPage();page.on('requestfailed',req=>console.error(req.url(),req.failure()));page.on('response',r=>{if(!r.url().includes('hull')&&!r.url().includes('surface'))console.log(r.status(),r.url());});page.on('pageerror',e=>{errors.push(e.message);console.error(e.message);});page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text().slice(0,450));}});page.on('websocket',()=>errors.push('unexpected socket'));
 await page.goto(site+'/',{waitUntil:'commit'});await page.waitForFunction(()=>window.boot!=null);const meta=await page.evaluate(()=>window.boot());console.log(meta);assert.equal(meta.level,1);
 for(const key of selector.length?selector:Object.keys(takes)){
  assert.ok(takes[key]);await page.evaluate(rows=>window.begin(rows),takes[key]);
  const list=[];
  for(let i=-24;i<=33;i++){
   const frame=await page.evaluate(i=>window.advance(i),i);
   if(i===-24)await page.evaluate(()=>document.fonts.ready);
   if(i>=-1)list.push(frame);
   if([-1,0,3,6,9,12,15,18,24,30].includes(i)){
    const full=[-1,6,15,30].includes(i);
    await page.screenshot({path:join(dest,`${key}-${i}.png`),...(full?{}:{clip:{x:480,y:190,width:640,height:440}}),timeout:15000});
   }
  }
  assert.deepEqual(errors,[]);writeFileSync(join(dest,key+'.json'),JSON.stringify({key,meta,frames:list,files,inputs:hash(data),bundle:hash(bundle.outputFiles[0].contents),errors},null,2));
  console.log(key,'active frames',list.filter(f=>f.line.length).length,'origin',list[7].edge,'HP',list[7].hp,'calls',list[7].calls);
 }
}finally{try{await browser?.close();}finally{rmSync(scratch,{recursive:true,force:true,maxRetries:5});}}
