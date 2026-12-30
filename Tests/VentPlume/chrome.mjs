// Only this process reads local staged art. No server, ports, player, storage or live browser.
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const current=process.argv.includes('--current'),ranges=process.argv.includes('--ranges');
const here=fileURLToPath(new URL('.',import.meta.url)),work=join(here,'.work'),data=join(work,current?'current-web':ranges?'ranges-web':'web');
const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const manifest=JSON.parse(readFileSync(join(work,'sources.json'),'utf8'));
const tape=readFileSync(join(work,'trial/tape.jsonl'),'utf8').trim().split(/\r?\n/).map(s=>JSON.parse(s));
const main=tape.filter(r=>/^(quarter02|bow05|keel10|stern24|face24|earth02|steep10|helm10|weak)$/.test(r.name));
const all=process.argv.includes('--full');
if(all)main.push({...main.find(r=>r.name==='helm10'),name:'orbit10'},...tape.filter(r=>['lastOpen','insideSeal','vacuum'].includes(r.name)));
const original=readFileSync(join(work,'stock/Playtest/src/breach-fx.js'),'utf8');
const naive=original.replace('>220*220','>440*440');assert.notEqual(naive,original);
const entry=ranges?{stdin:{resolveDir:here,sourcefile:'range-lab.js',contents:['lab.js','ranges.js'].map(k=>readFileSync(join(here,k),'utf8')).join('\n')}}:current?{stdin:{resolveDir:here,sourcefile:'lab.js',contents:readFileSync(join(here,'lab.js'),'utf8').replaceAll('/stock/','/currentBefore/').replaceAll('/trial/','/currentAfter/')}}:{entryPoints:['lab.js']};
const code=await build({absWorkingDir:here,nodePaths:[join(here,'../../Playtest/node_modules')],...entry,bundle:true,format:'iife',write:false,target:'chrome110',minify:true,plugins:[{
 name:'range-control',setup(b){b.onResolve({filter:/^range-only$/},()=>({path:'range-only',namespace:'naive'}));b.onLoad({filter:/.*/,namespace:'naive'},()=>({contents:naive,resolveDir:here}));}
}]});
mkdirSync(data,{recursive:true});
const body=code.outputFiles[0].text,files={},errors=[];
const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-component-update','--disable-sync','--no-first-run','--no-default-browser-check','--host-resolver-rules=MAP * ~NOTFOUND']});
try{
 const context=await browser.newContext({viewport:{width:1280,height:720},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
 await context.route('**/*',route=>{
  const url=new URL(route.request().url()),name=url.pathname.slice(1);
  if(url.origin==='https://vent.invalid'){
   if(!name)return route.fulfill({contentType:'text/html',body:'<!doctype html><style>body{margin:0}canvas{position:absolute;inset:0}</style><canvas id="sky"></canvas><canvas id="scope"></canvas>'});
   if(name==='favicon.ico')return route.fulfill({status:204});
   if(Object.hasOwn(manifest.art,name)){
    const bytes=readFileSync(join(work,'art',name));files[name]=sha(bytes);assert.equal(files[name],manifest.art[name]);
    return route.fulfill({body:bytes,contentType:name.endsWith('.png')?'image/png':name.endsWith('.json')?'application/json':'application/octet-stream'});
   }
  }
  errors.push(`Blocked ${url}`);return route.abort();
 });
 const page=await context.newPage();page.on('pageerror',e=>{console.log(e);errors.push(e.message);});page.on('console',m=>{if(m.type()==='error'){console.error(m.text().slice(0,1000));errors.push(m.text());}});
 await page.goto('https://vent.invalid/');await page.addScriptTag({content:body});
 const setup=await page.evaluate(()=>window.ready);console.log(setup);
 assert.equal(setup.lods,4);assert.ok(setup.hdr);assert.deepEqual(files,manifest.art);
 const result={version:browser.version(),setup,inputs:{bundle:sha(body),naive:sha(naive),tape:sha(readFileSync(join(work,'trial/tape.jsonl'))),art:files},samples:[]};
 if(ranges){
  const rec=await page.evaluate(row=>window.lab.ranges(row),main.find(r=>r.name==='keel10'));
  for(const [k,v] of Object.entries(rec.images))writeFileSync(join(data,k+'.png'),Buffer.from(v,'base64'));
  result.ranges=rec.results;console.log(rec.results.map(v=>[v.metres,v.stockSignal.clear,v.trialSignal.clear]));
 }
 for(const level of ranges||process.argv.includes('--lab')?[]:all?[1,0]:[1])for(const row of main){
  const rec=await page.evaluate(({row,level})=>window.lab.capture(row,level),{row,level});
  for(const [k,v] of Object.entries(rec.images))writeFileSync(join(data,`${level?'High':'Lean'}-${row.name}-${k}.png`),Buffer.from(v,'base64'));
  delete rec.images;console.log(rec.name,level,rec.detail,rec.changed,rec.calls,rec.projection.at.map(v=>v.toFixed(2)));result.samples.push(rec);
 }
 if(all){
  writeFileSync(join(data,'interim.json'),JSON.stringify(result,null,2));
  result.lifecycle=await page.evaluate(tape=>window.lab.lifecycle(tape),tape);
  console.log('lifecycle',result.lifecycle.swaps,result.lifecycle.clean);
  if(!process.argv.includes('--lab')&&!current){
   const motion=await page.evaluate(row=>window.lab.motion(row),main.find(r=>r.name==='keel10'));
   for(const f of motion.frames){writeFileSync(join(data,`motion-${f.arm}-${f.index}.png`),Buffer.from(f.png,'base64'));delete f.png;}
   result.motion=motion;
   result.perf=await page.evaluate(rows=>window.lab.bench(rows),main);console.log('timed',Object.keys(result.perf));
  }
 }
 result.errors=errors;assert.deepEqual(errors,[]);
 writeFileSync(join(data,process.argv.includes('--lab')?'lab.json':'webgl.json'),JSON.stringify(result,null,2));
}finally{await browser.close();}
