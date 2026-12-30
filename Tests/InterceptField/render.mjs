// In-memory bundle + route fulfilment only. No HTTP listener or game process.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),obj=join(root,'Tests/InterceptField/obj');
const evidence=join(root,'Evidence/InterceptField');mkdirSync(evidence,{recursive:true});
const rows=readFileSync(join(obj,'study.jsonl'),'utf8').trim().split(/\r?\n/).map(JSON.parse);
const hit=rows.find(({w})=>w.events.some(e=>e.kind==='flare'&&e.text==='Shot deflected'))?.phase;
assert.ok(hit>0);
const bundle=await build({absWorkingDir:root,entryPoints:['Tests/InterceptField/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],
  bundle:true,write:false,platform:'browser',format:'esm',target:'chrome110'});
const chrome=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
  args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND']});
try{
  const tab=await chrome.newPage({viewport:{width:1440,height:810},serviceWorkers:'block'}),errors=[];
  tab.on('pageerror',e=>{errors.push(e.message);console.error(e);});
  tab.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text());}});
  await tab.route('**/*',route=>{
    const u=new URL(route.request().url());
    if(u.origin!=='http://interception.test')return route.abort();
    if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><canvas></canvas><script type="module" src="studio.js"></script>'});
    if(u.pathname==='/studio.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
    if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
    const match=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);
    if(!match)return route.abort();
    const [,type,file]=match;
    const dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
    return route.fulfill({path:join(root,dir,file)});
  });
  await tab.goto('http://interception.test/');const renderer=await tab.evaluate(()=>window.ready);console.log(renderer);
  const studies=[
    ['idle',-2],['grace',-1],['deploy',4],['armed',17],['incoming',hit-2],['contact',hit+3],['flecks',hit+8],['cooldown',116],
    ['detail',hit+4,'impact'],['lookout',hit+3,'watch'],['battery',hit+3,'gun'],
    ['02-helm',17,'helm','all',2],['05-helm',17,'helm','all',5],['10-helm',17,'helm','all',10],['24-lean',hit+3,'helm','all',24,0],
    ['base-grace',-1,'orbit','none'],['base-deploy',4,'orbit','none'],['base-armed',17,'orbit','none'],['base-contact',hit+3,'orbit','screen'],
    ['base-flecks',hit+8,'orbit','screen'],['base-detail',hit+4,'impact','screen'],['base-lookout',hit+3,'watch','none'],['base-battery',hit+3,'gun','none'],['base-cooldown',116,'orbit','none']
  ];
  const requested=process.argv.slice(2),report={renderer,hit,frames:{}};
  async function frame(args){
    const result=await tab.evaluate(args=>window.render(args),args);
    assert.equal(result.error,0);assert.ok(result.tris>100000);const pixels=Buffer.from(result.image.split(',')[1],'base64');
    assert.ok(pixels.length>10000);delete result.image;return {pixels,result};
  }
  if(requested.includes('--clip')){
    const ff=spawn('ffmpeg',['-y','-loglevel','error','-framerate','30','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0','-an','-c:v','libx264','-threads','3','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart',join(evidence,'interception.mp4')],{stdio:['pipe','ignore','inherit']});
    const done=once(ff,'close');let n=0;
    try{
      for(const row of rows){
        if(row.phase<0)continue;
        const {pixels}=await frame({row,clip:true});
        if(!ff.stdin.write(pixels))await once(ff.stdin,'drain');n++;
      }
    }finally{ff.stdin.end();assert.equal((await done)[0],0);}
    console.log(`${n} WebGL frames from real World.Act commands, 30 fps`);
  }else{
    for(const [name,phase,view='orbit',layer='all',design,level=1] of studies){
      if(requested.length&&!requested.includes(name))continue;
      const row=rows.find(x=>x.phase===phase);
      const {pixels,result}=await frame({row,view,layer,design,level});
      writeFileSync(join(name.startsWith('base-')?obj:evidence,name+'.png'),pixels);
      report.frames[name]={phase,view,layer,level,...result};console.log(`${name}: ${result.count} FX vertices, ${result.tris} triangles, ${result.calls} calls`);
    }
    assert.ok(Object.keys(report.frames).length);
    if(!requested.length)writeFileSync(join(evidence,'frames.json'),JSON.stringify(report,null,2)+'\n');
  }
  assert.deepEqual(errors,[]);
}finally{await chrome.close();}
