// Exercise only the delivered HTML, with the local Playtest driver. No player, server or timing samples.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';
const root = fileURLToPath(new URL('../../', import.meta.url));
const output = join(root,'Evidence/Drydock');
const file = join(root,'Art/Drydock/Drydock.html');
const url = pathToFileURL(file).href;
const sha = data => createHash('sha256').update(data).digest('hex');
assert.ok(existsSync(file), 'A file:// inspector must exist before testing');
mkdirSync(output,{recursive:true});
const scratch = mkdtempSync(join(output,'browser-'));
for (const key of ['TEMP', 'TMP', 'TMPDIR']) process.env[key] = scratch;
const {chromium} = await import('../../Playtest/node_modules/playwright-core/index.mjs');
const viewport = {width:1000,height:640};
const report = {page:sha(readFileSync(file)), viewport, offline:true, muted:true, loads:[], requests:[], errors:[], images:[]};
const ids = ['02','05','10','24'];
function measure(id,tier) {
  const path = `Art/${tier === 'near' ? 'Shipyard' : 'ShipLOD'}/Web/${id}.glb`;
  const raw = readFileSync(join(root,path));
  const g = JSON.parse(raw.subarray(20,20+raw.readUInt32LE(12)));
  function sum(i) {
    const node=g.nodes[i];
    const local=node.mesh===undefined ? 0 : g.meshes[node.mesh].primitives.reduce((n,p)=>n+g.accessors[p.indices].count/3,0);
    return local+(node.children||[]).reduce((n,c)=>n+sum(c),0);
  }
  const zones=Object.fromEntries(g.scenes[g.scene||0].nodes.map(i=>[g.nodes[i].name,sum(i)]));
  return {id,tier,path,sha256:sha(raw),maps:g.images.length,zones,triangles:Object.values(zones).reduce((a,b)=>a+b,0)};
}
let browser, page;
async function capture(name) {
  const path=join(output,name+'.png');
  await page.screenshot({path,animations:'disabled'});
  report.images.push({name,sha256:sha(readFileSync(path))});
}
async function inspectWire() {
  const pixels=await page.locator('canvas').screenshot();
  const result=await page.evaluate(async encoded=>{
    const image=new Image();
    image.src='data:image/png;base64,'+encoded;
    await image.decode();
    const canvas=document.createElement('canvas');
    canvas.width=image.width;canvas.height=image.height;
    const ctx=canvas.getContext('2d');
    ctx.drawImage(image,0,0);
    const data=ctx.getImageData(0,0,image.width,image.height).data;
    const green=new Uint32Array(256);
    for(let k=0;k<data.length;k+=4) {
      const [r,g,b]=[data[k],data[k+1],data[k+2]];
      if(g>95 && b>95 && g>r*1.2 && b>r*1.1) green[g]++;
    }
    return {visible:green.reduce((n,v)=>n+v,0),peak:Math.max(...green)};
  },pixels.toString('base64'));
  assert.ok(result.visible>500,'no visible wire geometry');
  assert.ok(result.peak/result.visible<.8,'wireframe collapses to a flat silhouette at inspection size');
  report.wire=result;
}
async function loaded(id,tier) {
  const expected=measure(id,tier);
  await page.waitForFunction(key=>document.querySelector('canvas')?.dataset.loaded===key || !!document.querySelector('[role=alert]:not([hidden])'),`${id}-${tier}`);
  assert.equal(await page.locator('[role=alert]:visible').count(),0,await page.locator('[role=alert]').first().textContent());
  const state=await page.locator('canvas').evaluate(c=>({...c.dataset,webgl2:!!c.getContext('webgl2')}));
  assert.equal(state.loaded,`${id}-${tier}`);
  assert.ok(state.webgl2);
  assert.equal(+state.maps,expected.maps);
  assert.equal(+state.triangles,expected.triangles);
  report.loads.push(expected);
}
try {
  browser=await chromium.launch({headless:true, executablePath:process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--mute-audio','--disable-audio-input','--disable-background-networking','--no-proxy-server',
      '--host-resolver-rules=MAP * ~NOTFOUND','--disable-component-update','--enable-webgl']});
  report.browser=browser.version();
  const context=await browser.newContext({offline:true,acceptDownloads:true,serviceWorkers:'block',permissions:[],viewport,deviceScaleFactor:1});
  await context.route('**/*',route=>{
    const target=route.request().url();
    if(target===url || target.startsWith('blob:') || target.startsWith('data:')) return route.continue();
    report.errors.push('Blocked unexpected resource: '+target.slice(0,150));
    return route.abort();
  });
  page=await context.newPage();
  page.setDefaultTimeout(15000);
  page.on('pageerror',err=>report.errors.push(err.message));
  page.on('console',msg=>{if(msg.type()==='error') report.errors.push(msg.text().slice(0,300));});
  page.on('websocket',ws=>report.errors.push('Unexpected socket: '+ws.url()));
  page.on('request',r=>{if(!r.url().startsWith('blob:'))report.requests.push(r.url().slice(0,130));});
  await page.goto(url,{waitUntil:'load',timeout:30000});
  assert.equal(await page.evaluate(()=>navigator.onLine),false);
  const button=(attribute,value)=>page.locator(`button[data-${attribute}="${value}"]`);
  const stats=()=>page.locator('canvas').evaluate(c=>({...c.dataset}));
  const pose=()=>page.locator('#angles').textContent();
  report.groups=[];
  report.downloads=[];
  report.renders=[];
  for (const [i,id] of ids.entries()) {
    if (i) await button('ship',id).click();
    for (const tier of (i%2===0?['near','far']:['far','near'])) {
      await button('tier',tier).click();
      await loaded(id,tier);
      await capture(`${id}-${tier}`);
      // Capture each view while inspecting it, rather than queueing a burst of downloads.
      if(tier==='near') {
        await page.locator('#sources').click();
        await verifyRender(id);
        await page.keyboard.press('Escape');
      } else {
        await verifyDownload('#saveGLB',`Art/ShipLOD/Web/${id}.glb`);
      }
      const {zones,triangles}=measure(id,tier);
      assert.equal(await page.locator('#zones button').count(),8);
      for (const [zone,count] of Object.entries(zones)) {
        const b=button('root',zone);
        assert.equal(+(await b.locator('span').textContent()).replaceAll(',',''),count);
        await b.click();
        assert.equal(await b.getAttribute('aria-pressed'),'true',zone);
        const rendered=+(await stats()).triangles;
        assert.equal(rendered,count,`${id} ${tier} ${zone} actual WebGL draw count`);
        report.groups.push({id,tier,zone,rendered});
        if (tier==='near' && ((id==='02'&&zone==='ForeSail')||(id==='24'&&zone==='Drive'))) await capture(`${id}-${zone}`);
      }
      await button('root','All').click();
      assert.equal(+(await stats()).triangles,triangles);
    }
  }
  await page.locator('#wire').click();
  assert.equal(+(await stats()).lines,measure('24','near').triangles*3);
  assert.equal(+(await stats()).triangles,0);
  await capture('24-wire');
  await page.keyboard.press('w');
  assert.equal(+(await stats()).lines,0);
  await page.locator('#spin').click();
  const before=await pose();
  await page.waitForFunction(p=>document.querySelector('#angles').textContent!==p,before);
  await page.keyboard.press('t');
  assert.equal(await page.locator('#spin').getAttribute('aria-pressed'),'false');
  const bounds=await page.locator('canvas').boundingBox();
  const x=bounds.x+bounds.width/2, y=bounds.y+bounds.height/2;
  const dragBefore=await pose();
  await page.mouse.move(x,y);
  await page.mouse.down();
  await page.mouse.move(x+80,y-25,{steps:4});
  await page.mouse.up();
  assert.notEqual(await pose(),dragBefore);
  const camera=async()=>page.locator('canvas').getAttribute('data-camera');
  const dragAfter=await camera();
  await page.mouse.wheel(0,-210);
  await page.waitForFunction(old=>document.querySelector('canvas').dataset.camera!==old,dragAfter);
  const zoomed=await camera();
  await page.keyboard.press('l');
  await page.waitForSelector('canvas[data-loaded="24-far"]');
  assert.equal(await camera(),zoomed,'tier swap must not move camera');
  await page.mouse.down({button:'right'});
  await page.mouse.move(x-52,y+19,{steps:3});
  await page.mouse.up({button:'right'});
  assert.notEqual(await camera(),zoomed);
  await page.keyboard.press('r');
  await page.waitForSelector('button[data-view="Quarter"][aria-pressed=true]');
  await page.keyboard.press('1');
  await page.waitForSelector('canvas[data-loaded="02-far"]');
  await page.mouse.dblclick(x,y+bounds.height*.16);
  assert.notEqual(await button('root','All').getAttribute('aria-pressed'),'true','double-click part isolation');
  await page.keyboard.press('Escape');
  assert.equal(await button('root','All').getAttribute('aria-pressed'),'true');
  report.inputs=['turntable','wireframe','drag','wheel','pan','stable tier swap','reset','keyboard switch','double-click pick','escape'];
  async function verifyRender(id) {
    const [download]=await Promise.all([page.waitForEvent('download'),page.locator('#sourcePNG').click()]);
    const png=readFileSync(await download.path());
    assert.equal(png.subarray(1,4).toString(),'PNG');
    const summary=await page.evaluate(async encoded=>{
      const image=new Image();
      image.src='data:image/png;base64,'+encoded;
      await image.decode();
      const canvas=document.createElement('canvas');
      canvas.width=image.width;canvas.height=image.height;
      const ctx=canvas.getContext('2d');
      ctx.drawImage(image,0,0);
      const rgba=ctx.getImageData(0,0,image.width,image.height).data;
      let opaque=0,empty=0,clipped=0;
      for(let y=0;y<image.height;y++) for(let x=0;x<image.width;x++) {
        const a=rgba[4*(y*image.width+x)+3];
        if(a===0)empty++;
        if(a>200)opaque++;
        if(a>0&&(x===0||y===0||x===image.width-1||y===image.height-1))clipped++;
      }
      return {opaque,empty,clipped,width:image.width,height:image.height};
    },png.toString('base64'));
    assert.ok(summary.opaque>1000 && summary.empty>1000,`${id} must have visible geometry and clear background`);
    assert.equal(summary.clipped,0,`${id} quarter view clipped`);
    const name=`${id}-render.png`;
    writeFileSync(join(output,name),png);
    report.renders.push({id,name,sha256:sha(png),...summary});
    await download.delete();
  }
  async function verifyDownload(selector,name) {
    const [download]=await Promise.all([page.waitForEvent('download'),page.locator(selector).click()]);
    const digest=sha(readFileSync(await download.path()));
    assert.equal(digest,sha(readFileSync(join(root,name))),name);
    report.downloads.push({name,filename:download.suggestedFilename(),sha256:digest});
    await download.delete();
  }
  await page.keyboard.press('c');
  assert.equal(await page.locator('#reference').isVisible(),true,'comparison is available');
  await page.keyboard.press('l');
  await page.waitForSelector('canvas[data-loaded="02-near"]');
  const approved=JSON.parse(readFileSync(join(root,'Art/Locked/approved.json')));
  report.comparisons=[];
  for (const id of ids) {
    await button('ship',id).click();
    await page.waitForSelector(`canvas[data-loaded="${id}-near"]`);
    const names=id==='24'?['Concept','Broadside','Bow','Stern','Overhead']:['Concept','profile','front','stern','top'];
    for (const [i,view] of ['Quarter','Profile','Bow','Stern','Overhead'].entries()) {
      const art='Art/Locked/'+Object.keys(approved[id].files).find(p=>p.endsWith('/'+names[i]+'.jpg'));
      await button('view',view).click();
      await page.waitForFunction(path=>{
        const img=document.getElementById('study');
        return img.complete&&img.naturalWidth===2048&&img.naturalHeight===2048&&img.dataset.source===path;
      },art);
      assert.equal(await page.locator('#lock').textContent(),approved[id].source);
      const cameraPose=await camera();
      report.comparisons.push({id,view,art,camera:cameraPose});
      if (view==='Profile' || (id==='24'&&view==='Stern')) await capture(`${id}-compare-${view.toLowerCase()}`);
    }
    await page.locator('#magnify').click();
    assert.equal(await page.locator('#lightbox').isVisible(),true);
    await page.keyboard.press('Escape');
    await page.locator('#sources').click();
    assert.equal(await page.locator('#sourcePane').isVisible(),true);
    await verifyDownload('#sourceBlend',`Art/Shipyard/Source/${id}.blend`);
    await verifyDownload('#sourceModel',`Art/Shipyard/Web/${id}.glb`);
    await verifyDownload('#sourceArt',report.comparisons.at(-1).art);
    if (id==='24') {
      await capture('sources');
      await verifyDownload('#zip','Art/Drydock/Drydock-source.zip');
    }
    await page.keyboard.press('Escape');
  }
  await page.locator('#credits').click();
  await page.locator('details summary').click();
  const credits=await page.locator('pre').innerText();
  assert.ok(credits.includes('three.js authors')&&credits.includes('Evan Wallace'));
  await page.keyboard.press('Escape');
  await page.locator('#help').click();
  assert.equal(await page.locator('#keyPane').isVisible(),true);
  await page.keyboard.press('Escape');
  await page.keyboard.press('c');
  await page.keyboard.press('r');
  assert.equal(new Set(report.renders.map(r=>r.sha256)).size,ids.length);
  await page.evaluate(()=>{
    for(const id of ['10','02','05','24']) document.querySelector(`button[data-ship="${id}"]`).click();
  });
  await page.waitForSelector('canvas[data-loaded="24-near"]');
  assert.equal(+(await stats()).triangles,measure('24','near').triangles);
  report.inputs.push('compare','preset views','reference enlargement','credits','shortcuts','last selection wins');
  await page.keyboard.press('w');
  await inspectWire();
  await button('tier','far').click();
  await page.waitForSelector('canvas[data-loaded="24-far"]');
  await button('root','Drive').click();
  const drive=await camera();
  await page.keyboard.press('l');
  await page.waitForSelector('canvas[data-loaded="24-near"]');
  assert.equal(+(await stats()).lines,3*measure('24','near').zones.Drive);
  assert.equal(await camera(),drive,'tier swap moved the isolated wireframe');
  await capture('24-Drive-wire');
  await page.keyboard.press('w');
  await page.keyboard.press('r');
  await page.setViewportSize({width:900,height:600});
  await page.keyboard.press('c');
  await button('view','Profile').click();
  await page.locator('#study').evaluate(image=>image.decode());
  await capture('compact');
  const overflow=await page.evaluate(()=>[document.documentElement,...document.querySelectorAll('main,aside,header,#work,#display')]
    .filter(e=>e.scrollWidth>e.clientWidth+1||e.scrollHeight>e.clientHeight+1).map(e=>e.id||e.tagName));
  assert.deepEqual(overflow,[],'Compact desktop controls clipped');
  assert.deepEqual(report.requests,[url]);
  assert.deepEqual(report.errors,[]);
  report.pass=true;
  rmSync(join(output,'failure.png'),{force:true});
  console.log('PASS: offline WebGL;',report.loads.length,'loads,',report.groups.length,'isolations,',report.comparisons.length,'studies,',report.downloads.length,'verified originals,',report.renders.length,'PNG renders,',report.images.length,'screenshots.');
} catch(err) {
  report.pass=false;
  if(page && !page.isClosed()) await capture('failure').catch(()=>{});
  console.error(report.errors);
  throw err;
} finally {
  if(browser) await browser.close();
  rmSync(scratch,{recursive:true,force:true,maxRetries:3});
  writeFileSync(join(output,'loads.json'),JSON.stringify(report,null,2)+'\n');
}
