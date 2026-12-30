// Exercise the single-file handoff with all networking and devices disabled.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {mkdirSync,mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';

const root=fileURLToPath(new URL('../../',import.meta.url)), art=join(root,'Art/FittedFleet');
const control=process.argv.includes('--base'),quick=process.argv.includes('--quick');
const fallback=process.argv.includes('--static');
const file=control?join(root,'Art/Drydock/Drydock.html'):join(art,'Fleet.html');
const proof=join(root,'Evidence/FittedFleet');mkdirSync(proof,{recursive:true});
const dir=mkdtempSync(join(proof,'offline-')),scratch=mkdtempSync(join(dir,'profile-'));
const url=pathToFileURL(file).href, sha=bytes=>createHash('sha256').update(bytes).digest('hex');
for(const key of ['TMP','TEMP','TMPDIR'])process.env[key]=scratch;
const {chromium}=await import('../../Playtest/node_modules/playwright-core/index.mjs');
const keys=['02','05','10','24'];
const report={file:sha(readFileSync(file)),requests:[],errors:[],geometry:[],sections:[],exports:[],views:[],screens:[],layouts:[]};
const output=()=>writeFileSync(join(dir,'check.json'),JSON.stringify(report,null,2));
console.log('Evidence:',dir);
function expected(key,tier){
  const raw=readFileSync(join(art,tier,key+'.glb'));
  const doc=JSON.parse(raw.subarray(20,20+raw.readUInt32LE(12)));
  const images=doc.images.length, zones={}; let trim=0;
  for(const i of doc.scenes[doc.scene||0].nodes){
    const r=doc.nodes[i];zones[r.name]=0;
    for(const j of r.children){
      const node=doc.nodes[j],prim=doc.meshes[node.mesh].primitives[0],n=doc.accessors[prim.indices].count/3;
      if(node.name.startsWith('Crest_'))trim+=n;
      zones[r.name]+=n;
    }
  }
  return {key,tier,zones,trim,images,total:Object.values(zones).reduce((a,b)=>a+b),sha:sha(raw)};
}
let browser,page;
async function snap(label){
  const image=await page.screenshot({path:join(dir,label+'.png')});
  assert(image.length>14000,`image empty ${label}`);report.screens.push({label,sha:sha(image)});
}
async function ready(key,tier){
  await page.waitForFunction(expected=>document.querySelector('canvas')?.dataset.ready===expected||!!document.querySelector('[role=alert]:not([hidden])'),key+'-'+tier);
  const error=page.locator('[role=alert]:not([hidden])');assert.equal(await error.count(),0,await error.count()?await error.first().textContent():'');
  const state=await canvas();
  assert.equal(state.ready,key+'-'+tier);assert.ok(state.webgl);return state;
}
const canvas=()=>page.locator('canvas').evaluate(c=>({...c.dataset,webgl:!!c.getContext('webgl2')}));
const click=id=>page.locator('#'+id).click();
async function download(id){
  const [dl]=await Promise.all([page.waitForEvent('download'),click(id)]);
  const data=readFileSync(await dl.path());
  report.exports.push({name:dl.suggestedFilename(),bytes:data.length,sha:sha(data)});await dl.delete();
  return data;
}
async function scrub(t){
  await page.locator('#clock').evaluate((el,v)=>{el.value=String(v);el.dispatchEvent(new Event('input',{bubbles:true}));},t);
  await page.waitForFunction(t=>Math.abs(+document.querySelector('canvas').dataset.elapsed-t)<.001,t);
}
async function shot(key,tier){
  await page.locator(`[data-ship="${key}"]`).click();
  await page.locator(`[data-tier="${tier}"]`).click();
  const truth=expected(key,tier), state=await ready(key,tier);
  assert.equal(+state.maps,truth.images);assert.equal(+state.tris,truth.total);
  assert.equal(+state.drawn,truth.total,'actual colour draw');
  assert.equal(+state.elapsed,0);report.geometry.push(truth);await snap(`${key}-${tier}`);
  if(quick)return;
  const bytes=await download('save');assert.equal(sha(bytes),truth.sha,`${key} ${tier} content changed`);
  await click('trim');assert.equal(+(await canvas()).tris,truth.total-truth.trim);
  await click('trim');assert.equal(+(await canvas()).tris,truth.total);
  const section=page.locator('#section');
  for(const [part,count] of Object.entries(truth.zones)){
    await section.selectOption(part);const actual=+(await canvas()).tris;assert.equal(actual,count,part);
    assert.equal(+(await canvas()).drawn,count,'actual '+part+' triangles');
    report.sections.push([key,tier,part,count]);
  }
  await section.selectOption('All');assert.equal(+(await canvas()).tris,truth.total);
  for(const label of ['profile','bow','stern','deck','quarter']){
    await page.locator('#view').selectOption(label);assert.equal((await canvas()).view,label);
    report.views.push([key,tier,label]);
  }
  if(tier==='Near'){
    for(const label of ['casting','detail']){
      await click(label);await snap(`${key}-${label}`);assert.equal((await canvas()).view,label);
      report.views.push([key,tier,label]);
      assert.equal(await page.inputValue('#view'),'focus','macro not reflected by control');
    }
    const png=await download('png');assert.equal(png.subarray(1,4).toString(),'PNG');
    assert.ok(png.readUInt32BE(16)>=700 && png.readUInt32BE(20)>=320 && png.length>30000);
  }
  await scrub(7);assert.equal(+(await canvas()).tris,truth.total);await snap(`${key}-${tier}-split`);
  await scrub(11);await click('restore');assert.equal(+(await canvas()).elapsed,0);
  console.log('PASS',key,tier,state.tris,'triangles',state.maps,'maps',report.sections.length,'section checks');output();
}
async function layout(w,h){
  await page.setViewportSize({width:w,height:h});await page.evaluate(async()=>{await document.fonts.ready;await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));});
  const result=await page.evaluate(()=>{
    const problems=[];const canvas=document.querySelector('canvas').getBoundingClientRect();
    if(document.documentElement.scrollWidth>innerWidth+1)problems.push('horizontal scroll');
    for(const b of document.querySelectorAll('button,input,select,a')){
      if(!b.getClientRects().length)continue;
      const r=b.getBoundingClientRect(),label=b.id||b.textContent.trim().slice(0,22);
      if(r.left<-.5||r.right>innerWidth+1||r.top<-.5||r.bottom>innerHeight+1)problems.push('bounds '+label);
      if(r.height<27||r.width<28)problems.push('size '+label);
      if(!b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)))problems.push('overlap '+label);
      if(b.scrollWidth>b.clientWidth+3 && b.tagName==='BUTTON')problems.push('overflow '+label);
    }
    return {w:innerWidth,h:innerHeight,stage:[Math.round(canvas.width),Math.round(canvas.height)],problems};
  });
  report.layouts.push(result);await snap(`size-${w}x${h}`);output();
  assert.ok(result.stage[0]>Math.min(w*.55,650)&&result.stage[1]>=Math.min(205,h*.34),JSON.stringify(result));
  assert.deepEqual(result.problems,[],`layout ${w}: ${result.problems.join(', ')}`);
}
async function behavior(){
  await click('play');await page.waitForFunction(()=>+document.querySelector('canvas').dataset.elapsed>.18);
  await click('play');const t=(await canvas()).elapsed;assert(+t>0&&+t<11);
  await page.keyboard.press('Escape');await page.keyboard.press('0');await page.waitForFunction(()=>+document.querySelector('canvas').dataset.elapsed===0);
  await page.keyboard.press('w');assert.equal(await page.locator('#wire').getAttribute('aria-pressed'),'true');await snap('wire');
  await page.keyboard.press('w');await page.keyboard.press('t');assert.equal(await page.locator('#spin').getAttribute('aria-pressed'),'true');
  const area=await page.locator('canvas').boundingBox();const x=area.x+area.width/2,y=area.y+area.height/2;
  await page.mouse.move(x,y);await page.mouse.down();await page.mouse.move(x+75,y+24,{steps:6});await page.mouse.up();
  assert.equal(await page.locator('#spin').getAttribute('aria-pressed'),'false');
  await page.mouse.wheel(0,-135);await page.keyboard.press('f');
  const tier=(await canvas()).ready.split('-')[1];await page.keyboard.press('1');await ready('02',tier);
  await click('detail');assert.equal(await page.inputValue('#view'),'focus','close-up does not select an invisible view');
  await page.selectOption('#view','quarter');assert.equal((await canvas()).view,'quarter');
  await page.locator('canvas').focus();const before=await download('png');
  await page.keyboard.press('Shift+Equal');const zoomed=await download('png');
  assert.notEqual(sha(before),sha(zoomed),'Shift and + did not zoom');
  await page.keyboard.press('-');assert.equal(sha(before),sha(await download('png')),'zoom did not reverse');
  await click('help');assert.ok(await page.locator('dialog[open]').isVisible());await snap('instructions');await page.keyboard.press('Escape');
  await page.evaluate(()=>{for(const k of ['10','24','02','10','05'])document.querySelector(`[data-ship="${k}"]`).click();});
  await page.locator('[data-tier="Near"]').click();await ready('05','Near');assert.equal(+(await canvas()).tris,expected('05','Near').total);
}
async function recovery(){
  await scrub(3.1);const before=sha(await download('png'));
  const result=await page.evaluate(async()=>{
    const c=document.querySelector('canvas'), gl=c.getContext('webgl2'),ext=gl.getExtension('WEBGL_lose_context');
    if(!ext)return false;
    const once=kind=>new Promise(r=>c.addEventListener(kind,()=>r(),{once:true}));
    const lost=once('webglcontextlost');ext.loseContext();await lost;
    if(document.querySelector('canvas').dataset.ready||document.querySelector('#problem').hidden||
        !['#png','#clock','#play','#view','#casting'].every(s=>document.querySelector(s).disabled))return false;
    const restored=once('webglcontextrestored');await new Promise(r=>setTimeout(r,180));ext.restoreContext();await restored;return true;
  });
  assert(result,'no restore test');await ready('05','Near');assert.equal(+(await canvas()).elapsed,3.1);
  report.recovery=[before,sha(await download('png'))];assert.equal(report.recovery[0],report.recovery[1],'recovered WebGL pixels');
  await snap('restored');await click('restore');report.recovered=true;
}
async function stills(){
  for(const key of keys){
    await page.locator(`[data-ship="${key}"]`).click();
    await page.waitForFunction(k=>{const e=document.querySelector('#still');return document.querySelector('#code').textContent===k&&
      !document.querySelector('#problem').hidden&&document.querySelector('#problem').innerText.includes('Static render')&&!e.hidden&&e.complete&&e.naturalWidth>400;},key);
    assert.equal(await page.locator('#metrics').textContent(),'Static view');
    for(const selector of ['#clock','#play','#png','#wire','#section'])assert.ok(await page.isDisabled(selector));
    assert.ok(await page.isEnabled('#save'));await snap('static-'+key);
    const bytes=await download('save');assert.equal(sha(bytes),expected(key,'Near').sha);
  }
  await page.locator('[data-tier="Far"]').click();assert.equal(sha(await download('save')),expected('24','Far').sha);
  report.static=true;
}
try{
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:[
    '--mute-audio','--disable-audio-input','--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND',
    '--disable-component-update',fallback?'--disable-webgl':'--enable-webgl',...(process.argv.includes('--software')?['--use-angle=swiftshader','--enable-unsafe-swiftshader']:[])]});
  report.browser=browser.version();
  const context=await browser.newContext({offline:true,permissions:[],acceptDownloads:true,serviceWorkers:'block',viewport:{width:1440,height:900},deviceScaleFactor:1});
  await context.route('**/*',r=>{
    const p=r.request().url();if(p===url||p.startsWith('blob:')||p.startsWith('data:'))return r.continue();
    report.errors.push('unexpected resource '+p.slice(0,100));return r.abort();
  });
  page=await context.newPage();page.setDefaultTimeout(20000);
  page.on('pageerror',e=>report.errors.push(e.message));page.on('console',m=>{if(m.type()==='error')report.errors.push(m.text().slice(0,390));});
  page.on('websocket',()=>report.errors.push('network socket'));page.on('request',r=>{if(!r.url().startsWith('blob:'))report.requests.push(r.url().slice(0,120));});
  await page.goto(url,{waitUntil:'load',timeout:60000});assert.equal(await page.evaluate(()=>navigator.onLine),false);
  assert.equal(await page.locator('#clock').count(),1,'breakup scrubber is required');
  if(fallback)await stills();
  else if(quick){await shot('02','Near');await click('casting');await snap('casting');await scrub(7);await snap('scrub');await click('restore');await behavior();await recovery();}
  else{
    for(const [i,key] of keys.entries())for(const tier of i%2?['Far','Near']:['Near','Far'])await shot(key,tier);
    await behavior();await recovery();
  }
  if(!fallback)for(const [w,h] of [[1920,1080],[1366,768],[1024,650],[900,680],[800,520],[768,1024],[620,700],[390,844],[320,568],[844,390]])await layout(w,h);
  assert.deepEqual(report.errors,[]);assert.deepEqual(report.requests,[url]);report.pass=true;
  console.log('PASS',report.geometry.length,'assets',report.sections.length,'isolations',report.views.length,'views',report.exports.length,'downloads',report.layouts.length,'layouts; no outside requests');
}catch(error){if(page)await snap('failure').catch(()=>{});console.error(report.errors.slice(0,4));throw error;}
finally{output();await browser?.close();rmSync(scratch,{force:true,recursive:true});}
