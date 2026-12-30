// Full Flight camera with local game assets; compare a frozen frame with just the
// generic spark layer toggled. This does not start a server or load a player profile.
import assert from 'node:assert/strict';
import {gunzipSync} from 'node:zlib';
import {createHash} from 'node:crypto';
import {mkdirSync, readFileSync, writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const live=join(root,'Evidence/ImpactFix/live'), out=join(live,'webgl');
mkdirSync(out,{recursive:true});
process.env.TMP=process.env.TEMP=process.env.TMPDIR=out;
const tape=readFileSync(join(live,'tape.jsonl.gz'));
const views=gunzipSync(tape).toString().trim().split(/\r?\n/).map(s=>JSON.parse(s)).filter(r=>r.type==='view');
const hash=bytes=>createHash('sha256').update(bytes).digest('hex');
const inputs=JSON.parse(readFileSync(join(live,'inputs.json'),'utf8'));
const source='Playtest/src/ships.js';
assert.equal(hash(readFileSync(join(root,source))),inputs[source],'refresh the CPU tape first');
const setup=`import {Ocean} from './src/stage.js';
const ocean=window.ocean=new Ocean(document.getElementById('sky'),document.getElementById('scope'),0);
window.ready=ocean.prepare(()=>{}).then(()=>({lod:ocean.yard.lods.size,gl:ocean.r.getContext().getParameter(7938)}));`;
const bundle=await build({absWorkingDir:root,stdin:{contents:setup,resolveDir:join(root,'Playtest')},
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
  const {image,control,...sample}=await page.evaluate(({w,gun,u,test})=>{
   const o=window.ocean,gl=o.r.getContext(),h=w.people.find(p=>p.id===gun),ship=w.ships.find(s=>s.id===h.ship);
   const draw=dt=>{o.snapshot({world:w,ui:u},ship,h);o.draw(dt,false,{x:0,y:0});
    return [o.fx.sparks.count,o.salvos.count,o.field.contacts.filter(c=>c.id).length];};
   o.reset();const first=draw(.095),repeat=draw(0);
   const pixels=visible=>{
    o.fx.sparks.visible=visible;o.r.render(o.scene,o.camera);
    const buf=new Uint8Array(gl.drawingBufferWidth*gl.drawingBufferHeight*4);
    gl.readPixels(0,0,gl.drawingBufferWidth,gl.drawingBufferHeight,gl.RGBA,gl.UNSIGNED_BYTE,buf);
    return buf;
   };
   const off=pixels(false),on=pixels(true),image=o.canvas.toDataURL();
   const changed=other=>{
    let n=0;
    for(let i=0;i<on.length;i+=4){
     if(Math.max(Math.abs(other[i]-on[i]),Math.abs(other[i+1]-on[i+1]),Math.abs(other[i+2]-on[i+2]))>=4)n++;
    }
    return n;
   };
   const sparkPixels=changed(off);
   // Diagnose the orange foreground bars near port. Preserve the actual frame
   // above; only the explicitly labelled control omits the docking semaphore.
   const gate=o.berth.gate,visible=gate.visible;
   gate.visible=false;
   const gatePixels=changed(pixels(true)),control=test==='wide'?o.canvas.toDataURL():null;
   gate.visible=visible;
   const expired=draw(1),held=draw(0);
   return {first,repeat,sparkPixels,gatePixels,expired,held,image,control,glError:gl.getError()};
  },row);
  frames.push({test,frame,...sample});console.log(test,frame,sample);
  const expected=row.own.view;
  assert.deepEqual(sample.first,[expected.sparks.length*2,expected.columns.reduce((n,k)=>n+4*k,0),expected.contacts.length]);
  assert.deepEqual(sample.first,sample.repeat);
  assert.deepEqual(sample.expired,[0,0,0]);assert.deepEqual(sample.held,sample.expired);
  assert.equal(sample.glError,0);
  writeFileSync(join(out,test+'.png'),Buffer.from(image.split(',')[1],'base64'));
  if(control)writeFileSync(join(out,'wide-control-no-berth-gate.png'),Buffer.from(control.split(',')[1],'base64'));
  assert.equal(sample.sparkPixels>0,test==='near-laser',test+' spark layer');
 }
 assert.deepEqual(errors,[]);
 writeFileSync(join(out,'result.json'),JSON.stringify({device,tape:hash(tape),bundle:hash(bundle.outputFiles[0].contents),frames,errors},null,2)+'\n');
}finally{await browser.close();}
