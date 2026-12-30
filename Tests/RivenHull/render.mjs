// Serve current local art and private sources in memory, never start a server or a player.
import assert from 'node:assert/strict';
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {createInterface} from 'node:readline';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),name=process.argv[2];assert.match(name,/^[a-z0-9-]+$/);
const work=join(root,'Evidence/RivenHull',name),hits=JSON.parse(readFileSync(join(work,'hits.json')));
async function assemble(branch){
 const plugin={name:'private',setup(b){
  b.onResolve({filter:/trial-frame\.json$/},()=>({path:join(work,'trial-frame.json')}));
  b.onResolve({filter:/^\.\/riven\.js$/},()=>({path:join(root,'Playtest/src/riven.js')}));
  b.onLoad({filter:/[\\/]Playtest[\\/]src[\\/](ships|riven)\.js$/},args=>({contents:readFileSync(join(work,branch,'Playtest/src',args.path.split(/[\\/]/).at(-1)),'utf8'),loader:'js',resolveDir:join(root,'Playtest/src')}));
 }};
 return (await build({absWorkingDir:root,entryPoints:['Tests/RivenHull/studio.js'],plugins:[plugin],bundle:true,write:false,nodePaths:[join(root,'Playtest/node_modules')],target:'chrome110',format:'esm'})).outputFiles[0].text;
}
if(process.argv.includes('--bundle-only')){
 for(const version of ['base','trial']){
  const source=await assemble(version);assert(source.length>100000);console.log('Bundled',version,source.length,'chars; no browser');
 }
 process.exit(0);
}
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking','--disable-component-update']});
const ctx=await browser.newContext({offline:true,serviceWorkers:'block',viewport:{width:1440,height:810}});
const tab=await ctx.newPage(),errors=[];
let bundle,requests=[];
tab.on('pageerror',e=>{console.error(e);errors.push(e.message);});
tab.on('console',m=>{if(m.type()==='error'){console.error(m.text());errors.push(m.text());}});
await tab.route('**/*',async route=>{
 const u=new URL(route.request().url());if(u.hostname!=='riven.invalid'){errors.push(u.hostname);return route.abort();}
 requests.push(u.pathname);
 if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><style>*{margin:0}</style><canvas></canvas><script type="module" src="/probe.js"></script>'});
 if(u.pathname==='/probe.js')return route.fulfill({contentType:'text/javascript',body:bundle});
 if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
 const match=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);if(!match){errors.push(u.pathname);return route.abort();}
 const [,kind,file]=match,folder=kind==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
 return route.fulfill({path:join(root,folder,file)});
});
async function run(line){
 const [version,label,ids,views,mode]=line.trim().split(' ');assert(['base','trial'].includes(version));assert.match(label,/^[a-z0-9-]+$/);
 const out=join(work,label);mkdirSync(out);requests=[];
 bundle=await assemble(version);
 await tab.goto('https://riven.invalid/');const env=await tab.evaluate(()=>window.ready);console.log('renderer:',env);assert(env.hdr);
 const report={branch,env,requests,errors,rows:{}};
 for(const design of ids.split(',').map(Number))for(const view of views.split(',')){
  const key=String(design).padStart(2,'0')+'-'+view;assert.match(key,/^\d\d-[a-z]+$/);
  const pose=mode==='pose'?JSON.parse(readFileSync(join(work,branch+'-managed.json'))).rows.find(o=>o.design===design).pose:null;
  const {image,error,...stats}=await tab.evaluate(p=>window.study(p),{design,hit:hits[design],view,pose});assert.equal(error,0);assert(stats.geometry>100000);
  const png=Buffer.from(image.split(',')[1],'base64');assert(png.length>20000);
  writeFileSync(join(out,key+'.png'),png);report.rows[key]={...stats,managedPose:!!pose};
  if(view==='quarter'&&design===24)await tab.screenshot({path:join(out,'compositor.png')});
  console.log(label,key,stats.insert,stats.drawn);
 }
 assert.deepEqual(errors,[]);writeFileSync(join(out,'render.json'),JSON.stringify(report,null,2)+'\n');console.log('COMPLETE',label,Object.keys(report.rows).length);
}
try{
 if(process.argv.includes('--interactive')){
  console.log('READY: branch label ids views [pose]  |  exit');
  for await(const line of createInterface({input:process.stdin,crlfDelay:Infinity})){if(line.trim()==='exit')break;try{await run(line);}catch(e){console.error(e);errors.length=0;}}
 }else{
  const ids='02,05,10,24';for(const version of ['base','trial']){
   await run(`${version} ${version}-web ${ids} clean,open,seal,quarter,bow,front,rear,stern,rake,wide,broad`);
   await run(`${version} ${version}-pose ${ids} quarter,bow,front,rear,stern pose`);
   await run(`${version} ${version}-motion ${ids} break,drift`);
   if(version==='trial')await run('trial masks '+ids+' masks');
  }
 }
}finally{await browser.close();if(process.argv.includes('--interactive'))process.stdin.unref?.();}