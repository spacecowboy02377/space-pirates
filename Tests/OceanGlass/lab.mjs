// Pipe-only Playwright; allow exactly the local fixture and intercepted ZIP art.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {mkdirSync,mkdtempSync,readFileSync as read,copyFileSync,rmSync,writeFileSync} from 'node:fs';
import {join,relative,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createRequire} from 'node:module';
export const root=fileURLToPath(new URL('../../',import.meta.url)),test=join(root,'Tests/OceanGlass'),out=join(root,'Evidence/OceanGlass');
export const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const play=join(root,'Playtest'),load=createRequire(join(play,'package.json')),src=join(play,'src');
const save=(dir,name,obj)=>writeFileSync(join(dir,name),JSON.stringify(obj,null,2)+'\n');

async function bundle(tmp,control,receipt,live,rim){
  const es=load('esbuild');
  const portraits=Object.fromEntries(['02','05','10','24'].map(id=>[id,'data:image/png;base64,'+read(join(root,`Unity/Assets/Resources/HullPortraits/${id}.png`)).toString('base64')]));
  const options={absWorkingDir:play,bundle:true,write:false,platform:'browser',target:'chrome110',minify:true,metafile:true,legalComments:'eof',define:{__HULL_PORTRAITS__:JSON.stringify(portraits)}};
  const actual=await es.build({...options,format:'esm',entryPoints:[join(src,'flight.js'),join(src,'pcm.js')],outdir:join(tmp,'retail')});
  receipt.rebuiltJS=sha(actual.outputFiles.find(x=>x.path.endsWith('flight.js')).contents);
  receipt.base=receipt.rebuiltJS===receipt.retailJS?'04.4':'live';
  if(!live)assert.equal(receipt.base,'04.4','unpatched Flight 04.4 must reproduce; opt into live comparisons with --live');
  const file='Playtest/src/orrery.js',variant=join(tmp,file),patch=join(test,'OceanGlass.diff');
  mkdirSync(join(tmp,'Playtest/src'),{recursive:true});copyFileSync(join(root,file),variant);
  if(!control){
    execFileSync('git',['apply','--no-index','--include='+file,patch],{cwd:tmp});receipt.patch=sha(read(patch));
    if(rim){
      const extra=join(test,'LeanRim.diff');receipt.materialOnly=sha(read(variant));
      execFileSync('git',['apply','--no-index','--include='+file,extra],{cwd:tmp});receipt.rim=sha(read(extra));
    }
  }
  receipt.control=control;receipt.original=sha(read(join(root,file)));receipt.trial=sha(read(variant));
  assert.equal(receipt.original,'909ea5078fa27d9a104420f7b7c5ba0bb9945b126b3b136a22fee849b45131e4','Earth source moved; refuse to mix material baselines');
  assert.equal(receipt.original===receipt.trial,control);
  const code=await es.build({...options,stdin:{resolveDir:play,contents:`import * as T from 'three';import {Ocean} from './src/stage.js';
      import {Orrery as Trial} from 'lab:trial';import {Optics} from './src/optics.js';import {sunward} from './src/firmament.js';
      window.lib={T,Trial,Ocean,Optics,sunward};`},plugins:[{name:'isolated',setup(b){
    b.onResolve({filter:/^lab:trial$/},()=>({path:variant,namespace:'lab'}));
    b.onLoad({filter:/.*/,namespace:'lab'},()=>({contents:read(variant,'utf8'),resolveDir:src}));
  }}]});
  const text=code.outputFiles[0].text;receipt.bundle=sha(text);receipt.esbuild=es.version;
  receipt.modules={};for(const path of Object.keys(code.metafile.inputs))if(path.startsWith('src/'))receipt.modules[path]=sha(read(resolve(play,path)));
  return text;
}

export async function lab(name,job,{control=false,live=false,rim=false,width=1280,height=720}={}){
  assert(/^[\w-]+$/.test(name));mkdirSync(out,{recursive:true});const dir=join(out,name);mkdirSync(dir);
  const tmp=mkdtempSync(join(out,'lab-')),art=join(tmp,'art'),files={},errors=[];
  const env={TEMP:tmp,TMP:tmp,TMPDIR:tmp,HOME:tmp,USERPROFILE:tmp,APPDATA:join(tmp,'AppData/Roaming'),LOCALAPPDATA:join(tmp,'AppData/Local'),GIT_CONFIG_NOSYSTEM:'1',GIT_CONFIG_GLOBAL:'NUL',PYTHONDONTWRITEBYTECODE:'1'};
  for(const d of [env.APPDATA,env.LOCALAPPDATA])mkdirSync(d,{recursive:true});
  Object.assign(process.env,env);let chrome;
  try{
    execFileSync('python',['-B',join(test,'fixture.py'),art],{cwd:root});
    const receipt=JSON.parse(read(join(art,'receipt.json'))),packet=JSON.parse(read(join(art,'launch.json')));
    const body=await bundle(tmp,control,receipt,live,rim);
    chrome=await load('playwright-core').chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
      args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-component-update','--disable-sync','--disable-breakpad','--no-default-browser-check','--host-resolver-rules=MAP * ~NOTFOUND','--disable-features=OptimizationHints,MediaRouter','--no-proxy-server','--disable-gpu-shader-disk-cache']});
    const context=await chrome.newContext({viewport:{width,height},deviceScaleFactor:1,offline:true,serviceWorkers:'block',permissions:[]});
    const origin='https://glass.invalid';
    await context.route('**/*',async route=>{
      const url=new URL(route.request().url()),key=url.pathname.slice(1);
      if(url.origin===origin&&route.request().method()==='GET'&&!url.search){
        if(!key)return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope"></canvas>'});
        if(Object.hasOwn(receipt.art,key)){
          const bytes=read(join(art,key));assert.equal(sha(bytes),receipt.art[key]);files[key]=sha(bytes);
          return route.fulfill({contentType:key.endsWith('.png')?'image/png':key.endsWith('.json')?'application/json':'application/octet-stream',body:bytes});
        }
      }
      errors.push('Unexpected request '+url);return route.abort();
    });
    const page=await context.newPage();page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(['error','warning'].includes(m.type())){if(m.type()==='error'){console.error(m.text().slice(0,1800));errors.push(m.text());}else(receipt.warnings??=[]).push(m.text().slice(0,300));}});
    await page.goto(origin+'/');await page.addScriptTag({content:body});receipt.chrome=chrome.version();
    const png=(id,url)=>{const b=Buffer.from(url.split(',').at(-1),'base64');writeFileSync(join(dir,id+'.png'),b);return sha(b);};
    await job({page,packet,receipt,png,dir,save:(n,data)=>save(dir,n,data)});
    assert.deepEqual(errors,[]);assert.deepEqual(files,receipt.art);receipt.fulfilled=Object.keys(files).length;
    save(dir,'receipt.json',receipt);console.log('OK',relative(root,dir),receipt.fulfilled,'verified assets');
  }finally{try{await chrome?.close();}finally{rmSync(tmp,{recursive:true,force:true,maxRetries:5});}}
}
