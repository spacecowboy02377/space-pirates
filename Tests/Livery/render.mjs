// Local route fulfillment only: no listening socket, game, asset build or existing Chrome profile.
import assert from 'node:assert/strict';
import {mkdtempSync, mkdirSync, readFileSync, rmSync, writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url)), path=join(root,'Evidence/Livery');
mkdirSync(path,{recursive:true});
const roster=JSON.parse(readFileSync(join(path,'roster.json'),'utf8'));
assert.equal(roster.length,12,'Run python -B Tests/Livery/check.py first');
const code=await build({absWorkingDir:root,entryPoints:['Tests/Livery/studio.js'],format:'esm',bundle:true,
  nodePaths:[join(root,'Playtest/node_modules')],platform:'browser',target:'chrome110',write:false});
const scratch=mkdtempSync(join(root,'Tests/Livery/.chrome-'));
process.env.TMP=process.env.TEMP=process.env.TMPDIR=scratch;
const requested=process.argv.slice(2), errors=[];
let browser;
try {
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||process.env.CHROME_BIN||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    headless:true,args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking','--disable-component-update','--enable-unsafe-swiftshader','--mute-audio','--host-resolver-rules=MAP * ~NOTFOUND']});
  const page=await browser.newPage({viewport:{width:1280,height:720},serviceWorkers:'block',offline:true});
  page.on('pageerror',e=>{errors.push(e.message); console.error(e);});
  page.on('console',m=>{if (m.type()==='error') {errors.push(m.text()); console.error(m.text());}});
  await page.route('**/*',route=>{
    const url=new URL(route.request().url());
    if(url.origin!=='http://livery.test') return route.abort();
    if(url.pathname==='/') return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><canvas></canvas><script type="module" src="/proof.js"></script>'});
    if(url.pathname==='/proof.js') return route.fulfill({contentType:'text/javascript',body:code.outputFiles[0].text});
    if(url.pathname==='/favicon.ico') return route.fulfill({status:204});
    const hbr=url.pathname.match(/^\/hbr\/(Crew|Captain|Officer)\.bytes$/);
    if(hbr) return route.fulfill({path:join(root,'Unity/Assets/Resources/Harbor',hbr[1]+'.bytes')});
    const parsed=url.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);
    if(!parsed) return route.abort();
    const [,type,name]=parsed;
    const dir=type==='surface'?'Unity/Assets/Resources/Surface':name.endsWith('json')?'Art/Fitout':/^\d/.test(name)?'Art/Shipyard/Web':'Art/Harbor/Web';
    return route.fulfill({path:join(root,dir,name)});
  });
  await page.goto('http://livery.test/');
  const info=await page.evaluate(async roster=>window.prepare(roster),roster);
  console.log(info);
  const studies=['aft','fore','watch','houses','cabin-720','deck-720','cabin-1080','cabin-hdr'];
  const shots=requested.length?requested.filter(x=>x!=='controls'):studies, results={};
  for(const shot of shots){
    assert.ok(studies.includes(shot));
    const {images,...summary}=await page.evaluate(shot=>window.draw(shot),shot);
    for(const [suffix,image] of Object.entries(images)) {
      const bytes=Buffer.from(image.split(',')[1],'base64'); assert.ok(bytes.length>5000);
      writeFileSync(join(path,shot+suffix+'.png'),bytes);
    }
    results[shot]=summary;
    const delta=summary.calls-summary.baseCalls, triangles=summary.triangles-summary.baseTriangles;
    console.log(shot, {delta,triangles,pixels:summary.changed});
    assert.equal(summary.error,0);
    assert.equal(delta,summary.count*summary.passes);
    assert.ok(triangles<=summary.count*summary.passes*240);
    assert.ok(summary.changed.every(x=>x>36),shot+' lost a fitted shoulder');
  }
  if(!requested.length || requested.includes('controls')){
    const native=await page.evaluate(()=>window.equality());
    for(const [name,image] of Object.entries(native)) writeFileSync(join(path,name+'.png'),Buffer.from(image.split(',')[1],'base64'));
  }
  if(!requested.length){
    const data=JSON.parse(readFileSync(join(path,'managed.json'),'utf8'));
    const {images,...proof}=await page.evaluate(data=>window.hbr(data),data);
    assert.equal(proof.error,0); assert.equal(proof.calls-proof.baseCalls,12);
    assert.equal(proof.triangles,results.watch.triangles); assert.equal(proof.baseTriangles,results.watch.baseTriangles);
    console.log('Managed HBR1 geometry via WebGL',proof);
    results['hbr-webgl']=proof;
    for(const [suffix,image] of Object.entries(images))writeFileSync(join(path,'hbr-webgl'+suffix+'.png'),Buffer.from(image.split(',')[1],'base64'));
  }
  const released=await page.evaluate(()=>window.cleanup());
  assert.deepEqual(errors,[]);
  if(!requested.length) assert.deepEqual(released,{geometries:14,textures:26});
  else assert.ok(released.geometries>=3 && released.textures>=2);
  console.log('Freed on final teardown',released);
  if (!requested.length) writeFileSync(join(path,'webgl.json'),JSON.stringify({info,results,released},null,2)+'\n');
} finally {
  await browser?.close(); rmSync(scratch,{recursive:true,force:true,maxRetries:5});
}
