import {createRequire} from 'node:module';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {dirname,join,resolve,extname} from 'node:path';
import {readFileSync,writeFileSync,mkdtempSync,rmSync,mkdirSync,copyFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
import {gunzipSync} from 'node:zlib';
const here=dirname(fileURLToPath(import.meta.url)),root=resolve(here,'../..');
export const out=join(root,'Evidence/KeelHistory'),frozen=join(here,'frozen');
const load=createRequire(join(root,'Playtest/package.json')),esbuild=load('esbuild');
const play=join(frozen,'Playtest'),stage=join(frozen,'Flight'),optics='Playtest/src/optics.js';
const tmp=join(out,'scratch');for(const key of ['TEMP','TMPDIR','TMP'])process.env[key]=tmp;
export const sha=b=>createHash('sha256').update(b).digest('hex');
const get=f=>readFileSync(f,'utf8');
const manifest=JSON.parse(get(join(out,'inputs.json')));
async function verify(){
  for(const [file,sum] of Object.entries(manifest.files))assert.equal(sha(readFileSync(join(frozen,file))),sum,file);
  const portraits=Object.fromEntries(['02','05','10','24'].map(id=>[id,'data:image/png;base64,'+readFileSync(join(frozen,`Unity/Assets/Resources/HullPortraits/${id}.png`)).toString('base64')]));
  const common={absWorkingDir:play,nodePaths:[join(root,'Playtest/node_modules')],bundle:true,write:false,platform:'browser',target:'chrome110',minify:true,legalComments:'eof'};
  const release=await esbuild.build({...common,format:'esm',entryPoints:['src/flight.js','src/pcm.js'],outdir:tmp,define:{__HULL_PORTRAITS__:JSON.stringify(portraits)}});
  for(const f of release.outputFiles){const name=f.path.replace(/.*[\\/]/,'');assert.equal(sha(f.contents),manifest.files['Flight/'+name],name+' release mismatch');}
  return common;
}
export const tape=()=>gunzipSync(readFileSync(join(out,'tape.jsonl.gz'))).toString().trim().split('\n').map(JSON.parse);
export const save=(f,data)=>writeFileSync(f,JSON.stringify(data,null,2)+'\n');
export async function lab(candidate,fn){
  const scratch=mkdtempSync(join(tmp,'local-'));let browser;
  try{
    for(const key of ['TEMP','TMPDIR','TMP'])process.env[key]=scratch;
    const common=await verify();
    const target=join(scratch,optics);mkdirSync(dirname(target),{recursive:true});copyFileSync(join(frozen,optics),target);
    const motion='Playtest/src/motion.js',vectors=join(scratch,motion),rig=candidate==='pose'||candidate==='both';
    if(rig)copyFileSync(join(frozen,motion),vectors);
    if(candidate){assert(/^[\w-]+$/.test(candidate));const patch=join(here,candidate+'.diff');
      execFileSync('git',['apply','--no-index','--include='+optics,'--include='+motion,patch],{cwd:scratch});}
    const {outputFiles}=await esbuild.build({...common,stdin:{resolveDir:play,contents:`import * as T from 'three';import {Ocean} from './src/stage.js';import {Readout} from './src/hud.js';import {Optics as Stock} from './src/optics.js';import {Optics as Test} from 'keel:optics';window.lib={T,Stock,Test,Ocean,Readout};`},plugins:[{name:'private',setup(b){
      b.onResolve({filter:/^keel:optics$/},()=>({path:target,namespace:'private'}));
      if(rig)b.onResolve({filter:/^\.\/motion\.js$/,namespace:'private'},()=>({path:vectors,namespace:'private'}));
      b.onLoad({filter:/.*/,namespace:'private'},args=>({contents:get(args.path),resolveDir:join(play,'src')}));
    }}]});
    const bundle=outputFiles[0].text,meta={archive:manifest.sha256,stage:manifest.files['Flight/flight.js'],rebuiltExact:true,source:manifest.files[optics],variant:sha(readFileSync(target)),patch:candidate&&sha(readFileSync(join(here,candidate+'.diff'))),bundle:sha(bundle),tape:sha(readFileSync(join(out,'tape.jsonl.gz'))),files:[]};
    if(rig){meta.motion=manifest.files[motion];meta.pose=sha(readFileSync(vectors));assert.notEqual(meta.motion,meta.pose);}
    browser=await load('playwright-core').chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--mute-audio','--disable-background-networking','--disable-sync','--disable-component-update','--enable-webgl','--ignore-gpu-blocklist','--host-resolver-rules=MAP * ~NOTFOUND','--no-proxy-server']});
    meta.browser=browser.version();const errors=[];
    const ctx=await browser.newContext({viewport:{width:1280,height:720},deviceScaleFactor:1,offline:true,serviceWorkers:'block',permissions:[]});
    await ctx.route('**/*',route=>{
      const url=new URL(route.request().url()),name=url.pathname.slice(1);
      if(url.origin==='https://keel.invalid'){
        if(!name)return route.fulfill({body:get(join(stage,'index.html')).replace('<script src="flight.js" type="module"></script>',''),contentType:'text/html'});
        if(/^((?:fonts|surface|hull(?:\/lod)?|cards)\/[\w-]+\.(?:woff2|glb|jpg|hdr|png|json)|style\.css|mark\.svg)$/.test(name)){
          const contentType=({'.css':'text/css','.woff2':'font/woff2','.jpg':'image/jpeg','.png':'image/png','.svg':'image/svg+xml','.json':'application/json'})[extname(name)]||'application/octet-stream';
          meta.files.push(name);return route.fulfill({body:readFileSync(join(stage,name)),contentType});
        }
      }
      errors.push('blocked '+url);return route.abort();
    });
    const page=await ctx.newPage();page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text().slice(0,2500));}});
    await page.goto('https://keel.invalid/');await page.addScriptTag({content:bundle});
    const data=await fn(page,meta);assert.deepEqual(errors,[]);return data;
  }finally{try{await browser?.close();}finally{rmSync(scratch,{recursive:true,force:true,maxRetries:4});}}
}
if(process.argv[1]===fileURLToPath(import.meta.url)){await verify();console.log('Release and frozen inputs match.');}
