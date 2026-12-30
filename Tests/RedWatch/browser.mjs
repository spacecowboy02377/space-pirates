// Render recorded C# sessions through the unmodified current Ocean with local art only.
// Compare identical geometry, camera, FX and eight-frame TAA histories; vary only the local lamps.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const load=createRequire(join(play,'package.json'));
const frames=JSON.parse(readFileSync(resolve(process.argv[2]),'utf8')),dir=resolve(process.argv[3]);
const assets=resolve(process.argv[4]||join(root,'Builds/Playtest/Flight'));
mkdirSync(dir,{recursive:true});
const equal=process.argv.includes('--same-light-control');
const code=await load('esbuild').build({absWorkingDir:play,bundle:true,write:false,platform:'browser',target:'chrome110',minify:true,
  stdin:{resolveDir:play,contents:`import {Ocean} from './src/stage.js';window.Ocean=Ocean;`}});
const browser=await load('playwright-core').chromium.launch({headless:true,
  executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking']});
try{
 const errors=[],captures=[];
 const context=await browser.newContext({viewport:{width:1280,height:720},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
 await context.route('**/*',async route=>{
  const url=new URL(route.request().url()),name=url.pathname.slice(1);
  if(url.origin==='https://watch.invalid'){
   if(!name)return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas id="sky"></canvas><canvas id="scope"></canvas>'});
   if(/^(?:hull\/(?:lod\/)?\w+\.(?:glb|json)|surface\/\w+\.(?:png|hdr))$/.test(name))
    return route.fulfill({body:readFileSync(join(assets,name)),contentType:name.endsWith('.png')?'image/png':'application/octet-stream'});
  }
  errors.push(`blocked ${url}`);return route.abort();
 });
 const page=await context.newPage();
 page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 await page.goto('https://watch.invalid/');await page.addScriptTag({content:code.outputFiles[0].text});
 const info=await page.evaluate(async frames=>{
  const o=new window.Ocean(document.querySelector('#sky'),document.querySelector('#scope'),1);
  const check=(p,msg)=>{if(!p)throw Error(msg);};
  await o.prepare(()=>{});
  const {r,scene,camera,post,canvas,cabin}=o,gl=r.getContext(),debug=gl.getExtension('WEBGL_debug_renderer_info');
  check(gl instanceof WebGL2RenderingContext&&post.level===1,'requires HDR WebGL2');
  const lights=()=>cabin.children.filter(x=>x.isPointLight),original=lights();
  check(original.length===4,'expected four cabin lights');
  const same=(x,y)=>Math.abs(x-y)<.0001;
  function snap(name,packet){
   const h=packet.world.people.find(p=>p.id===packet.id),home=packet.world.ships.find(s=>s.id===h.ship);
   o.snapshot(packet,home,h);
   const bank=lights();check(bank.length===4&&bank.every((p,i)=>p===original[i]),name+': replaced pooled lights');
   const selected=[];scene.traverseVisible(t=>{if(t.isPointLight&&bank.includes(t))selected.push(t);});
   check(selected.length===(h.room===0?4:0),name+': cabin contamination');
   if(h.room===0)for(let i=0;i<4;i++){
    const item=bank[i],pos=item.position,{x,y,z,tint,power}=(packet.ui.lamps||frames.sound.ui.lamps)[i];
    check(item.color.getHex()===tint&&item.intensity===power,name+': inactive beacon '+i);
    check(same(pos.x,-x)&&same(pos.y,y)&&same(pos.z,z),name+': wrong bay or reflected rail '+i);
    check(!item.castShadow&&item.distance===10&&item.decay===2,'unbudgeted point light');
   }
  }
  for(const [name,packet] of Object.entries(frames))snap(name,packet);
  o.reset();const old=structuredClone(frames.sound);delete old.ui.lamps;snap('legacy',old);o.reset();
  function render(){
   post.step=0;post.flow.reset();
   for(let t=0;t<(o.level?8:1);t++){r.info.reset();post.draw(scene,camera,1/60);}
   const buf=new Uint8Array(canvas.width*canvas.height*4);
   gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,buf);
   check(!gl.isContextLost()&&!gl.getError(),'GPU readback failed');
   return {buf,calls:r.info.render.calls,tris:r.info.render.triangles};
  }
  window.pair=(name,quality,picture,equal)=>{
   o.reset();o.quality(quality);check(post.level===quality,'quality level did not apply');
   let seed=103;const rand=Math.random;
   try{
    performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
    snap(name,frames[name]);o.draw(1/60,false,{x:0,y:0});
   }finally{Math.random=rand;delete performance.now;}
   const save=original.map(p=>[p.color.clone(),p.intensity,p.position.clone()]);
   for(let i=0;i<4;i++){
    const p=original[i];p.color.setHex(0xffc382);p.intensity=55;p.position.set(0,4.7,-12+8*i);
   }
   // Prime lazily uploaded textures, first visibility queries and material variants after a tier switch.
   render();
   const idle=render(),before=picture?canvas.toDataURL().split(',')[1]:'',pixel=canvas.width*canvas.height;
   for(let i=0;i<4;i++){
    const [c,a,x]=save[i],p=original[i];if(!equal){p.color.copy(c);p.intensity=a;p.position.copy(x);}
   }
   const trial=render(),after=picture?canvas.toDataURL().split(',')[1]:'';
   check(idle.calls===trial.calls&&idle.tris===trial.tris,name+': drawing budget changed');
   // On the speed tier the MSAA Earth limb can change even across two identical submissions.
   // Isolate the planet, not a convenient rectangle. Any foreground drift still fails the pair.
   let withoutAir=null;
   if(!quality&&(equal||name==='sound'||name==='sealed')){
    o.system.air.visible=false;
    try{withoutAir=render().buf;}finally{o.system.air.visible=true;}
   }
   let red=0,blue=0,changed=0,limb=0;
   for(let j=0;j<pixel;j++){
    const i=j*4,dr=trial.buf[i]-idle.buf[i],dg=trial.buf[i+1]-idle.buf[i+1],db=trial.buf[i+2]-idle.buf[i+2];
    if(Math.abs(dr)+Math.abs(dg)+Math.abs(db)>9)changed++;
    if(dr-dg>20&&dr-db>20)red++;
    if(db-dr>20&&dg-dr>20)blue++;
    if(withoutAir&&Math.abs(dr)+Math.abs(dg)+Math.abs(db)>9&&
      Math.abs(withoutAir[i]-idle.buf[i])+Math.abs(withoutAir[i+1]-idle.buf[i+1])+Math.abs(withoutAir[i+2]-idle.buf[i+2])>9)limb++;
   }
   return {name,quality,calls:trial.calls,tris:trial.tris,changed,red,blue,limb,pixel,before,after};
  };
  return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),samples:Object.keys(frames).length,webgl:gl.getParameter(gl.VERSION)};
 },frames);
 for(const quality of [1,0,2])for(const name of ['sound','breach','weaving','sealed','pressure','salvo']){
  const {before,after,...row}=await page.evaluate(args=>window.pair(...args),[name,quality,!equal&&quality===1,equal]);
  if(after){writeFileSync(join(dir,name+'.png'),Buffer.from(after,'base64'));writeFileSync(join(dir,name+'-control.png'),Buffer.from(before,'base64'));}
  captures.push(row);console.log(JSON.stringify(row));
 }
 writeFileSync(join(dir,'metrics.json'),JSON.stringify({browser:browser.version(),...info,equal,captures,errors},null,2));
 assert.deepEqual(errors,[]);
 for(const c of captures){
  if(equal||['sound','sealed'].includes(c.name)){
   assert.equal(c.changed-c.limb,0,`${c.name} neutral foreground drift`);
   assert(c.limb<c.pixel*.0005,'unexpected background drift');
  }
  else if(c.name==='weaving')assert(c.blue>c.pixel*.005,'no visible robot pool');
  else if(c.name==='pressure')assert(c.changed>c.pixel*.01,'no visible low-air warning');
  else assert(c.red>c.pixel*.005,'no visible pressure breach');
 }
 console.log('PASS',info,equal?'equal-input controls':'four-light budget, reflected rails, history, deck exit, legacy reset, equal draw counts and HUD-independent color cues');
}finally{await browser.close();}
