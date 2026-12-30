// Disposable headless context. All application requests are fulfilled from
// local source/art or blocked before transport. No server, live game or saves.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const args=process.argv.slice(2);
assert.ok(!args.length||args.length===1&&args[0]==='--probe','usage: render.mjs [--probe]');
const probeOnly=args.includes('--probe');
const root=fileURLToPath(new URL('../../',import.meta.url));
const out=join(root,'Evidence/Slipstream'),obj=join(root,'Tests/Slipstream/obj');
mkdirSync(out,{recursive:true});
const rows=readFileSync(join(obj,'trace.jsonl'),'utf8').trim().split(/\r?\n/).map(JSON.parse);
const row=rows.find(x=>x.w.ships[0].design===2&&x.w.frame===240);
assert.ok(row?.pairs.length,'run the managed trace first');
const bundle=await build({absWorkingDir:root,entryPoints:['Tools/Slipstream/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],
 bundle:true,write:false,platform:'browser',format:'iife',target:'chrome110'});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=obj;
const backend=probeOnly?['--disable-gpu','--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader']:['--enable-webgl','--ignore-gpu-blocklist'];
const chrome=await chromium.launch({headless:true,timeout:20000,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:[...backend,'--disable-gpu-shader-disk-cache','--disable-background-networking','--disable-component-update','--disable-sync','--host-resolver-rules=MAP * ~NOTFOUND']});
try{
 const page=await chrome.newPage({viewport:probeOnly?{width:480,height:270}:{width:1440,height:810},serviceWorkers:'block'}),errors=[];
 page.on('pageerror',e=>{errors.push(e.message);console.error(e.message);});
 page.on('console',m=>{if(m.type()==='error'){console.error(m.text());errors.push(m.text());}});
 await page.route('**/*',route=>{
  const u=new URL(route.request().url());
  if(u.origin!=='https://slipstream.invalid')return route.abort();
  if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!doctype html><canvas></canvas>'});
  if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
  if(probeOnly)return route.abort();
  const match=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:glb|json|hdr|png))$/);
  if(!match)return route.abort();
  const [,type,file]=match,dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('.json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
  return route.fulfill({path:join(root,dir,file)});
 });
 await page.goto('https://slipstream.invalid/');await page.addScriptTag({content:bundle.outputFiles[0].text});
 const {image,base,report}=await page.evaluate(({row,probeOnly})=>window.study(row,probeOnly),{row,probeOnly});
 console.log(JSON.stringify(report,null,2));
 assert.deepEqual(errors,[]);assert.equal(report.error,0);assert.equal(report.calls,1);assert.equal(report.triangles,144);
 const {open,aim,lens,aimFade,lensFade}=report.probePeak;
 assert.ok(open>10,`open probe too faint: ${open}/255`);assert.equal(aim,0);assert.equal(lens,0);
 assert.ok(aimFade>0&&aimFade<open&&lensFade>0&&lensFade<open,'aim and lens must fade, not pop');
 if(!probeOnly){
  assert.ok(report.sceneTriangles>100000&&report.changed<report.width*report.height*.002&&report.legible>8&&report.peak>30);
  assert.equal(report.center,0);
  writeFileSync(join(obj,'base.png'),Buffer.from(base.split(',')[1],'base64'));
  writeFileSync(join(out,'helm.png'),Buffer.from(image.split(',')[1],'base64'));
  writeFileSync(join(out,'webgl.json'),JSON.stringify(report,null,2)+'\n');
 }
}finally{await chrome.close();}
