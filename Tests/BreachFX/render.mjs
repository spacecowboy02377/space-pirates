// No HTTP server: intercept the private origin and fulfil only whitelisted art assets.
import assert from 'node:assert/strict';
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),study=join(root,'Tests/BreachFX/obj/study');
const out=join(root,'Evidence/BreachFX');mkdirSync(out,{recursive:true});
const rows=readFileSync(join(study,'states.jsonl'),'utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x));
const script=process.argv[2]==='--stage'?'stage-smoke':'studio';
const bundle=await build({absWorkingDir:root,entryPoints:[`Tests/BreachFX/${script}.js`],nodePaths:[join(root,'Playtest/node_modules')],bundle:true,write:false,platform:'browser',target:'chrome110',format:'esm'});
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio']});
try{
  const tab=await browser.newPage({viewport:{width:1280,height:720},serviceWorkers:'block'}),errors=[];
  tab.on('pageerror',e=>{console.error(e);errors.push(e.message);});
  tab.on('console',m=>{if(m.type()==='error'){console.error(m.text());errors.push(m.text());}});
  await tab.route('**/*',route=>{
    const u=new URL(route.request().url());if(u.hostname!=='breach.test')return route.abort();
    if(u.pathname==='/')return route.fulfill({contentType:'text/html',body:'<!DOCTYPE html><canvas></canvas><script type="module" src="/studio.js"></script>'});
    if(u.pathname==='/studio.js')return route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
    if(u.pathname==='/atlas.rgba')return route.fulfill({path:join(study,'atlas.rgba')});
    if(u.pathname==='/favicon.ico')return route.fulfill({status:204});
    const m=u.pathname.match(/^\/(surface|hull)\/(\w+\.(?:png|hdr|glb|json))$/);if(!m)return route.abort();
    const [,type,file]=m,dir=type==='surface'?'Unity/Assets/Resources/Surface':file.endsWith('json')?'Art/Fitout':/^\d/.test(file)?'Art/Shipyard/Web':'Art/Harbor/Web';
    return route.fulfill({path:join(root,dir,file)});
  });
  await tab.goto('http://breach.test/');
  const renderer=await tab.evaluate(()=>window.ready);console.log(renderer);assert.ok(renderer.hdr);
  const report={renderer,managed:'Unity managed vertices + procedural atlas replayed via WebGL, not a Unity player.',samples:[]};
  const only=process.argv.slice(2);
  if(only[0]==='--stage'){
    for(const row of rows.filter(r=>['hull-24','weave','inside','refilled','outside','restored'].includes(r.name))){
      const result=await tab.evaluate(row=>window.studyStage(row),row);
      assert.equal(result.gl,0);assert.equal(result.vertices>0,row.name!=='restored');
      const frame=Buffer.from(result.image.split(',')[1],'base64');assert.ok(frame.length>10000);
      writeFileSync(join(out,`stage-${row.name}.jpg`),frame);delete result.image;
      console.log(result);report.samples.push(result);
    }
    report.unloaded=await tab.evaluate(()=>window.unload());assert.ok(report.unloaded);
    delete report.managed;writeFileSync(join(out,'stage.json'),JSON.stringify(report,null,2));
  }
  if(only[0]==='--clip'){
    const stream=readFileSync(join(study,'motion.jsonl'),'utf8').trim().split(/\r?\n/);
    const encoder=spawn('ffmpeg',['-y','-loglevel','error','-framerate','30','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0',
      '-an','-c:v','libx264','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart',join(out,'BreachFX.mp4')],{stdio:['pipe','ignore','inherit']});
    const done=once(encoder,'close');let maxError=0;
    try{
      for(const line of stream){
        const row=JSON.parse(line),frame=await tab.evaluate(row=>window.motion(row),row);
        assert.equal(frame.gl,0);maxError=Math.max(maxError,frame.error);
        if(!encoder.stdin.write(Buffer.from(frame.image.split(',')[1],'base64')))await once(encoder.stdin,'drain');
      }
    }finally{encoder.stdin.end();assert.equal((await done)[0],0);}
    console.log(`${stream.length} WebGL frames, managed geometry max position/UV difference ${maxError}`);
    assert.ok(maxError<.003);report.samples.push({frames:stream.length,maxError});
    writeFileSync(join(out,'motion.json'),JSON.stringify(report,null,2));
  }
  for(const row of [...rows,{...rows[0],name:'lean'}]){
    if(only.length&&!only.includes(row.name)&&!(only.includes('latch')&&row.name==='weave'))continue;
    const result=await tab.evaluate(row=>window.study(row,row.name==='lean'?0:1),row);
    assert.equal(result.gl,0);assert.ok(result.before.tris>5000);
    assert.equal(result.flight.calls-result.before.calls,result.vertices?1:0);
    assert.equal(result.managed.calls,result.flight.calls);
    assert.equal(result.flight.tris-result.before.tris,result.vertices/2);
    for(const view of ['before','flight','managed']){
      const render=result[view],frame=Buffer.from(render.image.split(',')[1],'base64');
      assert.ok(frame.length>10000);writeFileSync(join(out,`${row.name}-${view}.png`),frame);delete render.image;
    }
    console.log(`${row.name}: ${result.vertices/4} quads, +${result.flight.calls-result.before.calls} call, position/UV error ${result.error}, atlas channel error ${result.maxChannelError}`);
    assert.ok(result.error<.002);assert.ok(result.maxChannelError<=1);report.samples.push(result);
  }
  assert.deepEqual(errors,[]);assert.ok(report.samples.length);
  if(!only.length)writeFileSync(join(out,'render.json'),JSON.stringify(report,null,2));
}finally{await browser.close();}
