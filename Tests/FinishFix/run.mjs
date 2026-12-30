// Offline, serial, software-only. No staged bundle writes, service, player session, or timing samples.
import assert from 'node:assert/strict';
import {mkdirSync,mkdtempSync,readFileSync,readdirSync,rmSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {chromium,root,local,prepare,routeLocal,sha} from '../FleetPerf/site.mjs';
import {stage,manifest,packets,provenance,out,here} from './inputs.mjs';
import {install,attach} from './probe.mjs';

const red=process.argv.includes('--red');
const data=packets();
// Replay exactly the same repair packet on the opposite broadside as a visibility control.
data['tick-30-starboard']=data['tick-30'];
const plan=['tick-29','tick-30','tick-30-starboard','helm','cabin','chart','closed','repairs','placing','working','inside','deck','returned','sealed','outer-skin','intact','cutout','lookout','charge','flare','skin-02','skin-05','skin-10','skin-24'];
assert.deepEqual(plan.slice().sort(),Object.keys(data).sort());
const keys={cabin:'2',deck:'3',helm:'1','tab:1':'Tab','tab:4':'h',repair:'r',look:'5',flare:'l'};
const hud=new Set(['chart','working','deck','sealed','flare']);
const viewport={width:960,height:540};
const ref=readFileSync(local(root,'Playtest/QA-LOD-Fleet/assets.js'));
const locked=JSON.parse(readFileSync(local(root,'Evidence/LodBudget/summary.json')));
assert.equal(sha(ref),locked.sourceSHA);
const src=local(root,'Playtest/src');
const inputs=new Map(readdirSync(src).filter(k=>k.endsWith('.js')).map(k=>[k,readFileSync(join(src,k))]));
if(red)assert.equal(sha(inputs.get('assets.js')),locked.sourceSHA,'--red is for the original loader only');
const temp=mkdtempSync(join(out,'.render-'));
for(const key of ['TMP','TEMP','TMPDIR'])process.env[key]=temp;
const captures=mkdtempSync(join(out,red?'red-':'pair-'));
const write=(file,value)=>writeFileSync(join(captures,file),JSON.stringify(value,null,2)+'\n');
const report={provenance:{...provenance,packets:sha(JSON.stringify(data)),probe:sha(readFileSync(join(here,'probe.mjs'))),runner:sha(readFileSync(join(here,'run.mjs')))},
 inputs:Object.fromEntries([...inputs].filter(([k])=>k!=='assets.js').map(([k,v])=>[k,sha(v)])),plan,viewport,cases:{}};
console.log(captures);
async function siteFor(name){
 // Both bundles use the same startup snapshot; only the loader input differs.
 const path=join(temp,'src-'+name);mkdirSync(path);
 for(const [file,bytes] of inputs)writeFileSync(join(path,file),name==='before'&&file==='assets.js'?ref:bytes);
 const site=await prepare(stage,path);
 const mute=/\b[\w$]+\.begin\(\)(?=;if\()/g;
 assert.equal(site.probe.match(mute)?.length,1,'Flight audio startup changed');
 site.probe=site.probe.replace(mute,'Promise.resolve()');
 return site;
}
function options(name){
 const battle=name.startsWith('tick-'),skin=name.startsWith('skin-');
 const reset=skin||['helm','intact','cutout','tick-29','tick-30-starboard'].includes(name);
 const orbit=name==='tick-30-starboard'?[-90,-5,32]:battle?[90,10,102]:skin?[66,15,58]:name==='outer-skin'?[-90,3,32]:['intact','cutout','flare'].includes(name)?[-75,9,56]:null;
 return {name,...data[name],reset,orbit,level:battle?0:1};
}
async function capture(browser,name,site){
 const folder=join(captures,name);mkdirSync(folder);
 const context=await browser.newContext({offline:true,serviceWorkers:'block',viewport,deviceScaleFactor:1,permissions:[]});
 const row=report.cases[name]={loader:name==='before'?sha(ref):sha(inputs.get('assets.js')),sourceBundle:sha(site.original),instrumented:sha(site.probe),errors:[],frames:{}};
 try{
  const hashes=await routeLocal(context,site,null,null,row.errors);
  const page=await context.newPage();page.setDefaultTimeout(90000);
  page.on('pageerror',e=>row.errors.push(String(e.stack)));page.on('websocket',()=>row.errors.push('unexpected WebSocket'));
  page.on('console',m=>{if(m.type()==='error')row.errors.push(m.text());});
  await page.addInitScript(install);await page.goto('https://fleet.invalid/');
  await page.waitForSelector('#launch:enabled');await page.click('[data-raid="0"]');await page.click('#launch');
  await page.waitForFunction(()=>window.started||document.querySelector('#note.bad'),null,{timeout:150000});
  assert(await page.evaluate(()=>!!window.started),row.errors.join('; '));
  row.browser=await page.evaluate(attach);
  console.log(name,row.loader,row.browser.backend);
  for(const label of plan){
   const opts=options(label);
   if(opts.key)await page.keyboard.press(keys[opts.key]);
   const {png,...frame}=await page.evaluate(opts=>finishLab.step(opts),opts);
   const bytes=Buffer.from(png,'base64');frame.png=sha(bytes);
   writeFileSync(join(folder,label+'.png'),bytes);
   row.frames[label]=frame;
   if(hud.has(label)){
    await page.evaluate(()=>document.fonts.ready);
    const b=await page.screenshot({path:join(folder,label+'-hud.png'),animations:'disabled'});frame.hud=sha(b);
   }
   const {calls,triangles,textures}=frame.counts;
   console.log(label,'calls',calls,'tris',triangles,'textures',textures,'finish matrices',frame.finishMatrixCalls,'robot',frame.layers.drone?.passed??'-');
  }
  Object.assign(row,await page.evaluate(()=>({storage:finishLab.storage(),far:finishLab.mipProof(),orders:window.orders,decodes:window.decodes})));
  assert.deepEqual(row.orders,plan.map(k=>data[k].key).filter(Boolean));
  row.hashes=hashes;
  for(const [file,digest] of Object.entries(hashes))assert.equal(digest,manifest[file],file);
  assert.deepEqual(Object.keys(hashes).filter(k=>/^(surface|hull)\//.test(k)).sort(),Object.keys(manifest).filter(k=>/^(surface|hull)\//.test(k)).sort());
 }finally{await context.close();write('result.json',report);}
 assert.deepEqual(row.errors,[]);
}
let browser;
try{
 const sites=new Map();for(const name of red?['original']:['before','after'])sites.set(name,await siteFor(name));
 browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--mute-audio','--enable-webgl','--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-webgpu',
   '--disable-background-networking','--disable-sync','--no-proxy-server','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND']});
 report.chrome=browser.version();
 for(const [name,site] of sites)await capture(browser,name,site);
 assert.equal(sha(readFileSync(join(src,'assets.js'))),sha(inputs.get('assets.js')),'Loader changed during render');
 if(red){
  const f=report.cases.original.frames;
  assert.equal(f['tick-30'].counts.textures-f['tick-29'].counts.textures,0,'duplicate first repair WebGL textures');
 }else{
  const {verify}=await import('./verify.mjs');
  const result=verify(captures);write('comparison.json',result);console.log(result.summary);
 }
}finally{
 await browser?.close();rmSync(temp,{recursive:true,force:true,maxRetries:5});
}
