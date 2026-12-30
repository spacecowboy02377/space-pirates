// Source Ocean and HUD only; no game entry point, network, player, saves or microphone.
import assert from 'node:assert/strict';
import {readFileSync as read,writeFileSync as write,mkdirSync,realpathSync} from 'node:fs';
import {join,relative,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const load=createRequire(join(play,'package.json')),{build}=load('esbuild'),{chromium}=load('playwright-core');
const scratch=process.env.TMPDIR;assert(/SalvoSight|BallisticGlow/.test(scratch));
const [label,...selection]=process.argv.slice(2).filter(s=>!s.startsWith('--'));assert(/^[a-z0-9-]+$/.test(label));
const reference=process.argv.includes('--reference'),planet=process.argv.includes('--planet');
const hardware=process.argv.includes('--native');
const level=label.includes('lean')?0:1,width=level?1600:1280,height=level?900:720;
const dir=join(scratch,label);mkdirSync(dir);
const source=join(play,'src'),art=realpathSync(join(root,'Evidence/Builds/Stage-P/Flight'));
const sha=b=>createHash('sha256').update(b).digest('hex');
const tape=read(join(scratch,planet?'planet.jsonl':'incoming.jsonl'),'utf8'),cases={};
for(const row of tape.trim().split(/\r?\n/).map(JSON.parse)){
 if(!row.tick)cases[row.key]={...row,rows:[]};else {delete row.vertices;cases[row.key].rows.push(row);}
}
const driver=read(new URL('view.js',import.meta.url),'utf8');
// The archived copy must be byte-identical to the SalvoSight source, not merely a similar snapshot.
const original=reference&&read(join(root,'Evidence/FleetPerf/reference-src/salvos.js'));
if(reference)assert.equal(sha(original),JSON.parse(read(join(root,'Evidence/SalvoSight/capture.json'))).inputs['src/salvos.js']);
let used=false;
const bundle=await build({absWorkingDir:play,bundle:true,write:false,minify:true,target:'chrome110',format:'esm',metafile:true,
 plugins:reference?[{name:'reference',setup(b){b.onLoad({filter:/[\\/]salvos\.js$/},()=>{used=true;return {contents:original,loader:'js'};});}}]:[],
 stdin:{contents:driver,resolveDir:play,sourcefile:'Sight.js'}});
const inputs=Object.fromEntries(Object.keys(bundle.metafile.inputs).filter(s=>s.startsWith('src/')).map(s=>[s,sha(read(join(play,s)))]));
if(reference){assert(used);inputs['src/salvos.js']=sha(original);}
assert(inputs['src/salvos.js']&&inputs['src/stage.js']&&inputs['src/hud.js']&&!inputs['src/audio.js']&&!inputs['src/flight.js']);
const files={},errors=[],reports=[];
const adapter=hardware?[]:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'];
const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:[...adapter,'--enable-webgl','--ignore-gpu-blocklist',
 '--disable-background-networking','--disable-gpu-shader-disk-cache','--disable-component-update','--disable-sync','--disable-breakpad','--no-first-run','--host-resolver-rules=MAP * ~NOTFOUND']});
try{
 const context=await browser.newContext({viewport:{width,height},deviceScaleFactor:1,offline:true,permissions:[],serviceWorkers:'block'});
 await context.route('**/*',async route=>{
  try{
   const url=new URL(route.request().url());assert.equal(url.origin,'https://sight.invalid');
   const name=decodeURIComponent(url.pathname.slice(1));
   if(name==='flight.js'||name==='mark.svg')return await route.fulfill({status:204});
   if(!name||name==='style.css'){
    const doc=name||'index.html',text=read(join(source,doc),'utf8');inputs['src/'+doc]=sha(text);
    return await route.fulfill({contentType:name?'text/css':'text/html',body:text.replace('<script src="flight.js" type="module"></script>','')});
   }
   assert(/^(?:hull|surface|fonts|cards)\/[\w/.-]+\.(?:hdr|png|glb|json|woff2|jpg)$/.test(name),name);
   const path=realpathSync(resolve(art,name));assert(!relative(art,path).startsWith('..'));
   const body=read(path);files[name]=sha(body);await route.fulfill({body});
  }catch(e){errors.push(String(e));await route.abort();}
 });
 const page=await context.newPage();page.on('pageerror',e=>errors.push(e.message));page.on('websocket',()=>errors.push('socket'));
 page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,260));});
 await page.goto('https://sight.invalid/');await page.addScriptTag({content:bundle.outputFiles[0].text,type:'module'});
 await page.waitForFunction(()=>!!window.boot);const meta=await page.evaluate(level=>boot(level),level);
 assert.match(meta.renderer,hardware?/Direct3D11/:/SwiftShader/);assert.equal(meta.level,level);assert.equal(meta.width,width);assert.equal(meta.height,height);
 console.log(meta,errors);assert.deepEqual(errors,[]);
 for(const key of selection.length?selection:Object.keys(cases)){
  const {rows,...info}=cases[key], first=rows.find(row=>row.packet?.world.shots.some(b=>b.id===info.id)).tick;
  const from=first-6;
  const until=label.includes('quick')?Math.min(first+8,info.hit-1):rows.at(-1).tick;
  const shots=[];
  for(const off of [true,false]){
   await page.evaluate(data=>start(data),{id:info.id,from,off});
   for(const row of rows.filter(r=>r.tick>=from&&r.tick<=until)){
    const save=row.tick>=first-1,base=`${key}-${row.tick}-${off?'off':'on'}`;
    const {scope,raw,view,...sample}=await page.evaluate(data=>step(data),{...row,save});
    assert.equal(sample.frame,row.tick-row.tick%3);sample.hud=sha(Buffer.from(scope,'base64'));
    if(save){
     for(const [type,data] of Object.entries({raw,view}))write(join(dir,`${base}-${type}.png`),Buffer.from(data,'base64'));
     const nearest=label.includes('nearest')&&row.tick>=info.hit-2&&row.tick<info.hit;
     if(nearest||[first,first+3,info.hit-3].includes(row.tick))await page.screenshot({path:join(dir,`${base}.png`)});
    }
    shots.push({off,...sample});
   }
   console.log(key,off?'off':'on',from,until);assert.deepEqual(errors,[]);
  }
  reports.push({...info,from,firstSeen:first,shots});
  write(join(dir,'records.json'),JSON.stringify({inputs,files,meta,driver:sha(driver),tape:sha(tape),errors,reports},null,1));
 }
}finally{await browser.close();if(errors.length)console.error(errors);}
