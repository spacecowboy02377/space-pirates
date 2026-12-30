// Isolated Stage-J launcher. No fallback to a running server or another build.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createHash,randomUUID} from 'node:crypto';
import {once} from 'node:events';
import {mkdirSync,mkdtempSync,readFileSync,writeFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

const root=fileURLToPath(new URL('../../',import.meta.url));
const stage=join(root,'Evidence/Builds/Stage-J');
const exe=join(stage,'SolarCutthroats.exe');
const ip='127.0.0.1', port=39452, url=`http://${ip}:${port}`;
const viewport={width:1280,height:800};

async function available(n=0) {
  const probe=createServer();
  probe.listen(n,ip);await once(probe,'listening');
  const selected=probe.address().port;
  await new Promise(done=>probe.close(done));
  return selected;
}
function ready(child) {
  return new Promise((resolve,reject)=>{
    const timeout=setTimeout(()=>reject(Error('No Stage-J startup banner within 20 seconds')),20000);
    let output='';
    child.stdout.on('data',chunk=>{
      output+=chunk;
      if(output.includes(`SOLAR CUTTHROATS   /   ${url}`)){clearTimeout(timeout);resolve();}
    });
    child.once('error',e=>{clearTimeout(timeout);reject(e);});
    child.once('exit',code=>{clearTimeout(timeout);reject(Error(`Stage-J exited ${code}: ${output}`));});
  });
}
async function stop(child) {
  if(!child?.pid||child.exitCode!==null||child.signalCode!==null)return;
  const exited=once(child,'exit');child.kill();await exited;
  console.log('Stopped Stage-J child',child.pid);
}

export async function trial(chromium,test) {
  const evidence=join(root,'Evidence/Bilge');mkdirSync(evidence,{recursive:true});
  const dir=mkdtempSync(join(evidence,'run-'));
  const saves=join(dir,'Saves');mkdirSync(saves);
  const args=['--no-browser','--port',String(port),'--saves',saves.replaceAll('\\','/')];
  const report={started:new Date().toISOString(),exe,args,url,viewport,graphics:'Lean',sound:'off',
    hashes:{},clients:[],checkpoints:[],timings:[],screenshots:[],errors:[],passed:false};
  console.log('Evidence:',dir);
  let browser,child,privatePort;
  const code=randomUUID();
  async function shot(p,name) {
    const file=name+'.png', bytes=await p.screenshot({path:join(dir,file),timeout:12000});
    assert.deepEqual([bytes.readUInt32BE(16),bytes.readUInt32BE(20)],[viewport.width,viewport.height]);
    report.screenshots.push(file);
  }
  async function client(mode) {
    const rival=mode==='join', design=rival?2:24;
    report.phase='Launch '+mode;
    const p=await browser.newPage({viewport,serviceWorkers:'block',permissions:[]});
    p.setDefaultTimeout(11000);
    const error=msg=>report.errors.push(`${mode}: ${msg}`);
    p.on('pageerror',e=>error(e.message));
    p.on('console',m=>{if(m.type()==='error')error(m.text().slice(0,300));});
    p.on('response',r=>{if(!r.ok())error(`${r.status()} ${r.url()}`);});
    await p.route('**/*',r=>{
      if(new URL(r.request().url()).origin===url)return r.continue();
      error('Blocked non-local request');return r.abort();
    });
    await p.goto(url);await p.waitForSelector('#launch:enabled');
    await p.click('#menu .sound');await p.locator('#menu .quality').dblclick({delay:110});
    assert.match(await p.innerText('#menu .quality'),/Lean/i);
    assert.match(await p.innerText('#menu .sound'),/Sound off/i);
    await p.click(`[data-design="${design}"]`);await p.click('[data-raid="0"]');await p.click('[data-count="-1"]');
    assert.equal(await p.innerText('#count'),'3 / 12');
    await p.click(`[data-mode="${mode}"]`);await p.fill('#callsign',rival?'Flint':'Mica');
    if(mode!=='solo'){
      await p.fill('#port',String(privatePort));await p.fill('#code',code);
      if(rival){await p.fill('#address',ip);await p.selectOption('#join','0');}
    }
    await p.click('#launch');await p.locator('#game:visible, #note.bad:visible').first().waitFor({timeout:65000});
    assert(await p.isVisible('#game'),await p.innerText('#note'));
    await p.locator('#berth').filter({hasText:/Captain.*Helm/i}).waitFor();
    assert.match(await p.innerText('#ownName'),rival?/Keelwing/i:/Secondhand Ghost/i);
    report.clients.push({mode,design});return p;
  }
  try {
    for(const file of ['SolarCutthroats.exe','SolarCutthroats.dll','Flight/flight.js'])
      report.hashes[file]=createHash('sha256').update(readFileSync(join(stage,file))).digest('hex');
    await available(port);
    child=spawn(exe,args,{cwd:root,windowsHide:true,stdio:['ignore','pipe','inherit']});
    await ready(child);report.pid=child.pid;privatePort=await available();
    browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-timer-throttling',
        '--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--disable-background-networking',
        '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']});
    report.browser=browser.version();
    await test({client,shot,report});assert.deepEqual(report.errors,[],'Browser errors');
    report.passed=true;
  } catch(e) {
    report.errors.push(e.stack||String(e));
    for(const [i,p] of (browser?.contexts()||[]).flatMap(c=>c.pages()).entries()){
      if(await p.isVisible('#game').catch(()=>false))await shot(p,'fault-'+i).catch(err=>report.errors.push(err.message));
    }
    throw e;
  } finally {
    try {await browser?.close();} finally {
      await stop(child);report.finished=new Date().toISOString();
      writeFileSync(join(dir,'bilge.json'),JSON.stringify(report,null,2)+'\n');
    }
  }
  console.log('PASS crawlway',report.timings.map(t=>`${t.label}: ${t.actual}s`).join(' | '),dir);
}
