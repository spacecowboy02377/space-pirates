// Invoked by Tests/Manometer/check.py inside Evidence/Manometer/probe-*.
// Test-only stage hooks are applied by esbuild in memory, never to the shared client.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join,resolve} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/Manometer');
assert.equal(resolve('..'),out,'run python -B Tests/Manometer/check.py --render');
const frames=readFileSync('frames.jsonl','utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
const parts=JSON.parse(readFileSync('parts.json','utf8'));
const stage=readFileSync(join(root,'Playtest/src/stage.js'),'utf8');
let code=stage;
function inject(line,addition){
 assert.equal(code.split(line).length,2,`review stage adapter: ${line}`);code=code.replace(line,line+addition);
}
if(!stage.includes('new Manometer(')){
 code="import {Manometer} from './manometer.js';\n"+code;
 inject('this.cabin=this.yard.interior();','this.manometer=new Manometer(this.cabin);');
 inject('this.fencing.reset();','this.manometer?.reset();');
 inject('const s=this.s=w.ships.find(x=>x.id===h.aboard)||home;','this.manometer.draw(s,h);');
}
if(!stage.includes('new Stations(')){
 code="import {Stations} from './stations.js';\n"+code;
 inject("this.weather=this.yard.interior('deck');",'this.stations=new Stations(this.cabin,this.weather);');
 inject('this.fencing.reset();','this.stations?.reset();');
 inject('const s=this.s=w.ships.find(x=>x.id===h.aboard)||home;','this.stations.draw(w,s,h,packet.ui);');
}
const {outputFiles}=await build({absWorkingDir:root,entryPoints:['Tools/Manometer/view.mjs'],bundle:true,write:false,target:'chrome110',platform:'browser',
 plugins:[{name:'isolated-stage',setup(b){b.onLoad({filter:/[\\/]src[\\/]stage\.js$/},()=>({contents:code,loader:'js'}));}}]});
const files=new Map();
for(const name of ['style.css','index.html'])files.set(name,'Playtest/src/'+name);
files.set('mark.svg','Art/Insignia/framed.svg');files.set('cards/02.jpg','Unity/Assets/Resources/Cards/02.jpg');
for(const id of ['02','05','10','24']){
 files.set(`hull/${id}.glb`,`Art/Shipyard/Web/${id}.glb`);files.set(`hull/lod/${id}.glb`,`Art/ShipLOD/Web/${id}.glb`);
}
for(const name of ['Officer','Crew','Captain','Market','Port'])files.set(`hull/${name}.glb`,`Art/Harbor/Web/${name}.glb`);
for(const name of ['cabin','robot','deck'])files.set(`hull/${name}.json`,`Art/Fitout/${name}.json`);
for(const name of ['Sky.hdr','Earth.png','Clouds.png','Moon.png','Night.png',...['metal','gold','rock','wood','glass','cloth'].flatMap(s=>[s+'.png',s+'_M.png',s+'_N.png'])])files.set('surface/'+name,'Unity/Assets/Resources/Surface/'+name);
for(const [face,weight] of [['cinzel',600],['barlow-condensed',600],['ibm-plex-mono',400]])files.set(`fonts/${face}.woff2`,`Playtest/node_modules/@fontsource/${face}/files/${face}-latin-${weight}-normal.woff2`);
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--disable-background-networking','--disable-sync','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND','--disable-component-update','--mute-audio','--disable-audio-input',
 '--enable-webgl','--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist','--disable-gpu-shader-disk-cache']});
const errors=[];
try{
 const page=await browser.newPage({offline:true,serviceWorkers:'block',permissions:[],deviceScaleFactor:1,viewport:{width:1280,height:720}});
 page.on('pageerror',e=>errors.push(String(e)));page.on('websocket',()=>errors.push('unexpected socket'));
 page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,512));});
 await page.route('**/*',async r=>{
  const u=new URL(r.request().url()),key=u.pathname.slice(1)||'index.html';
  if(u.origin==='https://manometer.invalid'){
   if(key==='flight.js')return r.fulfill({contentType:'application/javascript',body:outputFiles[0].text});
   if(files.has(key))return r.fulfill({path:join(root,files.get(key))});
  }
  errors.push(u.href);return r.abort();
 });
 await page.goto('https://manometer.invalid/');assert.deepEqual(errors,[]);
 const environment=await page.evaluate(parts=>window.prepare(parts),parts);
 assert.match(environment.backend,/SwiftShader/i);console.log(environment);
 const report={environment,views:[],staged:!stage.includes('new Manometer(')};
 const plans=[['full',0],['falling',0],['low-2',0],['sealed',0],['clear',0],['rising',0],['recovered',0],['low-5',0],['low-10',0],['low-24',0],['aboard',0],['low-2',1],['low-10',0,800,520]];
 for(const [name,quality,width=1280,height=720] of plans){
  const packet=frames.find(f=>f.name===name);assert.ok(packet,name);
  await page.setViewportSize({width,height});const id=name+(quality?'-high':'')+(width===800?'-compact':'');
  const result=await page.evaluate(o=>window.capture(o),{packet,quality});
  const {images,...view}=result;report.views.push({id,...view});
  for(const [client,png] of Object.entries(images))writeFileSync(join(out,`${id}-${client}.png`),Buffer.from(png.split(',')[1],'base64'));
  if(id==='low-2'||id==='low-10-compact')await page.screenshot({path:join(out,id+'-HUD.png')});
  for(const v of [view.Flight,view.UnityData]){assert.deepEqual(v.covered,[]);assert.equal(v.labels,false);}
  console.log(`${id}: ${view.kpa.toFixed(2)} kPa; face ${view.Flight.width.toFixed(1)} / ${view.UnityData.width.toFixed(1)} px`);
  assert.equal(view.gl,0);assert.equal(view.quality,quality);assert.ok(view.crews>0);
  assert.deepEqual(errors,[]);
  if(id==='full'){
   report.motion=[];
   const sequence=readFileSync('motion.jsonl','utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
   for(const [i,s] of [packet,...sequence].entries()){
    const {png,...sample}=await page.evaluate(p=>window.sample(p),s);
    writeFileSync(`walk-${i}.png`,Buffer.from(png.split(',')[1],'base64'));report.motion.push(sample);
   }
   console.log(`Walk-camera replay: ${report.motion.length} simulation snapshots.`);
  }
 }
 report.release=await page.evaluate(()=>window.release());
 writeFileSync(join(out,'views.json'),JSON.stringify(report,null,2)+'\n');
 assert.deepEqual(errors,[]);console.log('release',report.release);
}finally{await browser.close();if(errors.length)console.error(errors);}
