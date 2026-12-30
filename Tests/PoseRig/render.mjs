// A single muted, offline WebGL canvas. No server, CLI build or game profile.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {mkdtempSync, rmSync, writeFileSync} from 'node:fs';
import {join,resolve,sep} from 'node:path';
import {fileURLToPath} from 'node:url';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url)), out=join(root,'Evidence/PoseRig');
const scratch=mkdtempSync(join(out,'.proof-'));
process.env.TMP=process.env.TEMP=process.env.TMPDIR=scratch;
const errors=[],results=[];
const save=(name,png,folder=out)=>writeFileSync(join(folder,name+'.png'),Buffer.from(png.split(',')[1],'base64'));
let browser;
try {
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||process.env.CHROME_BIN||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    headless:true,args:['--mute-audio','--disable-background-networking','--disable-component-update',
      '--host-resolver-rules=MAP * ~NOTFOUND','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-sync']});
  const page=await browser.newPage({viewport:{width:896,height:504},offline:true,serviceWorkers:'block'});
  page.on('pageerror',e=>{errors.push(e.message);console.error(e);});
  page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text());}});
  await page.route('**/*',route=>{
    const url=new URL(route.request().url());
    if(url.origin!=='http://pose.invalid')return route.abort();
    if(url.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!doctype html><script type="importmap">{"imports":{"three":"/three/build/three.module.js","three/":"/three/"}}</script>'});
    const [,key,...rest]=url.pathname.split('/');
    const dir={three:'Playtest/node_modules/three',src:'Playtest/src',fit:'Art/Fitout',glb:'Art/Harbor/Web',
      hbr:'Unity/Assets/Resources/Harbor',test:'Tests/PoseRig',proof:'Evidence/PoseRig'}[key];
    if(!dir)return route.abort();
    const base=resolve(root,dir),path=resolve(base,...rest);
    if(!path.startsWith(base+sep))return route.abort();
    return route.fulfill({path,contentType:/\.m?js$/.test(path)?'text/javascript':'application/octet-stream'});
  });
  await page.goto('http://pose.invalid/');
  console.log(await page.evaluate(async()=>{window.studio=await import('/test/studio.mjs');return window.studio.init();}));
  for(const variant of ['Flight','Managed'])for(const name of ['Crew','Officer','Captain']){
    await page.evaluate(([variant,name])=>window.studio.prepare(variant,name),[variant,name]);
    const poses={30:'right',43:'left',90:'ready',95:'cut',123:'shot',155:'rest'};
    for (const [frame,label] of Object.entries(poses)) {
      if(label==='shot' && name==='Crew')continue;
      const {png,plain,close,...sample}=await page.evaluate(i=>window.studio.pose(i),+frame);
      const id=`${variant}-${name}-${label}`;
      results.push({id,...sample});
      assert.equal(sample.deltaCalls,0);assert.equal(sample.deltaTriangles,0);
      assert.equal(sample.error,0);assert.equal(sample.active,label!=='rest');
      if(label!=='rest')assert.ok(sample.changed>100,`${id} has only ${sample.changed} changed pixels`);
      else assert.equal(sample.changed,0);
      save(id,png,scratch);save(id+'-bind',plain,scratch);save(id+'-inspect',close,scratch);
      if(name==='Captain' && ['cut','shot'].includes(label))save(id,png);
    }
    const cleanup=await page.evaluate(()=>window.studio.cleanup());
    assert.equal(cleanup.geometries,0);assert.equal(cleanup.textures,0);
    console.log(variant,name,'skin and trail release OK, changed pixels',results.filter(r=>r.id.startsWith(`${variant}-${name}-`)).map(s=>s.changed));
  }
  await page.evaluate(()=>window.studio.prepare('Flight','Captain'));
  for(let i=0;i<172;i+=2){
    const png=await page.evaluate(frame=>window.studio.play(frame),i);
    save('seq-'+String(i).padStart(3,'0'),png,scratch);
  }
  const final=await page.evaluate(()=>window.studio.cleanup());
  assert.deepEqual(final,{geometries:0,textures:0});assert.deepEqual(errors,[]);
  writeFileSync(join(out,'pixels.json'),JSON.stringify({results,final,errors},null,2)+'\n');
  execFileSync('python',['-B',join(root,'Tools/PoseRig/sheet.py'),scratch,out],{stdio:'inherit'});
} finally {
  await browser?.close();rmSync(scratch,{recursive:true,force:true,maxRetries:5});
}
