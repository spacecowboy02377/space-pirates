// In-memory bundle + Playwright fulfilment only. No game host, saves or network.
import assert from 'node:assert/strict';
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/Wreckage');
const temp=join(root,'Tests/Wreckage/obj/browser');mkdirSync(temp,{recursive:true});
process.env.TMP=process.env.TEMP=process.env.TMPDIR=temp;
const bundle=await build({absWorkingDir:root,entryPoints:['Tests/Wreckage/studio.js'],nodePaths:[join(root,'Playtest/node_modules')],
  bundle:true,write:false,platform:'browser',target:'chrome110',format:'esm'});
const rows=readFileSync(join(out,'trace.jsonl'),'utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
const frames=design=>rows.filter(x=>x.ships[0].design===design&&x.h.ship===x.ships[0].id&&x.ships[0].mode!==4);
const chrome=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  headless:true,args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking']});
try{
  const tab=await chrome.newPage({viewport:{width:1440,height:810},serviceWorkers:'block'});
  const errors=[],report=[];
  tab.on('pageerror',e=>{console.error(e);errors.push(e.message);});
  tab.on('console',m=>{if(m.type()==='error'){console.error(m.text());errors.push(m.text());}});
  await tab.route('**/*',async route=>{
    const u=new URL(route.request().url());if(u.hostname!=='wreckage.test')return route.abort();
    if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><canvas></canvas><script type="module" src="/test.js"></script>'});
    if(u.pathname==='/test.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
    if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
    const match=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);
    if(!match)return route.abort();
    const [,type,file]=match;
    const dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
    return route.fulfill({path:join(root,dir,file)});
  });
  await tab.goto('http://wreckage.test/');const info=await tab.evaluate(()=>window.ready);console.log(info);
  const studies=[
    ['24-break',24,29,[52,13,-21],[0,7,1],46,1],
    ['24-close',24,36,[26,3,-6],[9,0,7],34,1],
    ['24-cooling',24,76,[58,12,-19],[0,7,3],46,1],
    ['24-clear',24,137,[64,10,-18],[0,6,3],49,1],
    ['02-break',2,19,[54,10,-19],[0,5.5,2],46,1],
    ['05-break',5,42,[54,12,-12],[0,7.9,1],45,0],
    ['10-break',10,35,[59,9,-11],[0,4.5,3],46,1],
    ['24-disabled',24,-1,[52,13,-21],[0,7,1],46,1],
    ['24-air',24,-2,[52,13,-21],[0,7,1],46,1]
  ];
  const requested=process.argv.slice(2);
  for(const [name,design,t,eye,focus,fov,level] of studies){
    if(requested.length&&!requested.includes(name))continue;
    const trace=t===-2?rows.filter(w=>w.ships[0].design===design&&w.ships[0].mode===4):frames(design).slice(0,t+3);
    assert.equal(trace.length,t+3);
    await tab.evaluate(({trace,level})=>{window.start(trace[0],level);for(const row of trace)window.advance(row);},{trace,level});
    const pair=[];
    for(const enabled of [false,true]){
      const {image,...stats}=await tab.evaluate(args=>window.image(...args),[eye,focus,fov,false,enabled]);
      assert.equal(stats.error,0);assert.equal(stats.sections,7);assert.ok(stats.tris>100000);assert.equal(stats.quality,level);
      const frame=Buffer.from(image.split(',')[1],'base64');assert.ok(frame.length>10000);
      if(enabled||name==='24-break'||name==='24-close'||name==='24-clear')writeFileSync(join(out,name+(enabled?'':'-stock')+'.png'),frame);
      pair.push(stats);
    }
    const [stock,full]=pair;const extra=full.calls-stock.calls;
    assert.equal(extra,t>=0&&t<132?1:0);assert.equal(full.tris-stock.tris,full.extraIndices/3);
    assert.equal(stock.sparks,full.sparks);
    if(t>=0&&t<50)assert.ok(full.sparks>0);
    const mode=trace.at(-1).ships[0].mode;
    report.push({name,design,mode,age:t<0?null:t/30,stock,full,extra});console.log(name,full.calls,'calls; extra',extra,full.extraIndices/3,'triangles');
  }
  if(requested.includes('--clip')){
    const trace=frames(24).slice(0,152);
    const prelude=readFileSync(join(out,'approach.jsonl'),'utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
    trace.unshift(...prelude);
    await tab.evaluate(sample=>window.start(sample,1,true),trace[0]);
    const encoder=spawn('ffmpeg',['-y','-loglevel','error','-framerate','30','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0',
      '-an','-c:v','libx264','-threads','4','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart',join(out,'24-split.mp4')],{stdio:['pipe','ignore','inherit']});
    const done=once(encoder,'close');
    try{
      for(const [i,row] of trace.entries()){
        const frame=await tab.evaluate(({progress,row})=>{
          window.advance(row);const move=.5-.5*Math.cos(Math.PI*progress);
          return window.image([51+13*move,12-2*move,-24+6*move],[0,7,1+2*move],46+3*move,true);
        },{progress:i/(trace.length-1),row});assert.equal(frame.error,0);
        if(!encoder.stdin.write(Buffer.from(frame.image.split(',')[1],'base64')))await once(encoder.stdin,'drain');
      }
    }finally{encoder.stdin.end();assert.equal((await done)[0],0);}
    console.log(`${trace.length} WebGL frames, stock effects + wreckage, no audio`);
  }
  assert.deepEqual(errors,[]);assert.ok(report.length||requested.includes('--clip'));
  if(!requested.length)writeFileSync(join(out,'webgl.json'),JSON.stringify({info,errors,report},null,2)+'\n');
}finally{await chrome.close();}
