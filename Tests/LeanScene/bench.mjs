import assert from 'node:assert/strict';
import {mkdirSync,mkdtempSync,rmSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {chromium,routeLocal,sha} from '../FleetPerf/site.mjs';
import {inspectField} from '../FleetPerf/metrics.mjs';
import {inputs,output} from './inputs.mjs';
import {install,inventory} from './client.mjs';

export function save(dir,name,data){writeFileSync(join(dir,name),JSON.stringify(data,null,2)+'\n');}
export function image(dir,name,png){
  const buffer=Buffer.from(png,'base64');assert.equal(buffer.toString('ascii',1,4),'PNG');
  writeFileSync(join(dir,name+'.png'),buffer);return sha(buffer);
}
export async function run(label,experiment,hook=null){
  assert(/^[a-zA-Z0-9-]+$/.test(label));
  const {site,data,provenance,manifest}=await inputs();
  if(hook)await hook(site,provenance);
  const dir=join(output,label);mkdirSync(dir);
  const tmp=mkdtempSync(join(dir,'.chrome-'));
  const env={...process.env,TEMP:tmp,TMP:tmp,TMPDIR:tmp};
  // Playwright computes its temporary paths in this Node process as well.
  Object.assign(process.env,{TEMP:tmp,TMP:tmp,TMPDIR:tmp});
  const errors=[];let browser;
  try{
    const angle=process.env.LEAN_ANGLE;assert(!angle||['d3d11','gl','vulkan','d3d11on12'].includes(angle));
    browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',env,
      args:[...(angle?['--use-angle='+angle]:[]),'--disable-background-networking','--disable-sync','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND','--disable-component-update',
      '--enable-webgl','--ignore-gpu-blocklist','--disable-gpu-shader-disk-cache','--disable-renderer-backgrounding','--disable-background-timer-throttling',
      '--mute-audio','--disable-audio-input','--window-size=1280,720']});
    const ctx=await browser.newContext({viewport:{width:1280,height:720},deviceScaleFactor:1,offline:true,serviceWorkers:'block',permissions:[]});
    const hashes=await routeLocal(ctx,site,null,null,errors);
    await ctx.addInitScript(install);
    const page=await ctx.newPage();
    page.on('pageerror',e=>errors.push(String(e)));
    page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,300));});
    page.on('websocket',()=>errors.push('unexpected socket'));
    page.on('crash',()=>errors.push('crash'));
    await page.goto('https://fleet.invalid/');await page.click('#launch:enabled',{timeout:10000});
    await page.waitForFunction(()=>window.go||document.querySelector('#note.bad'),null,{timeout:60000});
    assert(await page.evaluate(()=>window.go),await page.locator('#note').textContent());
    const environment=await page.evaluate(inventory,data);
    assert(!/swiftshader|llvmpipe|software|basic render driver/i.test(environment.gpu),'not a hardware measurement');
    console.log(browser.version(),environment.gpu,'timer',environment.timer,'AA',environment.samples);
    save(dir,'inputs.json',{provenance,environment,hashes,browser:browser.version()});
    const validate=(tag,probe)=>{
      const verified=inspectField(probe,tag,probe.level,{expect:'lod',near:160,far:350,width:1280,height:720},site.full);
      assert.deepEqual(verified.issues,[]);return verified;
    };
    await experiment({dir,page,environment,validate});
    for(const [file,hash] of Object.entries(hashes)){assert(!file.startsWith('fx/'));assert.equal(hash,manifest[file],file);}
    assert.deepEqual(errors,[]);save(dir,'status.json',{errors,resources:Object.keys(hashes).length});
  } finally {
    await browser?.close();rmSync(tmp,{recursive:true,force:true,maxRetries:3});
    if(errors.length)console.error(errors);
  }
}
