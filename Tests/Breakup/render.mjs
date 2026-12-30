// Default: stage bytes only. --current: today's client in memory, identical stage art and tape.
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {gunzipSync} from 'node:zlib';
import {chromium,root,routeLocal,sha} from '../FleetPerf/site.mjs';
import {dir,managed,tape,source,verifyAssets} from './input.mjs';
import {install} from './witness.mjs';

const smoke=process.argv.includes('--smoke');
const png=join(dir,smoke?'preview':'frames'),site=await source(true);
assert.equal(sha(readFileSync(join(root,managed.stage,'SolarCutthroats.dll'))),managed.dll);
const files=JSON.parse(readFileSync(join(root,managed.stage,'flight-build.json')));
const rows=gunzipSync(tape).toString().trim().split('\n').map(JSON.parse);
assert.equal(rows.length,managed.rows);
mkdirSync(png,{recursive:true});
process.env.TMP=process.env.TEMP=process.env.TMPDIR=dir;
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
 args:['--enable-webgl','--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-background-networking','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND']});
const errors=[],samples=[],images={};
const plans=[['hit','home'],['air','home'],['coast','home'],['hit','eye'],['air','eye'],['coast','eye'],['hit','tracked'],['air','tracked'],['hit','away'],['air','away'],['late','home']];
try {
 const ctx=await browser.newContext({viewport:{width:960,height:540},offline:true,serviceWorkers:'block'});
 const served=await routeLocal(ctx,site,null,null,errors);
 await ctx.addInitScript(install);
 const page=await ctx.newPage();
 page.on('pageerror',e=>{errors.push(e.message);console.error(e.message);});
 page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text());}});
 page.on('websocket',w=>errors.push('Unexpected socket '+w.url()));
 await page.goto('https://fleet.invalid/');
 for(const [name,view] of plans) {
   const key=view==='tracked'?'eye':view;
   const run=rows.filter(r=>r.name===name).map(r=>({tag:r.tag,id:r.subject,packet:r[key]}));
   const meta=await page.evaluate(()=>window.enter());
   assert.match(meta.driver,/SwiftShader/i);assert.equal(meta.lods,4);
   const selected=run.filter(({tag})=>{
     if(smoke)return ['torn','disabled','tool','boarded','approach15','approach18','lost','age3','age30'].includes(tag);
     if(view==='tracked'||view==='away')return ['tool','boarded','approach12','approach15','approach18','approach21','lost','age1','age2','age3','age6','age9','age12'].includes(tag);
     if(name==='air'&&['torn','drive','disabled'].includes(tag))return false; // cold start after long undisturbed drain
     if(name==='coast')return tag!=='returned'&&(!tag.startsWith('age')||+tag.slice(3)<=45);
     return true;
   });
   for(let i=0;i<selected.length;i++) {
     const row=selected[i];
     const result=await page.evaluate(data=>window.record(data),{name,view,...row,first:i===0});
     const {pictures,...sample}=result;
     samples.push(sample);
     for(const [suffix,data] of Object.entries(pictures)) {
       const file=`${name}-${view}-${row.tag}${suffix}.png`;
       const bytes=Buffer.from(data.split(',')[1],'base64');images[file]=sha(bytes);writeFileSync(join(png,file),bytes);
     }
     if(errors.length)throw Error(errors.join('\n'));
     if(row.tag==='age153'&&view==='home'&&name!=='late'){
       await page.locator('#loss button').click({timeout:4000});
       assert.equal(await page.evaluate(()=>window.relaunches),1);
     }
   }
   const track=samples.filter(s=>s.name===name&&s.view===view);
   const loss=track.find(s=>s.tag==='lost');
   console.log(name,view,track.length,'frames,',track.filter(s=>s.far).length,'far; lost:',loss.frame,'fragments',loss.fragmentIndices,'tracking',loss.tracking,'cut pixels',loss.cutControl?.count);
   await page.evaluate(()=>window.leave());
   if(smoke&&view==='eye')break;
   verifyAssets(served,files);
   writeFileSync(join(dir,smoke?'smoke.json':'samples.json'),JSON.stringify({managed,client:sha(site.original),driver:meta.driver,browser:browser.version(),assets:served,images,errors,samples},null,1));
 }
 console.log(samples.length,'frames',Object.keys(images).length,'images, errors:',errors);
} finally {await browser.close();}
