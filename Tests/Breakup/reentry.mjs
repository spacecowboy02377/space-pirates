// Independent cold viewer: no retained section state or previous live velocity at first draw.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {gunzipSync} from 'node:zlib';
import {chromium,root,routeLocal,sha} from '../FleetPerf/site.mjs';
import {dir,source,tape,drift,verifyAssets} from './input.mjs';
import {install} from './witness.mjs';
const {samples,managed,client}=JSON.parse(readFileSync(join(dir,'samples.json'))),site=await source();
assert.equal(sha(site.original),client??managed.js);
const rows=gunzipSync(tape).toString().trim().split('\n').map(JSON.parse);
process.env.TMP=process.env.TEMP=process.env.TMPDIR=dir;
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
 args:['--enable-webgl','--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-background-networking','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND']});
const errors=[],records=[];
try {
 const ctx=await browser.newContext({viewport:{width:960,height:540},offline:true,serviceWorkers:'block'});
 const files=await routeLocal(ctx,site,null,null,errors);await ctx.addInitScript(install);
 const page=await ctx.newPage();page.on('pageerror',e=>errors.push(e.message));page.on('websocket',()=>errors.push('socket'));
 page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});await page.goto('https://fleet.invalid/');
 for(const name of ['hit','air']){
  const meta=await page.evaluate(()=>window.enter());assert.match(meta.driver,/SwiftShader/);
  for(const tag of ['age153','returned','fresh','fresh-hit','again','again3']){
   const {eye:packet,subject:id}=rows.find(r=>r.name===name&&r.tag===tag);
   const {pictures,...s}=await page.evaluate(data=>window.record(data),{name,view:'eye',tag,id,packet,first:tag==='age153'});
   records.push(s);
   if(tag==='age153'){
    const prior=samples.find(r=>r.name===name&&r.tag===tag&&r.view==='eye');
    assert.equal(s.fragmentIndices+s.sparkCount+s.scarDraws+s.jets.length,0);assert.ok(s.screen[2]);
    const delta=drift(samples.filter(r=>r.name===name&&r.view==='eye'));
    const residual=Math.max(...s.sections.map((p,i)=>Math.hypot(...p.vertex.map((x,j)=>x+delta[j]-prior.sections[i].vertex[j]))));
    console.log(name,'5.1 s cold viewer vs continuous, drift removed (m):',residual,'fragment indices',s.fragmentIndices);assert.ok(residual<.01);
    assert.equal(s.cut[3],0,'cold viewer invented a tear');
   }
   if(tag==='returned'){assert.equal(s.oldDraws,0);assert.equal(s.oldAttached,false);assert.deepEqual(s.hulls,[s.id]);}
   if(tag==='again'||tag==='again3'){assert.deepEqual(s.fragmentIds,[s.id]);assert.ok(s.fragmentIndices>0);}
  }
  await page.evaluate(()=>window.leave());
 }
 assert.deepEqual(errors,[]);
 const manifest=JSON.parse(readFileSync(join(root,managed.stage,'flight-build.json')));
 verifyAssets(files,manifest);
 writeFileSync(join(dir,'reentry.json'),JSON.stringify({managed,client,records,errors},null,1));
} finally {await browser.close();}
