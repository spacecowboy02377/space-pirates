// Private, offline WebGL pass. Feed recorded Bridge frames, never camera transforms.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
const [root,kit]=process.argv.slice(2),load=createRequire(join(root,'Playtest/package.json'));
const sha=data=>createHash('sha256').update(data).digest('hex');
const manifest=new Map(readFileSync(join(kit,'SHA256SUMS.txt'),'utf8').trim().split(/\r?\n/).map(l=>l.split('  ').reverse()));
const art={},errors=[],width=384,height=216;
const build=await load('esbuild').build({absWorkingDir:resolve('Playtest'),platform:'browser',bundle:true,write:false,target:'chrome110',minify:true,
  stdin:{resolveDir:resolve('Playtest'),contents:`import * as T from 'three';import {Ocean} from './src/stage.js';window.assets={T,Ocean};`}});
const body=build.outputFiles[0].text;
function file(n){
  const leaf=n.split('/').at(-1);
  if(/^surface\/\w+\.(png|hdr)$/.test(n))return 'Unity/Assets/Resources/Surface/'+leaf;
  if(/^hull\/lod\/\d\d\.glb$/.test(n))return 'Art/ShipLOD/Web/'+leaf;
  if(/^hull\/\d\d\.glb$/.test(n))return 'Art/Shipyard/Web/'+leaf;
  if(/^hull\/\w+\.glb$/.test(n))return 'Art/Harbor/Web/'+leaf;
  if(/^hull\/\w+\.json$/.test(n))return 'Art/Fitout/'+leaf;
}
const browser=await load('playwright-core').chromium.launch({headless:true,
  executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking','--disable-component-update','--disable-sync','--no-first-run']});
try{
  const ctx=await browser.newContext({viewport:{width,height},deviceScaleFactor:1,offline:true,serviceWorkers:'block'});
  await ctx.route('**/*',async route=>{
    const u=new URL(route.request().url()),n=u.pathname.slice(1);
    if(u.origin==='https://polesail.invalid'){
      if(!n)return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><canvas id="sea"></canvas><canvas id="scope"></canvas>'});
      const key=file(n);
      if(key){
        const data=readFileSync(join(kit,key));art[key]=sha(data);assert.equal(art[key],manifest.get(key),key);
        return route.fulfill({body:data,contentType:n.endsWith('.png')?'image/png':'application/octet-stream'});
      }
    }
    errors.push('blocked '+u);return route.abort();
  });
  const page=await ctx.newPage();
  page.on('pageerror',e=>errors.push(String(e)));page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,1000));});
  await page.goto('https://polesail.invalid/');await page.addScriptTag({content:body});
  const device=await page.evaluate(async()=>{
    const {T,Ocean}=window.assets;
    const o=window.o=new Ocean(document.getElementById('sea'),document.getElementById('scope'),1);
    await o.prepare(()=>{});
    const gl=o.r.getContext(),dbg=gl.getExtension('WEBGL_debug_renderer_info');
    if(!o.post.level||gl.getError())throw Error('No scene-linear post');
    window.sheet=document.createElement('canvas');sheet.width=4*innerWidth;sheet.height=4*(innerHeight+24);
    return {three:T.REVISION,gpu:dbg?gl.getParameter(dbg.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER),level:o.post.level};
  });
  const report={browser:browser.version(),width,height,device,bundle:sha(body),art,frames:[],negative:[]};
  for(const arm of ['baseline','candidate']){
    const tape=JSON.parse(readFileSync(arm+'-tape.json','utf8'));
    for(const mode of ['port','watch','switch']){
      const reel=tape.filter(t=>t.id.split('/')[1]===mode);
      const clips=mode==='port'?[[160,165]]:mode==='watch'?[[361,366]]:[[362,364],[431,433]];
      for(const [from,to] of clips)for(const negative of (mode==='switch'&&arm==='candidate'?[false,true]:[false])){
        const frames=await page.evaluate(play,{arm,mode,from,to,negative,reel:reel.filter(t=>t.packet.world.frame<=to)});
        assert.equal(frames.length,to-from+1);report[negative?'negative':'frames'].push(...frames);
      }
    }
  }
  const data=await page.evaluate(()=>sheet.toDataURL('image/png'));
  writeFileSync('crossings.png',Buffer.from(data.split(',')[1],'base64'));
  assert.deepEqual(errors,[]);
  for(const row of report.frames){
    assert(row.errorDeg<.002&&row.errorM<.002,JSON.stringify(row));
    assert(row.doublePassMismatch===0&&row.totalRGB>0&&row.finite);
    const cold=row.mode==='switch'&&[363,432].includes(row.frame);
    if(cold)assert(row.hold===0&&row.shutter===0&&!row.moving&&!row.valid&&!row.changed,'uncleared transition');
    else assert(row.hold===1&&row.shutter>0,'history interrupted');
  }
  for(const row of report.negative.filter(t=>[363,432].includes(t.frame)))assert(row.hold===1&&row.shutter>0,'negative failed to retain history');
  const area=(arm,mode)=>report.frames.filter(t=>t.arm===arm&&t.mode===mode).reduce((n,f)=>n+f.absRGB,0);
  report.shutterDifference=Object.fromEntries(['port','watch'].map(mode=>[mode,Object.fromEntries(['baseline','candidate'].map(arm=>[arm,area(arm,mode)]))]));
  console.log(JSON.stringify(report));
}finally{await browser.close();}

function play({arm,mode,reel,from,to,negative}){
  const {T}=window.assets,{o,sheet}=window,{post,r,camera,canvas}=o;
  const w=innerWidth,h=innerHeight,gl=r.getContext(),dt=1/30;
  const half=target=>{const buffer=new Uint16Array(w*h*4);r.readRenderTargetPixels(target,0,0,w,h,buffer);return buffer;};
  const pixels=T.DataUtils.fromHalfFloat,tmp=post.b.clone(),draw=post.draw,pass=post.pass;
  const result=[];let current,frame;
  o.reset();
  // Compare at the production temporal pass, BEFORE previous.copy(current) or ping-pong swap.
  post.pass=function(target,mat){
    pass.call(post,target,mat);
    if(mat!==post.taa||frame<from)return;
    const u=mat.uniforms,shutter=u.shutter.value,hold=u.hold.value;
    const original=half(target),flow=half(post.velocity);
    pass.call(post,tmp,mat);const repeat=half(tmp);
    u.shutter.value=0;pass.call(post,tmp,mat);const sharp=half(tmp);u.shutter.value=shutter;
    r.setRenderTarget(target);
    let totalRGB=0,doublePassMismatch=0,changed=0,absRGB=0,valid=0,fast=0;
    for(let i=0;i<original.length;i+=4){
      const moving=pixels(flow[i+3])>.5;
      if(moving){valid++;if(Math.hypot(w*pixels(flow[i]),h*pixels(flow[i+1]))>10/shutter)fast++;}
      for(let j=i;j<i+3;j++){
        if(repeat[j]!==original[j])doublePassMismatch++;
        if(sharp[j]!==original[j])changed++;
        totalRGB+=pixels(original[j]);absRGB+=Math.abs(pixels(original[j])-pixels(sharp[j]));
      }
    }
    current={arm,mode,frame,shutter,hold,moving:post.flow.used,valid,fast,totalRGB,changed,absRGB,doublePassMismatch,finite:Number.isFinite(totalRGB+absRGB)};
  };
  try{
    for(const {packet,focus,trim,lens} of reel){
      const {world,id}=packet;frame=world.frame;
      const hand=world.people.find(h=>h.id===id),home=world.ships.find(s=>s.id===hand.ship);
      o.snapshot(packet,home,hand);
      // Settle the real vessel/observer chain first; warm HDR for eight consecutive draws.
      post.draw=frame<from-8?()=>{}:function(...args){
        if(negative&&frame===from+1){if(post.step!==0)throw Error('expected cut');post.step=1;}
        draw.apply(post,args);
      };
      o.draw(dt,focus,{x:trim[0],y:trim[1]});
      if(frame<from)continue;
      if(gl.getError()||gl.isContextLost())throw Error('WebGL error');
      const dir=(x,y,z)=>new T.Vector3(x,y,z).applyQuaternion(camera.quaternion),expected=v=>new T.Vector3(-v.x,v.y,v.z);
      current.errorDeg=Math.max(...[[dir(0,1,0),lens.up],[dir(1,0,0),lens.right],[dir(0,0,-1),lens.axis]].map(([a,b])=>a.angleTo(expected(b))*180/Math.PI));
      current.errorM=camera.position.distanceTo(expected(lens.eye));current.fov=camera.fov;
      current.room=hand.room;current.slot=hand.slot;current.note=packet.ui.sightNote;
      result.push(current);
      if(!negative&&mode!=='switch'&&frame-from<4){
        const ctx=sheet.getContext('2d'),x=(frame-from)*w,y=((mode==='watch'?2:0)+(arm==='baseline'?0:1))*(h+24);
        ctx.fillStyle='#10151b';ctx.fillRect(x,y,w,24);ctx.fillStyle=arm==='baseline'?'#ffc48b':'#91edd9';ctx.font='bold 13px monospace';
        ctx.fillText(`${mode==='port'?'HELM':'LOOKOUT'}   ${arm.toUpperCase()}   TICK ${frame}`,x+10,y+17);ctx.drawImage(canvas,x,y+24);
      }
    }
  }finally{post.draw=draw;post.pass=pass;tmp.dispose();}
  return result;
}
