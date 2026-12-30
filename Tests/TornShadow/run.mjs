// No host, publish or player state. The intercepted origin has no network fallback.
import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {mkdirSync,mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
import {parseArgs} from 'node:util';
import {contacts} from './contacts.mjs';

const {values:{baseline,name,quick}}=parseArgs({options:{baseline:{type:'boolean'},quick:{type:'boolean'},name:{type:'string'}}});
const root=fileURLToPath(new URL('../../',import.meta.url)),base=join(root,'Evidence/TornShadow');
const site='Evidence/Release044/Staging/Flight/Builds/Playtest/Flight',ships='Playtest/src/ships.js';
const archive='Builds/Milestones/Solar-Cutthroats-04-4-developer.zip';
const sha=b=>createHash('sha256').update(b).digest('hex');
const bytes=baseline?execFileSync('python',['-B','-c','import sys,zipfile;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read(sys.argv[2]))',archive,ships],{cwd:root}):readFileSync(join(root,ships));
if(baseline)assert.equal(sha(bytes),'0c64cc66c7e1106d7a1d454753c516445a66c5db083e385ba53e412d8d8bd74b');
mkdirSync(base,{recursive:true});
if(name)assert.match(name,/^[A-Za-z0-9][\w-]*$/);
const tmp=mkdtempSync(join(base,'temp-'));
Object.assign(process.env,{TMP:tmp,TEMP:tmp,TMPDIR:tmp});
let browser;
try{
 const {build}=await import('../../Playtest/node_modules/esbuild/lib/main.js');
 const {chromium}=await import('../../Playtest/node_modules/playwright-core/index.mjs');
 const {shots,totals}=contacts(root,tmp);
 const source={name:'select-ships',setup(b){b.onLoad({filter:/[/\\]ships\.js$/},({path})=>{
  assert.equal(path,join(root,ships));return {contents:bytes,loader:'js'};
 });}};
 const {outputFiles,metafile}=await build({absWorkingDir:root,entryPoints:['Tests/TornShadow/render.mjs'],bundle:true,write:false,
  target:'chrome110',format:'esm',platform:'browser',minify:true,metafile:true,nodePaths:[join(root,'Playtest/node_modules')],plugins:[source]});
 const code=outputFiles[0].text,origin='https://torn-shadow.invalid';
 const assets={},errors=[],inputs={};
 for(const f of Object.keys(metafile.inputs))if(!f.includes('node_modules/'))inputs[f]=sha(f===ships?bytes:readFileSync(join(root,f)));
 assert.equal(inputs[ships],sha(bytes));
 browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
  args:['--enable-webgl','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-background-networking','--disable-sync','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio']});
 const page=await browser.newPage({offline:true,serviceWorkers:'block'});
 page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 await page.route('**/*',route=>{
  const url=new URL(route.request().url()),p=url.pathname;
  if(url.origin===origin){
   if(p==='/')return route.fulfill({contentType:'text/html',body:'<!doctype html><link rel="icon" href="data:,"><script type="module" src="/test.js"></script>'});
   if(p==='/test.js')return route.fulfill({contentType:'text/javascript',body:code});
   if(/^\/(?:hull\/(?:lod\/)?\w+\.(?:glb|json)|surface\/\w+\.(?:hdr|png))$/.test(p)){
    const body=readFileSync(join(root,site,p));assets[p]=sha(body);return route.fulfill({body});
   }
  }
  errors.push('Rejected: '+url.href);return route.abort();
 });
 await page.goto(origin+'/');
 const trials=shots.filter(s=>s.trial==='lookout'&&(!quick||s.name==='Curtain_PixelSkull'));
 const {plate,hullProof,rows,...stats}=await page.evaluate(data=>window.measure(data),{trials,quick});
 const report={source:baseline?archive+'!'+ships:ships,site,inputs,bundle:sha(code),chrome:browser.version(),assets,errors,
  managed:totals,contacts:sha(JSON.stringify(shots)),...stats,rows};
 const cases=[...rows,...stats.split,...stats.hull],failed=cases.filter(r=>!r.ok);
 if(name){
  const dest=join(base,name);mkdirSync(dest);
  writeFileSync(join(dest,'result.json'),JSON.stringify(report,null,2)+'\n');
  writeFileSync(join(dest,'proof.png'),Buffer.from(plate.split(',')[1],'base64'));
  if(hullProof)writeFileSync(join(dest,'hull.png'),Buffer.from(hullProof.split(',')[1],'base64'));
 }
 console.log({source:report.source,sha:inputs[ships],managed:totals,renderer:report.renderer,tests:cases.length,failures:failed.length,
  example:failed[0]??rows[0],split:stats.split,hull:stats.hull,depthKeys:stats.depthKeys,peak:stats.peak,errors});
 assert.deepEqual(errors,[]);assert.equal(rows.length,quick?1:40);assert.equal(cases.length,quick?1:45);
 assert.equal(failed.length,0,'visible sail holes must transmit directional light and close on repair');
 assert.equal(stats.depthKeys.length,1);assert.equal(stats.peak,1);
}finally{
 await browser?.close();rmSync(tmp,{force:true,recursive:true,maxRetries:5});
}
