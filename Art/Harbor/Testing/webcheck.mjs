// Run with node Testing/webcheck.mjs. Uses the project's Three.js and Playwright, never the live game.
import { chromium } from '../../../Playtest/node_modules/playwright-core/index.mjs';
import { mkdir, rm, access } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { resolve, join, sep } from 'node:path';
import assert from 'node:assert/strict';
const root=fileURLToPath(new URL('../',import.meta.url));
const web=join(root,'Web');
const deps=resolve(root,'../../Playtest/node_modules/three');
const names=['Captain','Officer','Crew','Port','Market'];
await access(join(web,'Harbor.mjs'));
await mkdir(join(root,'Renders'),{recursive:true});
const tmp=join(root,'Testing','.web-check');
await mkdir(tmp,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=tmp;
const browser=await chromium.launch({executablePath:process.env.CHROME_BIN || 'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,args:['--enable-webgl','--enable-unsafe-swiftshader','--use-angle=swiftshader','--disable-background-networking','--disable-component-update']});
try {
  const page=await browser.newPage({viewport:{width:1440,height:900},deviceScaleFactor:1});
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  page.on('console',msg=>{if(msg.type()==='error') errors.push(msg.text())});
  const counts={};
  await page.route('**/*',async route=>{
    const url=new URL(route.request().url());
    if(url.hostname!=='harbor.local')return route.abort();
    if(url.pathname==='/')return route.fulfill({contentType:'text/html',body:`<!doctype html><style>body{margin:0;background:#081021;}</style><script type="importmap">{"imports":{"three":"/three/build/three.module.js"}}</script>`});
    const first=url.pathname.startsWith('/three/')?deps:web;
    const path=resolve(first,url.pathname.split('/').slice(2).join('/'));
    if(!path.startsWith(first+sep))return route.abort();
    if(path.endsWith('.glb'))counts[path]=(counts[path]||0)+1;
    return route.fulfill({path,contentType:path.endsWith('.glb')?'model/gltf-binary':'text/javascript'});
  });
  await page.goto('http://harbor.local/');
  const results=await page.evaluate(async names=>{
    const T=await import('three');
    const {GLTFLoader}=await import('/three/examples/jsm/loaders/GLTFLoader.js');
    const {makeHarbor}=await import('/Web/Harbor.mjs');
    const assets=makeHarbor(new GLTFLoader());
    let bad=false;
    try{await assets.create('../Market');}catch(e){bad=e instanceof RangeError;}
    if(!bad) throw Error('accepted path outside allow-list');
    const renderer=new T.WebGLRenderer({antialias:true,preserveDrawingBuffer:true});
    renderer.setSize(1440,900);renderer.outputColorSpace=T.SRGBColorSpace;
    const scene=new T.Scene();scene.background=new T.Color(0x0a1328);
    const camera=new T.PerspectiveCamera(41,1.6,.025,600);
    document.body.append(renderer.domElement);
    const light=(p,color,power)=>{const l=new T.DirectionalLight(color,power);l.position.fromArray(p);scene.add(l)};
    scene.add(new T.HemisphereLight(0xf9f3ff,0x7788ba,1.75));
    light([-5,8,6],0xffddba,2.1);light([2,5,-6],0x96dbff,2.05); light([2,1,5],0xc7dcff,1.15);
    const meshes={};const stats=[];
    for (const key of names){
      const [a,b]=await Promise.all([assets.create(key),assets.create(key)]);
      if(a===b||a.name!==key)throw Error('bad instance: '+key);
      const parts=o=>{let p=[];o.traverse(n=>{if(n.isMesh)p.push(n)});return p};
      let p=parts(a),q=parts(b);
      if(!p.length||p.length>18||p.some((m,i)=>m===q[i]||m.geometry!==q[i].geometry||m.material!==q[i].material||!m.material.userData.finish))throw Error('bad shared parts: '+key);
      const bounds=new T.Box3().setFromObject(a),size=bounds.getSize(new T.Vector3());
      if(!isFinite(size.x+size.y+size.z))throw Error('bad bounds: '+key);
      meshes[key]=a;scene.add(a);a.visible=false;
      stats.push({key,triangles:p.reduce((s,m)=>s+m.geometry.index.count/3,0),calls:p.length,dimensions:size.toArray().map(x=>Number(x.toFixed(3)))});
    }
    window.finishCheck=async()=>{
      let disposed=0;
      for(const key of names) meshes[key].traverse(o=>{
        if(o.isMesh) {o.geometry.addEventListener('dispose',()=>disposed++);o.material.addEventListener('dispose',()=>disposed++);}
      });
      await assets.dispose();
      if(disposed!==stats.reduce((s,r)=>s+2*r.calls,0)) throw Error('resource release failed');
      renderer.dispose();
    };
    window.shot=kind=>{
      Object.values(meshes).forEach(o=>o.visible=false);
      if(kind==='Market'){
        meshes.Market.visible=true;camera.position.set(0,2.1,-8.55);camera.lookAt(0,2.04,5.95);camera.fov=55;
        for(const [x,c] of [[-7,0x13ccff],[0,0xff1681],[7,0xff9a36]]){const l=new T.PointLight(c,12,6);l.position.set(x,2.7,4);scene.add(l)}
      }else if(kind==='Port'){
        meshes.Port.visible=true;camera.position.set(48,65,158);camera.lookAt(0,3.7,0);camera.fov=33;
      }else{
        for(const [i,k] of ['Officer','Captain','Crew'].entries()){let a=meshes[k];a.visible=true;a.position.x=(i-1)*1.5;a.rotation.y=[-.25,-.09,-.22][i]}
        camera.position.set(.22,1.47,5.93);camera.lookAt(.22,.9,0);camera.fov=33;
      }
      camera.updateProjectionMatrix();renderer.render(scene,camera);
      const gl=renderer.getContext();if(gl.getError()!==0)throw Error('WebGL error');
      return {calls:renderer.info.render.calls,triangles:renderer.info.render.triangles};
    };
    return stats;
  },names);
  for(const result of results)console.log('GLTFLoader',JSON.stringify(result));
  for(const kind of ['Lineup','Port','Market']){
    const rendered=await page.evaluate(k=>window.shot(k),kind);
    const wanted=results.filter(r=>kind==='Lineup'?names.slice(0,3).includes(r.key):kind===r.key);
    assert.equal(rendered.triangles,wanted.reduce((s,r)=>s+r.triangles,0));
    assert.equal(rendered.calls,wanted.reduce((s,r)=>s+r.calls,0));
    await page.screenshot({path:join(root,'Renders',`Web-${kind}.png`)});
    console.log('WebGL PASS',kind,rendered);
  }
  await page.evaluate(()=>window.finishCheck());
  assert.deepEqual(Object.values(counts),[1,1,1,1,1]);assert.deepEqual(errors,[]);
}finally{await browser.close(); await rm(tmp,{recursive:true,force:true,maxRetries:4});}
