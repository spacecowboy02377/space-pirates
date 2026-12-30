// No listener or player. One new pipe-driven headless profile, all assets fulfilled locally.
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const here=fileURLToPath(new URL('.',import.meta.url)),root=join(here,'../..'),work=join(here,'.work'),quick=process.argv.includes('quick');
const frames=join(work,quick?'quick':'frames'),assets=join(root,'Evidence/Release045/Source/Build 04.5/Builds/Playtest/Flight');
const sha=b=>createHash('sha256').update(b).digest('hex'),tape=readFileSync(join(work,'trial/tape.jsonl'));
const rows=tape.toString().trim().split(/\r?\n/).map(t=>JSON.parse(t));
const code=(await build({absWorkingDir:here,entryPoints:['lab.js'],nodePaths:[join(root,'Playtest/node_modules')],bundle:true,format:'iife',write:false,target:'chrome110',minify:true})).outputFiles[0].text;
const errors=[],art={},launch=['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-component-update','--disable-sync','--no-first-run','--no-default-browser-check','--host-resolver-rules=MAP * ~NOTFOUND'];
mkdirSync(frames,{recursive:true});
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:launch});
try{
 const context=await browser.newContext({viewport:{width:1280,height:720},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
 await context.route('**/*',route=>{
  const url=new URL(route.request().url()),name=url.pathname.slice(1);
  if(url.origin==='https://bulkhead.invalid'){
   if(!name)return route.fulfill({contentType:'text/html',body:'<!doctype html><style>body{margin:0}canvas{position:absolute;inset:0}</style><canvas id="sky"></canvas><canvas id="scope"></canvas>'});
   if(name==='favicon.ico')return route.fulfill({status:204});
   if(/^(?:hull\/(?:lod\/)?\w+\.(?:glb|json)|surface\/\w+\.(?:png|hdr))$/.test(name)){
    const bytes=readFileSync(join(assets,name));art[name]=sha(bytes);
    return route.fulfill({body:bytes,contentType:name.endsWith('.png')?'image/png':name.endsWith('.json')?'application/json':'application/octet-stream'});
   }
  }
  errors.push(`blocked ${url}`);return route.abort();
 });
 const page=await context.newPage();
 page.on('pageerror',e=>{errors.push(e.message);console.error(e);});page.on('console',m=>{if(m.type()==='error'){console.error(m.text().slice(0,700));errors.push(m.text());}});
 await page.goto('https://bulkhead.invalid/');await page.addScriptTag({content:code});
 const setup=await page.evaluate(()=>window.ready);console.log(setup);assert.equal(setup.lods,4);assert.ok(setup.hdr);
 const result={setup,browser:browser.version(),art,bundle:sha(code),tape:sha(tape),samples:[],errors};
 for(const level of quick?[1]:[1,0])for(const key of ['02','05','10','24','quarter','keel']){
  const subset=rows.filter(r=>r.name.startsWith(key+'-')).map(({name,packet,age,phase})=>({name,packet,age,phase}));
  const group=await page.evaluate(p=>window.study(p),{subset,level,key,quick});
  for(const [name,base64] of Object.entries(group.images))writeFileSync(join(frames,`${level}-${key}-${name}.png`),Buffer.from(base64,'base64'));
  delete group.images;result.samples.push(group);console.log(level,key,group.frames.map(f=>`${f.name}: ${f.ab.clear}/${f.chip.clear}/${f.aa.clear}`).join(' '));
 }
 if(!quick)result.timing=await page.evaluate(r=>window.cost(r),rows.find(r=>r.name==='10-4'));
 assert.deepEqual(errors,[]);writeFileSync(join(frames,'webgl.json'),JSON.stringify(result,null,2));
}finally{await browser.close();}
