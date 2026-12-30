// Matched solar occultation test. Runtime uniforms are varied only on the reference draws.
// Both sides use Flight's real geometry, lights, sky, camera and history at the same timestamp.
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
  function render(){
   post.step=0;post.flow.reset();
   for(let t=0;t<(o.level?8:1);t++){r.info.reset();post.draw(scene,camera,1/60);}
   const buf=new Uint8Array(canvas.width*canvas.height*4);
   gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,buf);
   check(!gl.isContextLost()&&!gl.getError(),'GPU readback failed');
   return {buf,calls:r.info.render.calls,tris:r.info.render.triangles};
  }
  function bindings(){
   const exemptions=new Set([o.system.earth,o.system.clouds,o.system.moon]);
   const uniforms=new Set(),missing=new Set(),classes=new Set();
   scene.traverseVisible(obj=>{
    if(exemptions.has(obj)||!obj.isMesh)return;
    for(const mat of [].concat(obj.material)){
     if(!mat?.isMeshStandardMaterial||!mat.visible)continue;
     const state=r.properties.get(mat);
     if(!state.currentProgram)continue; // culled before a first draw
     if(state.uniforms?.orbitSun)uniforms.add(state.uniforms.orbitSun);
     else missing.add(obj.name+' '+mat.name);
     classes.add(mat.customProgramCacheKey().slice(0,35));
    }
   });
   check(!missing.size,'unmasked receivers: '+[...missing].join(', '));
   check(uniforms.size>0,'no sunlight bindings');return {uniforms,classes};
  }
  window.cut=(name,quality,picture)=>{
   const packet=frames[name],h=packet.world.people.find(p=>p.id===packet.id),home=packet.world.ships.find(s=>s.id===h.ship);
   o.reset();o.quality(quality);check(post.level===quality,'quality mismatch');
   let seed=103;const rand=Math.random;
   try{
    performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
    o.az=56;o.el=13;o.zoom=61;
    o.snapshot(packet,home,h);o.draw(1/60,false,{x:0,y:0});
   }finally{Math.random=rand;delete performance.now;}
   render(); // warm the material variants
   const {uniforms,classes}=bindings(),source=[...uniforms][0].value,disabled=source.clone().setScalar(0);
   check([...uniforms].every(u=>u.value===source)&&source.length()>.999,'sun is not bound consistently');
   // Zeroing the comparison axis only prevents the key from matching. The sun, sky,
   // reflection, bounce, rim, buffers, damage shaders and cabin lamps stay in place.
   for(const u of uniforms)u.value=disabled;
   const control=render(),before=picture?canvas.toDataURL().split(',')[1]:'';
   for(const u of uniforms)u.value=source;
   const real=render(),after=picture?canvas.toDataURL().split(',')[1]:'';
   const again=render(),size=canvas.width*canvas.height;
   check(control.calls===real.calls&&control.tris===real.tris,'sunlight introduced draws or geometry');
   let changed=0,lighter=0,shadow=0,repeated=0,sum=0,max=0;
   for(let p=0;p<size;p++){
    let d=0,noise=0;
    for(let ch=p*4;ch<p*4+3;ch++){
     d+=control.buf[ch]-real.buf[ch];noise+=Math.abs(again.buf[ch]-real.buf[ch]);
    }
    if(noise>9)repeated++;
    if(Math.abs(d)>9){changed++;if(d>0)shadow++;else lighter++;}
    max=Math.max(max,d);sum+=d;
   }
   // A night deck is already self-shadowed by the hull to varying degrees. Compare
   // the whole ship with a known zero-lux key instead of guessing a lit area per hull.
   // Exclude the separately lit planet and off-ship objects from both reference draws.
   let zeroDiff=null,zeroDelta=null;
   if(/-(night|deck|cabin)$/.test(name)){
    const hide=[o.system.air,o.system.home,...o.system.nodes.values()].filter(t=>t.visible);
    const key=o.system.sun,k=key.intensity;
    try{
     for(const t of hide)t.visible=false;
     const active=render();
     key.intensity=0;const reference=render();
     zeroDiff=0;zeroDelta=0;
     for(let i=0;i<active.buf.length;i+=4){
      let delta=0;
      for(let ch=i;ch<i+3;ch++)delta+=Math.abs(active.buf[ch]-reference.buf[ch]);
      if(delta>9)zeroDiff++;zeroDelta=Math.max(zeroDelta,delta);
     }
    }finally{key.intensity=k;for(const t of hide)t.visible=true;}
   }
   return {name,quality,frame:packet.world.frame,room:h.room,zeroDiff,zeroDelta,size,materials:uniforms.size,classes:[...classes],changed,lighter,shadow,repeated,sum,max,
    calls:real.calls,tris:real.tris,before,after};
  };
  return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),webgl:gl.getParameter(gl.VERSION)};
 },frames);
 const quick=process.argv.includes('--quick');
 for(const quality of quick?[1]:[1,0,2])for(const name of Object.keys(frames)){
  if(quick&&!name.startsWith('02-'))continue;
  const {before,after,...row}=await page.evaluate(args=>window.cut(...args),[name,quality,quality===1]);
  if(after){writeFileSync(join(dir,name+'.png'),Buffer.from(after,'base64'));writeFileSync(join(dir,name+'-control.png'),Buffer.from(before,'base64'));}
  captures.push(row);
  console.log(`${name} Q${quality}: ${row.materials} lit materials / ${row.shadow} darker / ${row.lighter} lighter / ${row.repeated} repeat drift`);
  if(errors.length)throw Error(errors.join('\n').slice(0,2200));
 }
 writeFileSync(join(dir,'metrics.json'),JSON.stringify({browser:browser.version(),...info,captures,errors},null,2));
 assert.deepEqual(errors,[]);
 for(const row of captures){
  const {name,shadow,lighter,changed,repeated,size,quality}=row;
  assert.ok(repeated<size*.0005,name+' repeat control');
  if(/-(port|return)$/.test(name))assert.ok(changed<=(quality?0:Math.max(1,size*.0005)),name+' day changed');
  else if(/-(night|deck|cabin)$/.test(name)){
   assert.equal(row.zeroDiff,0,name+' not equivalent to a zero-lux sun');
   assert.ok(shadow>5*Math.max(1,lighter,repeated),name+' no measurable change from sunlit control');
   if(name.endsWith('-night'))assert.ok(shadow>size*.001,name+' missing ship shadow');
  }else assert.ok(shadow>5*Math.max(1,lighter,repeated),name+' no visible partial shadow');
 }
 console.log('PASS',info,`${captures.length} matched runtime pairs: launch, both limbs, night-side hull, cabin, EVA and return`);
}finally{await browser.close();}
