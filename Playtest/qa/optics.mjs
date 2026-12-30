// Pixel-level check of the actual WebGL2 temporal path. No network requests or debug game hooks.
import {build} from 'esbuild';
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {fileURLToPath} from 'node:url';
import {writeFileSync,mkdirSync} from 'node:fs';
const base=fileURLToPath(new URL('../',import.meta.url)),dir=fileURLToPath(new URL('../../Evidence/QA/',import.meta.url));
const sources=await build({stdin:{resolveDir:base,contents:`import * as T from 'three';import {Optics} from './src/optics.js';window.test={T,Optics};`},bundle:true,write:false,target:'chrome110'});
const b=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio']});
const errors=[];
try{
 const page=await b.newPage();page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,900));});
 await page.addScriptTag({content:sources.outputFiles[0].text});
 const result=await page.evaluate(()=>{
  const {T,Optics}=window.test,r=new T.WebGLRenderer({alpha:false,antialias:true});
  const W=320,H=180,camera=new T.PerspectiveCamera(60,W/H,.1,2000),scene=new T.Scene();
  r.setSize(W,H);r.toneMapping=T.ACESFilmicToneMapping;camera.position.z=10;
  const optics=new Optics(r);optics.size(W,H,2);if(!optics.level)throw Error('EXT_color_buffer_float unavailable');
  const original=camera.projectionMatrix.clone();
  function block(x,y,z,w,h,color){const m=new T.Mesh(new T.PlaneGeometry(w,h),new T.MeshBasicMaterial({color}));m.position.set(x,y,z);scene.add(m);return m;}
  const a=block(-3.5,0,0,5,5,0xe2b769),b=block(3.5,0,0,5,5,0x35caaa);
  block(0,0,2,1.4,4,0x142434);block(0,0,-4,60,60,0x0f1123);
  function pixel(x,y){
    if(!optics.velocity)throw Error('No velocity buffer for moving hulls');
    const raw=new Uint16Array(4);r.readRenderTargetPixels(optics.velocity,x,y,1,1,raw);
    const [xv,yv,z,active]=Array.from(raw,T.DataUtils.fromHalfFloat);
    return {dx:+(xv*W).toFixed(3),dy:+(yv*H).toFixed(3),z,active};
  }
  const draw=dt=>optics.draw(scene,camera,dt??1/60);draw();
  const empty=pixel(120,90);
  a.position.x+=1.1;b.position.x-=1.1;draw();
  const east=pixel(120,90),west=pixel(200,90),hidden=pixel(160,90),held=optics.taa.uniforms.hold.value;
  camera.position.x+=.7;a.position.x+=.7;draw();const follow=pixel(120,90);
  draw(.3);const gap=optics.taa.uniforms.shutter.value;
  const maxError=Math.max(...original.elements.map((n,i)=>Math.abs(n-camera.projectionMatrix.elements[i])));
  optics.size(W,H,1);draw();a.position.y+=.4;draw();const vertical=pixel(120,90);
  optics.size(W,H,0);draw();const lean=!optics.velocity;
  const gl=r.getContext().getError();return {empty,east,west,hidden,follow,vertical,held,gap,lean,gl,maxError};
 });
 console.log(JSON.stringify(result));assert.deepEqual(errors,[]);
 assert.equal(result.gl,0);assert.equal(result.empty.active,0);assert.equal(result.hidden.active,0);
 assert(result.east.dx>16.9&&result.east.dx<17.4&&result.west.dx< -16.9&&result.west.dx> -17.4);
 assert(Math.abs(result.east.dy)<.03&&Math.abs(result.follow.dx)<.03&&Math.abs(result.follow.dy)<.03);
 assert(result.follow.active===1&&result.vertical.dy>6&&result.vertical.dy<6.5);
 assert(result.held>0&&result.gap===0&&result.maxError<1e-7&&result.lean);
 mkdirSync(dir,{recursive:true});writeFileSync(dir+'Temporal.json',JSON.stringify(result,null,2));
 console.log('PASS opposite motion, hidden surface rejection, tracking, jitter cancellation, frame stall, resizing and Lean');
}finally{await b.close();}
