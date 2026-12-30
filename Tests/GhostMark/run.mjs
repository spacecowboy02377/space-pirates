// Intercept every request. Chrome's disposable user data and temp stay in the private tree.
import {createRequire} from 'node:module';
import {readFileSync as read,writeFileSync as save,mkdtempSync,rmSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
import {boot,stage,capture} from './scene.mjs';
import {bench} from './bench.mjs';
const base=fileURLToPath(new URL('../../',import.meta.url)),out=join(base,'Evidence/GhostMark');
const ctrl=process.argv.includes('--stock'),where=join(out,ctrl?'work/stock':'WebGL');
const scratch=mkdtempSync(join(out,'chrome-'));
for(const k of ['TMPDIR','TEMP','TMP'])process.env[k]=scratch;
const play=join(base,'Playtest'),load=createRequire(join(play,'package.json'));
const sha=b=>createHash('sha256').update(b).digest('hex');
const errors=[],files={},frames={},timing={};let info;
const settings={
 helm:[88,30,72],close:[114,10,32],side:[93,9,72],reverse:[-48,5,51],wide:[111,7,152],cut:[114,10,32,true],fleet:[111,2,112,false,true]
};
let browser;
try{
 mkdirSync(where,{recursive:true});
 const {chromium}=load('playwright-core');
 const bundle=(await load('esbuild').build({absWorkingDir:play,platform:'browser',target:'chrome110',bundle:true,minify:true,write:false,
  stdin:{resolveDir:play,contents:`import * as T from 'three';import {Ocean} from './src/stage.js';import {Optics} from './src/optics.js';window.lib={T,Ocean,Optics};`}})).outputFiles[0].text;
 browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking','--disable-component-update','--disable-sync','--disable-default-apps','--no-first-run','--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio']});
 for(const mode of ctrl?['A']:['A','B','mixed']){
 const loaded=files[mode]={};
 const context=await browser.newContext({viewport:{width:1920,height:1080},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
 await context.route('**/*',async route=>{
  const u=new URL(route.request().url()),name=u.pathname.slice(1);
  if(u.origin==='https://ghostmark.invalid'){
   if(!name)return route.fulfill({body:'<!DOCTYPE html><canvas id="sky"></canvas><canvas id="scope"></canvas>',contentType:'text/html'});
   if(name==='favicon.ico')return route.fulfill({status:204});
   const entry=name.match(/^(surface|hull|candidate)\/(lod\/)?(\w+\.(?:png|hdr|json|glb))$/);
   if(entry){
    const [,type,lod,file]=entry;
    const path=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('.json')?'Art/Fitout':/^\d/.test(file)?lod?'Art/ShipLOD/Web':'Art/Shipyard/Web':'Art/Harbor/Web';
    const useTrial=type==='candidate'||mode==='B'&&file==='24.glb';
    const source=useTrial?join(out,'work'):file==='24.glb'?join(out,'work/stock'):base;
    const bytes=read(join(source,path,file));loaded[name]=sha(bytes);
    return route.fulfill({body:bytes,contentType:file.endsWith('.png')?'image/png':'application/octet-stream'});
   }
  }
  errors.push('blocked '+u);return route.abort();
 });
 const page=await context.newPage();
 page.on('pageerror',e=>errors.push(e.stack));page.on('console',m=>{if(m.type()==='error')errors.push(m.text())});
 await page.goto('https://ghostmark.invalid/');await page.addScriptTag({content:bundle});
 const actual=await page.evaluate(boot,mode!=='mixed');
 if(info)assert.deepEqual(actual,info);else console.log(info=actual);
 for(const [name,[az,el,zoom,cut=false,far=false]] of Object.entries(settings)){
  if(mode==='mixed'&&!['helm','close'].includes(name))continue;
  const shot=await page.evaluate(stage,{az,el,zoom,cut,far});
  const item=frames[name]??={pose:shot};assert.deepEqual(shot,item.pose);
  const take=async idx=>{
   const {png,...m}=await page.evaluate(capture,idx),data=Buffer.from(png,'base64');
   return {data,record:{...m,sha256:sha(data)}};
  };
  if(mode==='mixed'){
   for(const [id,idx] of [['A',0],['B',1]]){
    const cross=await take(idx);
    assert.equal(cross.record.depth,item[id].depth);
    item[id].mixedHash=cross.record.sha256;
    if(cross.record.sha256!==item[id].sha256)save(join(where,`${name}-${id}-mix.png`),cross.data);
   }
   timing[name]=await page.evaluate(bench);console.log('paired GPU timing',name);
   continue;
  }
  const {data,record}=await take(0);item[mode]=record;
  save(join(where,`${name}-${mode}.png`),data);
  assert.equal(item.A.depth,record.depth,'depth moved');assert.deepEqual(item.A.budget,record.budget);
  if(mode==='A'){
   const repeat=await take(0);item.AA=repeat.record;
   assert.equal(item.A.depth,item.AA.depth);assert.deepEqual(item.A.budget,item.AA.budget);
   if(item.A.sha256!==item.AA.sha256)save(join(where,`${name}-AA.png`),repeat.data);
   else rmSync(join(where,`${name}-AA.png`),{force:true});
  }else assert.notEqual(item.A.sha256,record.sha256,'no visible paint');
  console.log(mode,name,shot.bounds.map(Math.round),item.A.budget.calls,item.A.budget.triangles);
 }
 await context.close();
 }
 assert.deepEqual(errors,[]);
 if(!ctrl)assert.deepEqual(Object.keys(files.A).filter(k=>files.A[k]!==files.B[k]).sort(),['hull/24.glb','hull/lod/24.glb']);
 save(join(where,'render.json'),JSON.stringify({info,browser:browser.version(),bundle:sha(bundle),files,frames,timing,errors},null,2));
}finally{try{await browser?.close()}finally{rmSync(scratch,{recursive:true,force:true,maxRetries:4})}}
