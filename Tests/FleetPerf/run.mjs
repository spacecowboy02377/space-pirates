import assert from 'node:assert/strict';
import {copyFileSync,existsSync,mkdirSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
import {dirname,join,relative} from 'node:path';
import {parseArgs} from 'node:util';
import {install} from './client.mjs';
import {assertMatch,compare,drift,expected,inspectField,stats} from './metrics.mjs';
import {fields,labels,markdown,summarize} from './report.mjs';
import {chromium,evidence,here,local,prepare,root,routeLocal,sha} from './site.mjs';
import {gunTape} from './tape.mjs';

const keys='stage source baseline name expect size levels frames rounds cycles near far lod-path';
const {values:args}=parseArgs({options:{...Object.fromEntries(keys.split(' ').map(k=>[k,{type:'string'}])),help:{type:'boolean'},check:{type:'boolean'}}});
if(args.help) {
  console.log(`node Tests/FleetPerf/run.mjs [--name=reference] [--source=Playtest/src] [--stage=Builds/Playtest]
  --stage=path alone uses that stage's actual flight.js; accepts a stage root or Flight directory.
  --source=path bundles that src directory in memory. --stage then supplies assets only.
  --baseline=Evidence/FleetPerf/reference replays its exact tape and compares compatible results.
  --expect=auto|full|lod --near=160 --far=350 --levels=Lean,High --size=1280x720
  --frames=120 (60..160 even) --rounds=2 (1..5) --cycles=5 (3..12)
  --lod-path='hull/far/{id}.glb' optional explicit source-only asset alias to Art/ShipLOD/Web.
  --check validates the selected build and options only (no browser or output). See README.md.`);
  process.exit();
}
const run=args.name??'run-'+new Date().toISOString().replace(/[:.]/g,'-');
assert(/^[A-Za-z0-9_-]{1,70}$/.test(run),'Use a simple fresh run name');
const out=join(evidence,run);
const baseline=args.baseline?local(evidence,local(root,args.baseline)):null;
const prior=baseline?JSON.parse(readFileSync(baseline.endsWith('.json')?baseline:join(baseline,'result.json'),'utf8')):null;
const previous=prior?.plan;
const levels=args.levels?args.levels.split(',').map(label=>labels.indexOf(label)):previous?.levels??[0,1];
assert(levels.length && levels.every(n=>n>=0&&n<=2) && new Set(levels).size===levels.length,'Expected unique Lean,High,Cinema levels');
const size=args.size??(previous?`${previous.width}x${previous.height}`:'1280x720');
assert(/^\d+x\d+$/.test(size),'Use WIDTHxHEIGHT');
const [width,height]=size.split('x').map(Number);
assert(width>=800&&height>=450&&width<=1280&&height<=720&&width*9===height*16,'Use 16:9, 800x450 to 1280x720');
function count(key,def,lo,hi) {
  const n=Number(args[key]??previous?.[key]??def);
  assert(Number.isInteger(n)&&n>=lo&&n<=hi,`--${key}: integer ${lo}..${hi}`);
  return n;
}
const plan={width,height,levels,frames:count('frames',120,60,160),warm:40,rounds:count('rounds',2,1,5),cycles:count('cycles',5,3,12)};
assert(plan.frames%2===0,'Use an even number of frames');
const expect=args.expect??(prior?'lod':'auto');
assert(['auto','full','lod'].includes(expect));
const opts={width,height,expect,near:count('near',160,105,300),far:count('far',350,310,500)};
const site=await prepare(args.stage??'Builds/Playtest',args.source??(args.stage?null:'Playtest/src'));
const report={schema:1,run,time:new Date().toISOString(),plan,expect,near:opts.near,far:opts.far,
  stage:relative(root,site.root),source:site.src?relative(root,site.src):null,alias:args['lod-path']??null,
  bundleSHA:sha(site.original),instrumentedSHA:sha(site.probe),probeSHA:sha(install.toString()),full:site.full,
  before:baseline?relative(root,baseline):null,errors:[],warnings:[],rows:[],lifecycle:[],metrics:{}};
if(prior) {
  assert.deepEqual(plan,prior.plan,'Baseline requires matching view, workload and quality plan');
  assert.deepEqual(site.full,prior.full,'The full-detail GLB triangle budgets changed');
  assert.equal(report.probeSHA,prior.probeSHA,'Instrumentation changed; retake baseline');
  assert.deepEqual(prior.errors,[],'Baseline had runtime errors');
  assert.deepEqual(prior.warnings,[],'Baseline was invalid; inspect its warnings');
}
if(args['lod-path']) assert(site.src&&/^[a-zA-Z0-9_./-]*\{id\}[a-zA-Z0-9_./-]*\.glb$/.test(args['lod-path']),'Use a source-only GLB alias with {id}');
if(args.check) {
  console.log(JSON.stringify({stage:report.stage,source:report.source,plan,expect,full:report.full,sha:report.bundleSHA},null,2));
  process.exit();
}
mkdirSync(evidence,{recursive:true});
mkdirSync(out); // Never overwrite evidence or a live build.
console.log('Evidence:',out);
const tape=join(out,'replay.tsv.gz');
if(prior) copyFileSync(local(evidence,join(baseline.endsWith('.json')?dirname(baseline):baseline,'replay.tsv.gz')),tape);
else gunTape(out,(plan.frames+plan.warm)/2,plan.cycles);
report.tapeSHA=sha(readFileSync(tape));
if(prior) assert.equal(report.tapeSHA,prior.tapeSHA,'Tape changed');
writeFileSync(join(out,'flight.original.js'),site.original);
const json=(file,data)=>writeFileSync(join(out,file),JSON.stringify(data,null,2)+'\n');
const warn=s=>{if(!report.warnings.includes(s)) {report.warnings.push(s);console.warn('WARNING:',s);}};
const tmp=join(out,'browser');
mkdirSync(tmp);
for(const key of ['TMPDIR','TMP','TEMP']) process.env[key]=tmp;
let browser,page,cdp;

async function checkpoint() {
  await cdp.send('HeapProfiler.collectGarbage');
  const [heap,dom,resources]=await Promise.all([cdp.send('Runtime.getHeapUsage'),cdp.send('Memory.getDOMCounters'),page.evaluate(()=>fleetBench.resources())]);
  assert(Number.isFinite(heap.usedSize)&&Number.isFinite(heap.backingStorageSize),'CDP lacks precise heap or backing storage counters');
  if(resources.contextLost) throw Error('WebGL context lost');
  return {...resources,heapMiB:heap.usedSize/1048576,backingMiB:heap.backingStorageSize/1048576,heap,dom};
}
function audit(probe,name,level,prefix) {
  probe.count=inspectField(probe,name,level,opts,site.full);
  for(const issue of probe.count.issues) warn(`${prefix}: ${issue}`);
  if(probe.glError) warn(`${prefix}: GL error ${probe.glError}`);
  return probe.count;
}
function checkEmpty(key,s) {
  if(s.craft || s.people || s.shots || s.scars || s.retainedRoots) warn(`${key}: actors or effects retained after reset`);
}
async function battle(name,level) {
  const key=`${labels[level]}-${name}`;
  const row={name,level,key,audits:[],windows:[]};
  const frames=[];
  for(let round=1;round<=plan.rounds;round++) {
    const pre=await page.evaluate(([name,l])=>fleetBench.warm(name,l),[name,level]);
    audit(pre,name,level,key);
    const warm=await checkpoint();
    const sample=await page.evaluate(name=>fleetBench.measure(name),name);
    if(sample.glError||sample.lost) throw Error(`${key}: WebGL error or lost context ${sample.glError}`);
    if(sample.frames.length!==plan.frames) throw Error('Incomplete capture');
    for(const f of sample.frames) {
      f.round=round;
      if(f.loaded!==expected(name,level)) warn(`${key}: culling during timing, ${f.loaded} attached`);
      if(f.people!==144||f.combat!==12||!f.shots||!f.calls||!f.triangles||f.frameMs<=0) warn(`${key}: inactive or invalid frame`);
    }
    if(sample.frames.at(-1).tick-sample.frames[0].tick!==plan.frames/2-1) warn(`${key}: tick sequence mismatch`);
    frames.push(...sample.frames);
    const live=await checkpoint();
    const post=await page.evaluate(image=>fleetBench.audit(image),round===1);
    audit(post,name,level,key);
    if(round===1) {
      writeFileSync(join(out,key+'.png'),Buffer.from(post.png,'base64'));
      if(name==='packed') await page.screenshot({path:join(out,key+'-hud.png')});
    }
    delete post.png;
    row.audits.push(pre,post);
    await page.evaluate(()=>fleetBench.leave());
    const empty=await checkpoint();
    checkEmpty(key,empty);
    const timing=summarize(sample.frames);
    row.windows.push({warm,live,empty,timing,disjoint:sample.disjoint});
    console.log(`${key} ${round}/${plan.rounds}: ${post.count.visible} visible, ${post.count.full} full + ${post.count.lod} LOD, p95 ${timing.frameMs.p95.toFixed(2)} ms, ${timing.triangles.p50} tris`);
  }
  row.timing=summarize(frames);
  row.live=row.windows.at(-1).live;
  report.rows.push(row);
  report.metrics[key]=fields(row);
  json(key+'.json',{frames});
}
async function churn(level) {
  const key=labels[level]+'-teardown',cycles=[];
  for(let i=0;i<plan.cycles;i++) {
    const cycle=await page.evaluate(([i,l])=>fleetBench.cycle(i,l),[i,level]);
    cycle.respawn=audit(cycle.probe,'packed',level,key);
    if(cycle.split!==12||cycle.replaced!==12) warn(`${key}: ${cycle.split} split, ${cycle.replaced} replaced`);
    cycle.after=await checkpoint();
    await page.evaluate(()=>fleetBench.leave());
    cycle.empty=await checkpoint();
    checkEmpty(key,cycle.empty);
    cycles.push(cycle);
  }
  const retained=drift(cycles);
  for(const issue of retained.issues) warn(`${key}: ${issue}`);
  report.lifecycle.push({level,cycles,retained});
  const {heapMiB,backingMiB,geometries,textures,programs}=cycles.at(-1).empty;
  report.metrics[key]={heapMiB,backingMiB,geometries,textures,programs,
    liveHeapMiB:cycles.at(-1).after.heapMiB,liveBackingMiB:cycles.at(-1).after.backingMiB,
    replaceP95:stats(cycles.map(c=>c.replaceMs)).p95};
  console.log(`${key}: ${cycles.length} cycles, Δ empty`,retained.delta);
}

try {
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--enable-webgl','--ignore-gpu-blocklist','--enable-precise-memory-info','--disable-gpu-shader-disk-cache',
      '--disable-renderer-backgrounding','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows',
      '--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND',
      '--mute-audio','--disable-audio-input','--autoplay-policy=no-user-gesture-required','--js-flags=--max-old-space-size=512',
      `--window-size=${width},${height}`]});
  report.browser=browser.version();
  const context=await browser.newContext({viewport:{width,height},deviceScaleFactor:1,permissions:[],offline:true,serviceWorkers:'block'});
  report.hashes=await routeLocal(context,site,tape,args['lod-path'],report.errors);
  await context.addInitScript(install,plan);
  page=await context.newPage();
  const error=msg=>{report.errors.push(String(msg).slice(0,500));console.error(msg);};
  page.on('pageerror',error);
  page.on('console',m=>{if(m.type()==='error')error(m.text());});
  page.on('websocket',()=>error('Unexpected transport attempt'));
  page.on('crash',()=>error('Renderer crashed'));
  cdp=await context.newCDPSession(page);
  await page.goto('https://fleet.invalid/',{timeout:15000});
  await page.click('#launch:enabled',{timeout:12000});
  await page.waitForFunction(()=>fleetBench.ready() || document.querySelector('#note.bad'),null,{timeout:90000});
  if(!await page.evaluate(()=>fleetBench.ready())) throw Error(await page.locator('#note').innerText());
  report.environment=await page.evaluate(()=>fleetBench.init());
  report.gpu=report.environment.renderer;
  if(/swiftshader|llvmpipe|software|basic render driver/i.test(report.gpu)) warn('Software rendering detected; not a hardware result');
  if(report.environment.dpr!==1) warn('DPR not 1');
  if(prior) assertMatch(prior,report);
  console.log('Renderer:',report.gpu);
  report.prepared=await checkpoint();
  for(const level of levels) {
    for(const name of ['packed','range']) await battle(name,level);
    await churn(level);
    json('progress.json',report);
  }
  if(report.errors.length) throw Error('Browser errors; see result.json');
  if(prior) {
    report.comparison=compare(prior,report);
    for(const issue of report.comparison.regressions) console.warn('REGRESSION:',issue);
  }
  if(report.warnings.length || report.comparison?.regressions.length) process.exitCode=2;
} catch(e) {
  report.errors.push(String(e.stack??e));
  if(page&&!page.isClosed()) await page.screenshot({path:join(out,'failure.png'),timeout:4000}).catch(()=>{});
  throw e;
} finally {
  await browser?.close();
  json('result.json',report);
  if(report.environment) writeFileSync(join(out,'report.md'),markdown(report));
  if(existsSync(join(out,'progress.json'))) rmSync(join(out,'progress.json'));
  rmSync(tmp,{recursive:true,force:true,maxRetries:3});
}
