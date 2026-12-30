// One offline Chromium, one 960x540 framebuffer. No site, server, ship assets,
// existing game build, saves or externally generated images are read.
import assert from 'node:assert/strict';
import {mkdirSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
import {buildSync} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {capture,fixtures} from '../../Tests/StationArt/check.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/StationArt');
const {outputFiles}=buildSync({absWorkingDir:root,entryPoints:['Tools/StationArt/scene.mjs'],bundle:true,write:false,target:'chrome110',platform:'browser'});
const cases=fixtures.filter(f=>/^(?:up|down|gun\d|watch\d|approachDeck|approachCabin)$/.test(f.name));
assert.equal(cases.length,16);
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--disable-background-networking','--mute-audio','--enable-webgl','--ignore-gpu-blocklist','--disable-extensions']});
try{
 const errors=[];
 const page=await browser.newPage({offline:true,serviceWorkers:'block',viewport:{width:960,height:540}});
 page.on('request',r=>errors.push(`Unexpected request: ${r.url()}`));
 page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 await page.setContent('<!doctype html><canvas width="960" height="540"></canvas>');
 await page.addScriptTag({content:outputFiles[0].text});
 const repair=fixtures.find(f=>f.name==='wound beats battery');
 assert.equal(repair.show,0);
 const {report,images}=await page.evaluate(data=>window.prove(data),{capture,cases,repair});
 assert.deepEqual(errors,[]);assert.equal(report.glError,0);assert.equal(report.views.length,32);
 assert.deepEqual(report.flightMotion,{cabin:[0,0,1,0,0],deck:[0,0,1,0,0]},'Motion.draw: cut, stationary, moving, held and reset');
 assert.ok(images['Station-pair']?.startsWith('data:image/png;base64,'),'missing unscaled paired frame crops');
 mkdirSync(out,{recursive:true});
 for(const [name,png] of Object.entries(images))writeFileSync(join(out,name+'.png'),Buffer.from(png.split(',')[1],'base64'));
 writeFileSync(join(out,'metrics.json'),JSON.stringify(report,null,2)+'\n');
 for(const v of report.views){
  const tag=`${v.client} ${v.name}`;
  assert.equal(v.calls,1,tag+' extra draws');assert.ok(v.triangles>0&&v.triangles<=420,tag+' triangles');
  assert.ok(v.changed>400,tag+' no marks visible');
  if(v.approach)continue;
  assert.ok(v.width>=33&&v.height>=24,tag+' small plate');
  assert.ok(v.gold>=200,tag+' obscured icon');assert.ok(v.focus>=110,tag+' obscured focus');
  assert.equal(v.focusSpill,0,tag+' focus changed pixels outside the correct walk-up pad');
  if(v.name==='up')assert.ok(v.aisleGap>=.9,tag+' ladder sign crowds the third battery pair');
  if(v.blocked!==null)assert.equal(v.blocked,0,tag+' leaks through blocker');
 }
 assert.equal(report.views.filter(v=>v.blocked===0).length,8,'both projections: battery, wheel, up and down');
 assert.deepEqual(report.hidden,{Flight:{calls:0,changed:0},'Unity-data':{calls:0,changed:0}},'repair priority must completely hide station guidance');
 assert.deepEqual(report.memory.after,report.memory.before,'retained GPU resources');
 for(const client of ['Flight','Unity-data']){
  const views=report.views.filter(v=>v.client===client&&!v.approach);
  const min=key=>Math.min(...views.map(v=>v[key]));
  console.log(`${client}: ${views.length} in-reach views, plate ≥${min('width')}×${min('height')}px, ≥${min('gold')} gold, ≥${min('focus')} teal pixels.`);
 }
 console.log('8 opaque depth witnesses; no WebGL resource growth.',report.memory,'\n'+out);
}finally{await browser.close();}
