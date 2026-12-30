// Paired depth-tested gunner frames and same-projection seat switches, on a single draw state.
import assert from 'node:assert/strict';

import {createHash} from 'node:crypto';
import {mkdirSync, readFileSync, writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const out=process.argv[2];mkdirSync(out);
const tape=readFileSync(process.argv[3]);
const views=tape.toString().trim().split(/\r?\n/).map(s=>JSON.parse(s));
const hash=bytes=>createHash('sha256').update(bytes).digest('hex');
const prior=readFileSync(join(root,'Evidence/Release041/Source/Build 04.1/Playtest/src/berth.js'));
assert.equal(hash(prior),'986b0c3a3399d045203793b9e9363da93ea0b14be02edfd017a1944887cbfa48');
const setup=`import {Ocean} from './src/stage.js';
import {Berth} from 'previous-berth';
let seed=153;
Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
Object.defineProperty(performance,'now',{value:()=>0});
const ocean=window.ocean=new Ocean(document.getElementById('sky'),document.getElementById('scope'),0);
window.previous=Berth;window.ready=ocean.prepare(()=>{}).then(()=>({lod:ocean.yard.lods.size,gl:ocean.r.getContext().getParameter(7938)}));`;
const bundle=await build({absWorkingDir:root,stdin:{contents:setup,resolveDir:join(root,'Playtest')},
 plugins:[{name:'previous',setup(b){b.onLoad({filter:/previous-berth$/,namespace:'check'},()=>({contents:prior,resolveDir:join(root,'Playtest')}));
 b.onResolve({filter:/^previous-berth$/},()=>({path:'previous-berth',namespace:'check'}));}}],
 bundle:true,write:false,platform:'browser',target:'chrome110',format:'esm'});
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 headless:true,args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking','--disable-component-update',
 '--host-resolver-rules=MAP * ~NOTFOUND']});
const errors=[],frames=[];
try{
 const page=await browser.newPage({viewport:{width:1280,height:720},offline:true,serviceWorkers:'block'});
 page.on('pageerror',e=>{errors.push(e.message);console.error(e.message);});
 page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text());}});
 await page.route('**/*',route=>{
  const u=new URL(route.request().url());
  if(u.hostname!=='impact.invalid')return route.abort();
  if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope" hidden></canvas><script type="module" src="/scene.js"></script>'});
  if(u.pathname==='/scene.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
  if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
  const match=u.pathname.match(/^\/(surface|hull|hull\/lod)\/(\w+\.(?:png|hdr|glb|json))$/);
  if(!match){errors.push(u.pathname);return route.abort();}
  const [,type,file]=match;
  const dir=type==='surface'?'Unity/Assets/Resources/Surface':type==='hull/lod'?'Art/ShipLOD/Web':
    file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
  return route.fulfill({path:join(root,dir,file)});
 });
 await page.goto('http://impact.invalid/');
 const device=await page.evaluate(()=>window.ready);
 assert.equal(device.lod,4);
 for(const [test,frame] of [['near-laser',186],['shield',189],['wide',246],['round0',186]]){
  const row=views.find(r=>r.test===test&&r.w.frame===frame);
  assert.ok(row,test);
  const result=await page.evaluate(({w,gun,u,captain,helm})=>{
   const o=window.ocean,gl=o.r.getContext(),h=w.people.find(p=>p.id===gun),s=w.ships.find(x=>x.id===h.ship);
   o.reset();o.snapshot({world:w,ui:u},s,h);o.draw(.095,false,{x:0,y:0});
   // Same scene object and renderer draw order, only the shipped draw routine changes.
   const view=o.berth,previous=window.previous.prototype.draw.bind(view);
   const pixels=()=>{
    o.r.render(o.scene,o.camera);
    const buf=new Uint8Array(gl.drawingBufferWidth*gl.drawingBufferHeight*4);
    gl.readPixels(0,0,gl.drawingBufferWidth,gl.drawingBufferHeight,gl.RGBA,gl.UNSIGNED_BYTE,buf);
    return buf;
   };
   const diff=(a,b)=>{
    let n=0;
    for(let i=0;i<a.length;i+=4)if(Math.max(Math.abs(a[i]-b[i]),Math.abs(a[i+1]-b[i+1]),Math.abs(a[i+2]-b[i+2]))>=4)n++;
    return n;
   };
   const after=pixels(),corrected=o.canvas.toDataURL();
   const gate=view.gate.visible,red=view.root.visible&&view.glow.color.r>4*view.glow.color.g;
   const tint=view.glow.color.clone();view.reset();previous(w,s,h,.095);
   const before=pixels(),original=o.canvas.toDataURL(),obstruction=view.gate.visible;
   const lampMatch=tint.equals(view.glow.color);
   view.gate.visible=false;const control=pixels();
   // Change only the observer seat; keep the exact camera and scene for pixel parity.
   const pilot=w.people.find(p=>p.id===captain);previous(w,s,pilot,0);const aimed=pixels();
   view.gate.visible=false;view.draw(w,s,pilot,0);const pilotGate=view.gate.visible,restored=pixels();
   view.draw(w,s,h,0);const back=pixels();
   // Also compare from the actual captain's tracked helm camera.
   o.reset();o.snapshot({world:w,ui:helm},s,pilot);o.draw(.095,true,{x:0,y:0});
   const deck=pixels(),lit=view.gate.visible;
   view.reset();previous(w,s,pilot,.095);const helmBefore=pixels();
   view.gate.visible=false;const unlit=pixels();
   return {lit,helmChanged:diff(helmBefore,deck),helmPixels:diff(unlit,deck),room:h.room,gate,obstruction,red,lampMatch,pilotGate,corrected,original,
    changed:diff(before,after),vsControl:diff(control,after),oldPilot:diff(before,aimed),
    vsPilot:diff(aimed,restored),returning:diff(back,after),glError:gl.getError()};
  },row);
  const {corrected,original,...sample}=result;
  console.log(test,frame,sample);
  assert.equal(sample.room,3);assert.equal(sample.gate,false);
  for(const k of ['lit','obstruction','pilotGate','red','lampMatch'])assert.equal(sample[k],true,test+' '+k);
  for(const k of ['helmChanged','vsControl','oldPilot','vsPilot','returning','glError'])assert.equal(sample[k],0,test+' '+k);
  assert(sample.helmPixels>0&&sample.changed>0,'gate outside frame: '+test);
  for(const [suffix,image] of Object.entries({original,corrected})){
   const data=Buffer.from(image.split(',')[1],'base64');
   sample[suffix]=hash(data);writeFileSync(join(out,`${test}-${suffix}.png`),data);
  }
  frames.push({test,frame,...sample});
 }
 assert.deepEqual(errors,[]);
 writeFileSync(join(out,'result.json'),JSON.stringify({device,tape:hash(tape),bundle:hash(bundle.outputFiles[0].contents),frames,errors},null,2)+'\n');
}finally{await browser.close();}
