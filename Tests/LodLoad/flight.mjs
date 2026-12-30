// node Tests/LodLoad/flight.mjs — offline Chromium, no host or Flight build.
import assert from 'node:assert/strict';
import {mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const evidence=join(root,'Evidence/LodLoad');
mkdirSync(evidence,{recursive:true});
const out=mkdtempSync(join(evidence,'run-'));
console.log('Evidence:',out);
const specs=JSON.parse(readFileSync(join(root,'Art/ShipLOD/metrics.json'))).hulls;
const codes=Object.keys(specs).sort();
const scratch=mkdtempSync(join(root,'Tests/LodLoad/.offline-'));
process.env.TMP=process.env.TEMP=process.env.TMPDIR=scratch;
let browser;
try {
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--disable-component-update','--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader']});
  const results={};
  for(const [scenario,available] of [['complete',codes],['legacy',[]],['partial',['02','24']],['absent',[]]]){
    const page=await browser.newPage({offline:true,serviceWorkers:'block'});
    const requests=[],errors=[];
    page.on('pageerror',e=>errors.push(e.message));
    page.on('console',m=>{
      if(m.type()!=='error')return;
      // Deliberate missing-file responses still produce browser diagnostics, not JS errors.
      if(m.location().url.includes('/hull/lod/') && m.text().includes('404'))return;
      errors.push(m.text());
    });
    await page.route('**/*',route=>{
      const url=new URL(route.request().url()),p=url.pathname;
      if(url.origin!=='http://lod.test')return route.abort();
      if(p==='/')return route.fulfill({contentType:'text/html',body:`<!doctype html><script type="importmap">{"imports":{"three":"/three/build/three.module.js","three/":"/three/"}}</script>`});
      if(p==='/favicon.ico')return route.fulfill({status:204});
      if(/^\/(three|src)\/[\w./-]+\.js$/.test(p))return route.fulfill({path:join(root,p.startsWith('/src/')?'Playtest':'Playtest/node_modules',p),contentType:'text/javascript'});
      const far=p.match(/^\/hull\/lod\/(\d\d)\.glb$/);
      if(far){
        requests.push(far[1]);
        if(!available.includes(far[1]))return route.fulfill({status:404});
        return route.fulfill({path:join(root,'Art/ShipLOD/Web',far[1]+'.glb')});
      }
      const match=p.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);
      if(!match)return route.abort();
      const [,kind,file]=match;
      const dir=kind==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('.json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
      return route.fulfill({path:join(root,dir,file)});
    });
    await page.goto('http://lod.test/');
    const report=await page.evaluate(async ({codes,scenario})=>{
      const {Shipyard}=await import('/src/assets.js'),T=await import('three');
      const r=new T.WebGLRenderer({antialias:true}),yard=new Shipyard(r),progress=[];
      const check=(ok,reason)=>{if(!ok)throw Error(reason);};
      check(typeof yard.hasLOD==='function' && !yard.hasLOD(2),'Missing or premature hasLOD');
      const notify=m=>progress.push(m);
      if(scenario==='legacy')await yard.load(notify);
      else await yard.load(notify,{lod:true});
      const count=progress.length;
      check(progress.every((line,i)=>line.includes(`• ${i+1} / ${count} `)),'progress count');
      const stats={},sheet=document.createElement('canvas');
      const width=280,height=210;
      sheet.width=width*codes.length;sheet.height=2*height;
      const ctx=sheet.getContext('2d');
      const scene=new T.Scene(),camera=new T.OrthographicCamera(-36,36,27,-27,1,200);
      scene.background=new T.Color(0x0c1625);scene.environment=yard.ibl.texture;scene.environmentIntensity=2.35;
      const sun=new T.DirectionalLight(0xfff4df,3);sun.position.set(40,80,-35);scene.add(sun);
      r.setSize(width,height);r.toneMapping=T.ACESFilmicToneMapping;
      for(const code of codes){
        const near=yard.clone(code);
        const meshes=model=>model.children.flatMap(p=>p.children);
        const triangles=model=>meshes(model).reduce((sum,p)=>sum+p.geometry.index.count/3,0);
        const sails=model=>meshes(model).filter(o=>/^(Curtain|Colours)_/.test(o.name)).map(o=>o.parent.name+'/'+o.name).sort().join();
        check(yard.hasLOD(+code)===yard.hasLOD(code),'numeric/string availability');
        stats[code]={near:triangles(near)};
        if(!yard.hasLOD(+code))continue;
        const far=yard.clone('lod/'+code),copy=yard.clone('lod/'+code);
        check(far.children.map(o=>o.name).join()==='Bow,Hull,Stern,Keel,Drive,ForeSail,AftSail','damage roots');
        check(sails(far)===sails(near),'curtains and flags');
        const maps=new Set();
        for(const o of meshes(far)){
          const m=o.material,b=copy.getObjectByName(o.name);
          check(o!==b && o.parent!==b.parent && o.geometry===b.geometry && m===b.material,'shared assets, independent pivots');
          check(o.castShadow && o.receiveShadow && m.userData.finished===m.userData.finish && m.side===T.FrontSide,'finish family and culling');
          check(m.customProgramCacheKey()==='earthshine-v2' && m.normalMap && m.roughnessMap && m.aoMap,'ordinary finish maps');
          const shader={uniforms:{},fragmentShader:T.ShaderLib.standard.fragmentShader};
          m.onBeforeCompile(shader,r);
          const u=shader.uniforms;
          check(u.terraDay.value===yard.tex.Earth && u.terraWeather.value===yard.tex.Clouds &&
                u.terraAxis.value!==u.weatherAxis.value && u.reflectionPower.value===1,'earth and cloud reflections');
          if(o.name.endsWith('_laminate') || /^(Curtain|Colours)_/.test(o.name)){
            check(m.map && !m.map.flipY && m.map.colorSpace===T.SRGBColorSpace && m.map!==yard.parts[m.userData.finish].base_glb,'lost embedded paint');
            maps.add(m.map);
          }
        }
        const bytes=[...maps].reduce((sum,m)=>sum+m.image.width*m.image.height*4,0);
        stats[code].far={triangles:triangles(far),draws:meshes(far).length,rgba8_base_bytes:bytes};
        if(scenario==='complete'){
          const center=new T.Box3().setFromObject(near).getCenter(new T.Vector3());
          camera.position.copy(center).add(new T.Vector3(86,28,-51));camera.lookAt(center);
          for(const [row,model] of [near,far].entries()){
            scene.add(model);r.render(scene,camera);scene.remove(model);
            const info=r.info.render,x=width*codes.indexOf(code),y=height*row;
            check(r.getContext().getError()===0 && info.triangles===triangles(model) && info.calls===meshes(model).length,'WebGL draw counts');
            ctx.drawImage(r.domElement,x,y);ctx.font='13px monospace';ctx.fillStyle=row?'#7fe1ce':'#f1e6cb';
            ctx.fillText(`${code} ${row?'far ':'near'}  ${info.triangles} tris / ${info.calls} draws`,x+14,y+height-10);
          }
        }
      }
      check(!yard.hasLOD(3),'unknown design');
      r.dispose();
      return {models:Object.keys(yard.models).sort(),count,stats,image:scenario==='complete'?sheet.toDataURL():undefined};
    },{codes,scenario});
    await page.close();
    assert.deepEqual(errors,[]);
    assert.deepEqual(requests.sort(),scenario==='legacy'?[]:codes);
    assert.deepEqual(report.models,[...codes,'Officer','Captain','Crew','Port','Market'].sort());
    for(const code of codes){
      const row=report.stats[code];
      assert.equal(row.near,specs[code].near.triangles);
      assert.equal(!!row.far,available.includes(code),scenario+' '+code);
      if(row.far)for(const [key,value] of Object.entries(row.far))assert.equal(value,specs[code].far[key],code+' '+key);
    }
    const {image,...summary}=report;
    if(image){
      mkdirSync(out,{recursive:true});
      writeFileSync(join(out,'hulls.png'),Buffer.from(image.split(',')[1],'base64'));
    }
    results[scenario]={requests,...summary};
    console.log(scenario,requests.length,'LOD requests,',available.length,'far designs, all near models OK');
  }
  writeFileSync(join(out,'flight.json'),JSON.stringify(results,null,2)+'\n');
} finally {
  await browser?.close();
  rmSync(scratch,{recursive:true,force:true});
}
