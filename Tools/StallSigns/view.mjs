// In-memory rendering only: no server, URL navigation, gameplay, saves or downloads.
// node Tools/StallSigns/view.mjs
import {readFileSync,writeFileSync,mkdirSync,rmSync,mkdtempSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url));
const evidence=join(root,'Evidence/StallSigns');mkdirSync(evidence,{recursive:true});
const bundle=await build({absWorkingDir:root,entryPoints:['Tools/StallSigns/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],bundle:true,write:false,platform:'browser',format:'iife'});
const scratch=mkdtempSync(join(root,'Tests/StallSigns/view-'));
process.env.TMP=process.env.TEMP=process.env.TMPDIR=scratch;
let browser;
try{
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
    args:['--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND','--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader']});
  const context=await browser.newContext({offline:true,serviceWorkers:'block'});
  const errors=[];
  await context.route('**/*',r=>{errors.push(r.request().url());return r.abort();});
  const page=await context.newPage();
  page.on('pageerror',e=>errors.push(e.message));
  page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
  await page.evaluate(bundle.outputFiles[0].text);
  for(const asset of ['Market.glb','Captain.glb','Sky.hdr',...['metal','gold','cloth','wood','glass'].flatMap(n=>[n+'.png',n+'_N.png',n+'_M.png'])]){
    const path=join(root,asset.endsWith('.glb')?'Art/Harbor/Web':'Unity/Assets/Resources/Surface',asset);
    await page.evaluate(([key,data])=>window.put(key,data),[asset,readFileSync(path).toString('base64')]);
  }
  const shots=await page.evaluate(()=>window.show());
  assert.deepEqual(errors,[]);
  for(const [name,jpg] of Object.entries(shots.images))writeFileSync(join(evidence,`${name}.jpg`),Buffer.from(jpg.split(',')[1],'base64'));
  console.log(shots.info,'network requests:',errors.length);
}finally{await browser?.close();rmSync(scratch,{recursive:true,force:true,maxRetries:5,retryDelay:300});}
