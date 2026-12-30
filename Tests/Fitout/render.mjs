// Exercise Flight's production loader, walk cameras, lighting, temporal resolve and HUD markers.
// Everything in the page comes from disk. No host, game build, save or HTTP server is required.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {writeFileSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const before=process.argv.includes('--before');
const output=join(root,'Evidence/Fitout',before?'Before':'');
const names=process.argv.slice(2).filter(a=>!a.startsWith('--'));
const frames=execFileSync('dotnet',['Tests/Fitout/bin/Release/net8.0/FitoutChecks.dll','--frames'],{cwd:root,encoding:'utf8'})
 .trim().split(/\r?\n/).map(line=>JSON.parse(line)).filter(row=>!names.length||names.includes(row.name));
assert(frames.length>0 && (!names.length||names.length===frames.length));
const src=await build({absWorkingDir:root,stdin:{resolveDir:join(root,'Playtest'),contents:`
 import {Ocean} from './src/stage.js';
 const game=window.game=new Ocean(document.querySelector('#game'),document.querySelector('#scope'),2);
 window.ready=game.prepare(()=>{});`},bundle:true,write:false,platform:'browser',target:'chrome110'});
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking']});
try {
 const page=await browser.newPage({viewport:{width:1920,height:1080},serviceWorkers:'block'});
 const errors=[];
 page.on('pageerror',e=>errors.push(e.message));
 page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,1000));});
 await page.route('**/*',route=>{
  const u=new URL(route.request().url());
  if(u.origin!=='http://fitout.test')return route.abort();
  if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><style>canvas{position:absolute;inset:0}</style><canvas id="game"></canvas><canvas id="scope"></canvas>'});
  if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
  const resource=u.pathname.match(/^\/(hull|surface)\/(\w+\.(?:png|hdr|json|glb))$/);
  if(!resource)return route.abort();
  const [,kind,file]=resource;
  const folder=kind==='surface'?join(root,'Unity/Assets/Resources/Surface'):file.endsWith('.json')?(before?output:join(output,'Export')):
   join(root,/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web');
  return route.fulfill({path:join(folder,file)});
 });
 await page.goto('http://fitout.test/');
 await page.addScriptTag({content:src.outputFiles[0].text});
 await page.evaluate(()=>window.ready);
 const fitout=await page.evaluate(()=>{
  const totals={};
  for(const [name,group] of Object.entries({cabin:game.cabin,deck:game.weather,robot:game.fx.robot})){
   const meshes=group.children.filter(o=>o.isMesh);
   const tris=meshes.reduce((n,m)=>n+m.geometry.index.count/3,0);
   const parts=game.yard[name];
   const keys=parts.map(o=>[o.surface,o.hex,o.glow].join('/'));
   totals[name]={parts:parts.length,materials:new Set(keys).size,runs:keys.filter((k,i)=>keys[i-1]!==k).length,
     meshes:meshes.length,triangles:tris,maxVertices:Math.max(...meshes.map(m=>m.geometry.attributes.position.count)),
     expected:parts.reduce((n,p)=>n+(p.pipe?64:12),0)};
  }
  return totals;
 });
 for(const data of Object.values(fitout)){
  assert.equal(data.meshes,data.materials);assert.equal(data.triangles,data.expected);
  if(!before)assert.equal(data.runs,data.materials);
 }
 console.log(fitout);
 const views={};
 mkdirSync(output,{recursive:true});
 for(const packet of frames){
  const result=await page.evaluate(p=>{
   const g=window.game;g.reset();const h=p.world.people.find(person=>person.id===p.id);
   const ship=p.world.ships.find(s=>s.id===h.ship);g.snapshot(p,ship,h);
   for(let i=0;i<8;i++)g.draw(1/60,false,{x:0,y:0});
   const {calls,triangles}=g.r.info.render;
   // Read the resolved framebuffer at projected coordinates, not fixed screenshot pixels.
   const gl=g.r.getContext(),rgb=new Uint8Array(4);
   function sample(tag,filter=()=>true){
    const below=g.cabin.visible,group=below?g.cabin:g.weather,parts=below?g.yard.cabin:g.yard.deck;
    const samples=[];
    for(const part of parts.filter(o=>o.tag===tag && filter(o))){
     const point=g.camera.position.clone().set(-part.x,part.y+part.h/2,part.z);
     const pixel=group.localToWorld(point).project(g.camera);
     if(Math.abs(pixel.x)>.94 || Math.abs(pixel.y)>.9 || Math.abs(pixel.z)>1)continue;
     gl.readPixels(Math.floor((1+pixel.x)*gl.drawingBufferWidth/2),Math.floor((1+pixel.y)*gl.drawingBufferHeight/2),1,1,gl.RGBA,gl.UNSIGNED_BYTE,rgb);
     samples.push(Array.from(rgb.slice(0,3)));
    }
    return samples;
   }
   const rose=sample('rose spoke').map(([r,g,b])=>r-b).sort((a,b)=>a-b);
   const medianGold=rose.length ? rose[Math.floor(rose.length/2)] : null;
   const aft=sample('station id',o=>o.z< -8).filter(([r,g,b])=>r>205 && r-b>55).length;
   const bars=sample('battery stripes');
   const red=bars.filter(([r,g,b])=>r-g>55 && r>b).length,green=bars.filter(([r,g,b])=>g-r>55 && g>b).length;
   return {hull:ship.design,x:h.x,z:h.z,room:p.ui.roomName,prompt:p.ui.useLabel,activity:p.ui.activity,level:g.post.level,
    calls,triangles,people:g.people.size,scars:g.fx.scars.size,medianGold,red,green,aft,gl:gl.getError()};
  },packet);
  assert.equal(result.gl,0);assert.equal(result.level,2);assert(result.people>0);
  if(['Repair','Pressure'].includes(packet.name))assert(result.scars===2 && result.activity);
  const image=await page.screenshot({path:join(output,packet.name+'.png')});assert(image.length>100000);
  views[packet.name]=result;console.log(packet.name,JSON.stringify(result));
  if(!before && packet.name==='Rigging')assert(result.medianGold>=72,'compass inlay disappears into the iris');
  if(!before && packet.name==='Below')assert(result.red>0 && result.green>0,'numbered pads lost their side colours');
  if(!before && packet.name==='Aft')assert.equal(result.aft,2,'the wheel occludes the stern watch ID');
 }
 assert.deepEqual(errors,[]);
 if(!names.length)writeFileSync(join(output,'measurements.json'),JSON.stringify({fitout,views},null,2)+'\n');
} finally {await browser.close();}
