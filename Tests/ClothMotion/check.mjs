// Run from the repository root: node Tests/ClothMotion/check.mjs
// One offline Chromium tab, no server, client, save or on-disk bundle.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
import {MeshBasicMaterial} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';

const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/ClothMotion');
const label=process.argv.includes('--before')?'before':'after';
mkdirSync(out,{recursive:true});
process.env.TMP=process.env.TEMP=process.env.TMPDIR=out;
const hash=file=>createHash('sha256').update(readFileSync(join(root,'Playtest/src',file))).digest('hex');
const result={motion:hash('motion.js'),optics:hash('optics.js'),wind:hash('canvas-wind.js'),errors:[]};
const loader=new GLTFLoader().register(()=>({name:'GeometryOnly',loadMaterial:async()=>new MeshBasicMaterial()}));
async function panels(code){
 const bytes=readFileSync(join(root,`Art/Shipyard/Web/${code}.glb`));
 const {scene}=await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'');
 const rows=[];
 scene.traverse(o=>{
  if(!o.isMesh||!o.name.startsWith('Curtain_'))return;
  o.geometry.deleteAttribute('tangent');
  rows.push({name:o.name,bank:o.parent.name,geometry:o.geometry.toJSON()});
 });
 return rows;
}
const src=await build({absWorkingDir:root,entryPoints:['Tests/ClothMotion/probe.js'],nodePaths:[join(root,'Playtest/node_modules')],
 bundle:true,write:false,platform:'browser',target:'chrome110'});
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND']});
try{
 const page=await browser.newPage({offline:true,serviceWorkers:'block',viewport:{width:320,height:180}});
 page.on('request',r=>result.errors.push(`Unexpected request: ${r.url()}`));
 page.on('pageerror',e=>result.errors.push(e.message));
 page.on('console',m=>{if(m.type()==='error')result.errors.push(m.text().slice(0,1024));});
 await page.addScriptTag({content:src.outputFiles[0].text});
 const {image,...tests}=await page.evaluate(()=>window.synthetic());
 Object.assign(result,tests,{fleet:[]});
 writeFileSync(join(out,label+'.png'),Buffer.from(image.split(',')[1],'base64'));
 for(const code of ['02','05','10','24']){
  const data={design:+code,rows:await panels(code)};
  const {report,benchmark}=await page.evaluate(data=>window.fleet(data),data);
  assert.equal(report.length,data.rows.length,`Missing ${code} curtains`);
  result.fleet.push(...report);
  if(benchmark){
   const positionBytes=data.rows.reduce((sum,row)=>sum+row.geometry.data.attributes.position.array.length*4,0);
   result.rig={code,meshes:data.rows.length,positionBytes};result.benchmark=benchmark;
  }
 }
 result.lifecycle=await page.evaluate(()=>window.lifecycle());
 result.finish=await page.evaluate(()=>window.finish());
}finally{await browser.close();}
const all=result.fleet.flatMap(row=>row.samples);
result.summary={panels:result.fleet.length,samples:all.length,active:all.filter(s=>s.active===1).length,
 maxFlowErrorPx:Math.max(...all.map(s=>s.errorPx)),maxPriorDepthError:Math.max(...all.map(s=>s.errorZ))};
writeFileSync(join(out,label+'.json'),JSON.stringify(result,null,2)+'\n');
console.log(result.gpu,result.cases,result.summary,result.finish,result.errors);
assert.deepEqual(result.errors,[]);assert.equal(result.finish.gl,0);
assert.equal(result.fleet.length,20);assert.equal(all.length,40);
for(const test of result.cases){
 assert.ok(test.errorPx<.025,`${test.name} curtain flow error ${test.errorPx} px`);
 assert.ok(test.actual.every(f=>f.active===1&&f.z===8),`${test.name} missing history`);
 assert.ok(test.meanTemporalError<.001,`${test.name} diverged from equivalent rigid TAA`);
}
assert.equal(result.summary.active,all.length);assert.ok(result.summary.maxFlowErrorPx<.035);assert.ok(result.summary.maxPriorDepthError<.008);
const {samples,active,released,keys,lean,leftover,limits,unreleased}=result.lifecycle;
const moving={changed:3,rigid:2,again:-4,resume:-1,uncut:2,seen:1,next:-3,swapTick:2,nearTick:2,resized:-1};
for(const [name,s] of Object.entries(samples)){
 assert.equal(s.active,name in moving?1:0,name);
 assert.ok(Math.abs(s.dx-(moving[name]??0))<.025&&Math.abs(s.dy)<.025,`${name}: ${s.dx},${s.dy}`);
}
assert.deepEqual(keys.sort(),['normal','position','uv']);assert.equal(active,1);assert.equal(released,0);
assert.ok(lean);assert.equal(leftover,0);assert.equal(unreleased,0);assert.equal(result.finish.geometries,1);
for(const {count,extra,bytes,retained} of limits){
 assert.equal(extra,Math.min(96,Math.floor(2*1024*1024/(12*count))));assert.ok(bytes<=2*1024*1024);assert.equal(retained,0);
}
for(const [name,profile] of Object.entries(result.benchmark)){
 assert.equal(profile.callsPerFrame,['far','held'].includes(name)?0:result.rig.meshes,name);
 assert.equal(profile.bytesPerFrame,['gust','tracking'].includes(name)?result.rig.positionBytes:0,name);
}
console.log('PASS static, moving, tracking, cancelling, TAA, all four CanvasWind rigs, lifecycle, limits and idle cost');
