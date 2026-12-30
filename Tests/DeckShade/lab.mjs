// No player, listener, saved state or staged executable. The only writable client
// source is a disposable copy of optics.js. Import the patched shader via esbuild.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {copyFileSync,existsSync,mkdirSync,mkdtempSync,readFileSync,rmSync} from 'node:fs';
import {createRequire} from 'node:module';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

export const root=fileURLToPath(new URL('../../',import.meta.url));
export const evidence=join(root,'Evidence/DeckShade');
export const sha=data=>createHash('sha256').update(data).digest('hex');
const play=join(root,'Playtest'),src=join(play,'src'),load=createRequire(join(play,'package.json'));
const assets=join(root,'Evidence/Builds/Stage-P/Flight');
const diff=join(evidence,'optics.diff');
const original=join(src,'optics.js');
const read=p=>readFileSync(p,'utf8');

async function bundle(scratch,control){
  // git apply fails if the parent has moved the integration point. No edits or
  // search-and-replace on the working tree; dependencies resolve beside the real module.
  const target=join(scratch,'Playtest/src/optics.js');
  mkdirSync(join(scratch,'Playtest/src'),{recursive:true});
  copyFileSync(original,target);
  if(!control)execFileSync('git',['apply','--no-index','--include=Playtest/src/optics.js',diff],{cwd:scratch});
  const build=await load('esbuild').build({absWorkingDir:play,bundle:true,write:false,platform:'browser',target:'chrome110',minify:true,
    stdin:{resolveDir:play,contents:`import * as T from 'three';import {Optics as Stock} from './src/optics.js';
      import {Optics as Trial} from 'deck:trial';import {Ocean} from './src/stage.js';window.library={T,Stock,Trial,Ocean};`},
    plugins:[{name:'private-optics',setup(b){
      b.onResolve({filter:/^deck:trial$/},()=>({path:target,namespace:'variant'}));
      b.onLoad({filter:/.*/,namespace:'variant'},()=>({contents:read(target),resolveDir:src}));
    }}]});
  const body=build.outputFiles[0].text;
  return {body,hashes:{bundle:sha(body),original:sha(read(original)),variant:sha(read(target)),
    ...(control?{}:{diff:sha(read(diff)),shade:sha(read(join(src,'deck-shade.js')))})}};
}

export async function withLab(fn,{control=false,width=1280,height=720}={}){
  mkdirSync(evidence,{recursive:true});
  const profile=join(process.env.LOCALAPPDATA||'.','hermes/profiles/td-game-models/cache/scratch');
  const scratch=mkdtempSync(join(existsSync(profile)?profile:evidence,'deck-shade-'));
  for(const key of ['TEMP','TMP','TMPDIR'])process.env[key]=scratch;
  let browser;
  try{
    const {body,hashes}=await bundle(scratch,control),errors=[],files={};
    browser=await load('playwright-core').chromium.launch({headless:true,
      executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking']});
    const context=await browser.newContext({viewport:{width,height},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
    await context.route('**/*',async route=>{
      const url=new URL(route.request().url()),name=url.pathname.slice(1);
      if(url.origin==='https://deck.invalid'){
        if(!name)return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope"></canvas>'});
        if(/^(?:hull\/(?:lod\/)?\w+\.(?:glb|json)|surface\/\w+\.(?:png|hdr))$/.test(name)){
          const bytes=readFileSync(join(assets,name));files[name]=sha(bytes);
          return route.fulfill({body:bytes,contentType:name.endsWith('.png')?'image/png':'application/octet-stream'});
        }
      }
      errors.push(`blocked ${url}`);return route.abort();
    });
    const page=await context.newPage();
    page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text().slice(0,1200));}});
    await page.goto('https://deck.invalid/');await page.addScriptTag({content:body});
    const result=await fn(page,{hashes,files,browser:browser.version(),width,height});
    assert.deepEqual(errors,[]);return result;
  }finally{try{await browser?.close();}finally{rmSync(scratch,{recursive:true,force:true,maxRetries:4});}}
}
