// Read-only Flight replay. One browser, independent pages, fully intercepted resources.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {readFileSync as read, writeFileSync as write, mkdirSync, mkdtempSync, rmSync, existsSync, copyFileSync, readdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {gunzipSync} from 'node:zlib';
import {initialize,capture,bench} from './scene.mjs';
import {balanced} from './balanced.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest'),out=join(root,'Evidence/SternGlass');
const req=createRequire(join(play,'package.json')),base=join(out,'base'),site=join(root,'Evidence/Builds/Stage-Release043/Flight');
const sha=x=>createHash('sha256').update(x).digest('hex');
const [label,arm,plan='all']=process.argv.slice(2);
assert(/^[A-Za-z][A-Za-z0-9_]*$/.test(label)&&['before','after'].includes(arm)&&['low','all','angles','bench','dark'].includes(plan));
const run=join(out,label);mkdirSync(run,{recursive:true});
if(!existsSync(base)){
  mkdirSync(base);
  for(const file of readdirSync(join(play,'src')).filter(f=>f.endsWith('.js')))copyFileSync(join(play,'src',file),join(base,file));
  copyFileSync(join(root,'Unity/Assets/Scripts/Art/FleetMesh.cs'),join(base,'FleetMesh.cs'));
  copyFileSync(join(root,'Unity/Assets/Scripts/Rendering/Finish.cs'),join(base,'Finish.cs'));
}
const alt=join(run,'assets.js'),target=arm==='after'&&existsSync(alt)?alt:join(base,'assets.js');
const work=mkdtempSync(join(out,'scratch-'));for(const k of ['TMP','TEMP','TMPDIR'])process.env[k]=work;
let browser;
try{
  const src={},assets={},inputs={},errors=[];
  const code=(await req('esbuild').build({absWorkingDir:play,bundle:true,platform:'browser',target:'chrome110',write:false,minify:true,
    stdin:{resolveDir:play,contents:`import * as T from 'three';import {Ocean} from './src/stage.js';window.lib={T,Ocean};`},
    plugins:[{name:'frozen',setup(b){b.onLoad({filter:/[\\/]Playtest[\\/]src[\\/][^\\/]+\.js$/},args=>{
      const name=args.path.split(/[\\/]/).pop(),bytes=read(name==='assets.js'?target:join(base,name));src[name]=sha(bytes);
      return {contents:bytes,resolveDir:join(play,'src'),loader:'js'};
    });}}]})).outputFiles[0].text;
  assert.equal(src['assets.js'],sha(read(target)));assert(src['stage.js']&&src['ships.js']&&src['optics.js']);
  function tape(name){const b=read(join(root,'Evidence',name));inputs[name]=sha(b);return b;}
  const lines=gunzipSync(tape('Reembark/stock/views.tsv.gz')).toString().split('\n');
  const packet=i=>JSON.parse(lines[i].split('\t')[4]);
  const lap=tape('StaticSea/Final/lap.csv').toString().split('\n').find(l=>l.startsWith('811,')).split(',');
  const pitch=Number(lap[2])*Math.PI/180;
  const cases={launch:[88,30,72],low:[88,30,72],broken:[76,21,84],quarter:[25,12,46],reverse:[-77,14,57]};
  const selected=plan==='dark'?[]:plan==='low'?['low']:plan==='angles'?['low','quarter','reverse']:Object.keys(cases);
  browser=await req('playwright-core').chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--disable-component-update','--no-first-run','--mute-audio','--enable-webgl','--ignore-gpu-blocklist','--disable-sync','--host-resolver-rules=MAP * ~NOTFOUND']});
  const context=await browser.newContext({viewport:{width:1920,height:1080},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
  await context.route('**/*',async route=>{
    const url=new URL(route.request().url()),path=url.pathname.slice(1);
    if(url.origin==='https://stern.invalid'){
      if(!path)return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope" hidden></canvas>'});
      if(/^(hull\/(lod\/)?\w+\.(glb|json)|surface\/\w+\.(png|hdr))$/.test(path)){
        const bytes=read(join(site,path));assets[path]=sha(bytes);
        return route.fulfill({body:bytes,contentType:path.endsWith('.png')?'image/png':'application/octet-stream'});
      }
    }
    errors.push('Unexpected URL '+url);return route.abort();
  });
  const page=await context.newPage();page.on('pageerror',err=>errors.push(err.message));page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text().slice(0,800));}});
  await page.goto('https://stern.invalid/');await page.addScriptTag({content:code});
  const {gpu,inventory,cap}=await page.evaluate(initialize,plan);
  console.log(arm,gpu,cap);
  const report={provenance:{assets,inputs,src,bundle:sha(code),bytes:Buffer.byteLength(code),version:browser.version(),gpu,cap},inventory,views:{}};
  const save=()=>write(join(run,arm+(plan==='dark'?'-dark':'')+'.json'),JSON.stringify(report,null,2)+'\n');if(plan!=='bench')save();
  for(const [id,i] of [['02',0],['05',13],['10',43],['24',36]])for(const angle of selected){
    if(plan==='bench'&&(id!=='10'||angle!=='low'))continue;
    const split=angle==='broken',p=packet(split?54:i),s=p.world.ships[0];
    if(split)s.design=Number(id); // Replay the same recorded 5.23 s separation across fits.
    assert.equal(s.design,Number(id));assert.equal(p.ui.room,1);
    if(angle!=='launch')for(const t of p.world.ships)for(const vec of [t.f,t.p,t.v]){
      const {y,z}=vec;vec.y=y*Math.cos(pitch)-z*Math.sin(pitch);vec.z=y*Math.sin(pitch)+z*Math.cos(pitch);
    }
    const key=id+'-'+angle,job={id,angle,orbit:cases[angle],packetRow:split?54:i,tick:p.world.frame,wreck:s.wreck};
    const {view,image,mask}=await page.evaluate(capture,{p,job});
    if(plan==='bench'){
      const a=JSON.parse(read(join(run,'before.json'))),b=JSON.parse(read(join(run,'after.json')));
      const settings=[a,b].map(x=>x.inventory['10/Stern_window']);
      if(process.argv.includes('--balanced')){
        const result=await page.evaluate(balanced,settings);
        write(join(run,'timing-balanced.json'),JSON.stringify({provenance:report.provenance,...result},null,2)+'\n');
        console.log('Paired Latin-square blocks:',result.rows.length);
      }else if(process.argv.includes('--repeat')){
        const windows=[];
        for(let n=0;n<4;n++)windows.push(await page.evaluate(bench,settings));
        write(join(run,'timing-repeat.json'),JSON.stringify({provenance:report.provenance,windows},null,2)+'\n');
        for(const win of windows)console.log(win.summary);
      }else{
        const res=await page.evaluate(bench,settings);write(join(run,'timing.json'),JSON.stringify(res,null,2)+'\n');console.log(res.summary);
      }
      continue;
    }
    for(const [suffix,data] of [['',image],['-mask',mask]]){
      const buf=Buffer.from(data,'base64');write(join(run,key+'-'+arm+suffix+'.png'),buf);view['png'+suffix]=sha(buf);
    }
    report.views[key]=view;console.log(key,view.sunAlt.toFixed(3),view.coverage,view.budget.calls,view.budget.triangles);save();
  }
  assert.deepEqual(errors,[]);
  if(plan!=='bench'){report.completed=true;save();}
}finally{try{await browser?.close();}finally{rmSync(work,{recursive:true,force:true,maxRetries:4});}}
