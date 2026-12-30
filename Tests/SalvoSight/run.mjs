// Standalone Ocean, not the Flight app. Only the staged geometry and surfaces are readable.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync,mkdirSync,realpathSync} from 'node:fs';
import {createRequire} from 'node:module';
import {resolve,join,relative} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url));
const play=join(root,'Playtest'), load=createRequire(join(play,'package.json'));
const {chromium}=load('playwright-core'),{build}=load('esbuild');
const dir=process.env.TMPDIR;
assert(dir && /SalvoSight/i.test(dir),'Use a dedicated SalvoSight scratch directory');
const out=join(dir,'frames'); mkdirSync(out,{recursive:true});
const stage=process.env.SIGHT_STAGE||'P';assert(['P','O'].includes(stage));
const site=realpathSync(join(root,`Evidence/Builds/Stage-${stage}/Flight`));
const sha=b=>createHash('sha256').update(b).digest('hex');
const es={absWorkingDir:play,bundle:true,format:'esm',write:false,platform:'browser',target:'chrome110',minify:true,legalComments:'eof'};
const packaged=sha(readFileSync(join(site,'flight.js')));
const full=await build({...es,entryPoints:['src/flight.js']});
const source=sha(full.outputFiles[0].contents);
const driver=readFileSync(new URL('view.js',import.meta.url),'utf8');
const scene=await build({...es,stdin:{contents:driver,resolveDir:play,sourcefile:'SalvoSight.js'},metafile:true});
const inputs=Object.fromEntries(Object.keys(scene.metafile.inputs).filter(s=>s.startsWith('src/')).map(n=>[n,sha(readFileSync(join(play,n)))]));
assert(inputs['src/stage.js']&&inputs['src/salvos.js']&&!inputs['src/flight.js']&&!inputs['src/audio.js']);
const cases={};
for(const line of readFileSync(join(dir,'takes.jsonl'),'utf8').trim().split(/\r?\n/)){
 const z=JSON.parse(line); (cases[z.key]??={})[z.tick]=z;
}
const files={},errors=[],reports=[];
const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--enable-webgl','--ignore-gpu-blocklist',
 '--disable-background-networking','--disable-gpu-shader-disk-cache','--disable-component-update','--disable-sync','--disable-breakpad','--no-first-run','--host-resolver-rules=MAP * ~NOTFOUND']});
try{
 const context=await browser.newContext({viewport:{width:1600,height:900},deviceScaleFactor:1,permissions:[],offline:true,serviceWorkers:'block'});
 await context.route('**/*',async r=>{
  try{
   const u=new URL(r.request().url()); assert.equal(u.origin,'https://sight.invalid');
   const name=decodeURIComponent(u.pathname.slice(1));
   if(!name)return await r.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope" hidden></canvas>'});
   assert(/^(?:hull|surface)\/[\w/.-]+\.(?:hdr|png|glb|json)$/.test(name));
   const f=realpathSync(resolve(site,name));assert(!relative(site,f).startsWith('..'));
   const body=readFileSync(f);files[name]=sha(body);await r.fulfill({body});
  }catch(e){errors.push(String(e));await r.abort();}
 });
 const page=await context.newPage();
 page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,260));});
 page.on('websocket',()=>errors.push('unexpected socket'));
 await page.goto('https://sight.invalid/');
 await page.addScriptTag({content:scene.outputFiles[0].text,type:'module'});
 await page.waitForFunction(()=>!!window.boot);
 const meta=await page.evaluate(()=>boot());
 assert.match(meta.renderer,/SwiftShader/i);assert.equal(meta.level,1);
 console.log('Ocean',meta.width,meta.height,meta.renderer,'assets',Object.keys(files).length,'identical Flight JS:',source===packaged);
 const requested=process.argv.slice(2);
 const subjects=['day','night'].flatMap(side=>[0,1,2,3,4].map(k=>`${side}-${k}-1-run`));
 // Paired exposures always include the same stage history; remove just the launch & projectile in the control.
 const casesToShoot=[...subjects,'curve-1-1-run',
  ...['1-run','3-run','1-still','3-still','2-run'].map(k=>`day-0-${k}:helm`),
  'day-0-1-run:close','day-0-3-run:close','day-0-1-still:close','day-0-3-still:close'];
 const chosen=requested.length?requested:casesToShoot.flatMap(k=>[k,k+':clean']);
 for(const key of chosen){
  const pair=key.endsWith(':clean'),[name,preset]=key.split(':'),take=cases[name];assert(take,key);
  const custom={close:{zoom:38,el:10,az:74},helm:{zoom:72,el:30,az:88}}[preset];
  const special=name.startsWith('curve');
  const from=special?84:18,to=special?105:27;
  const tape=Object.fromEntries(Object.entries(take).filter(([k])=>+k>=from-9&&+k<=to));
  const view=await page.evaluate(p=>begin(p),{tape,from,to,pair,special,custom});
  const frames=[];
  for(let i=from;i<=to;i++){
   const {png,...sample}=await page.evaluate(i=>advance(i),i);
   if(png)writeFileSync(join(out,`${key.replaceAll(':','-')}-${i}.png`),Buffer.from(png.split(',')[1],'base64'));
   frames.push(sample);
  }
  reports.push({key,view,frames});
  writeFileSync(join(out,'records.json'),JSON.stringify({stage,packaged,source,inputs,files,meta,errors,reports},null,2));
  const s=frames.find(v=>v.tick===(special?99:24));
  console.log(key,'mount',s.anchor,'launch',s.flash,'head',s.path[0],'gap',s.deltaPx);
  assert.deepEqual(errors,[]);
 }
}finally{await browser.close();if(errors.length)console.error(errors.slice(0,4));}
