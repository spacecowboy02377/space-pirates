// A private match in the packaged Flight client. Inputs: menu controls and keyboard only.
// No emulation of the game socket, script injection, clock control or state inspection.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {randomUUID} from 'node:crypto';
import {once} from 'node:events';
import {existsSync, mkdirSync, mkdtempSync, readdirSync, writeFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {isAbsolute, join, relative, resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {parseArgs} from 'node:util';
import {verify} from '../../Tests/Plunder/receipt.mjs';

const project = fileURLToPath(new URL('../../',import.meta.url));
const {values: args} = parseArgs({options:{
  exe:{type:'string',default:'Builds/Milestones/Flight-03/Builds/Playtest/SolarCutthroats.exe'},
  port:{type:'string',default:'39421'}
}});
const executable = resolve(project, args.exe);
const port = Number(args.port);
const allowed = n => Number.isInteger(n) && n >= 1024 && n <= 65535 && ![39175,39180].includes(n);
assert(allowed(port), 'Supply an unused, non-player loopback port');
assert(!isAbsolute(relative(project,executable)) && !relative(project,executable).startsWith('..') && /\.exe$/i.test(executable), 'Use a packaged Flight executable inside this project');
assert(existsSync(executable), `Missing ${executable}`);
const chrome = process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
assert(existsSync(chrome), 'Supply GAME_BROWSER for an installed Chromium');
const origin = `http://127.0.0.1:${port}`;
const root = join(project,'Evidence','Plunder');
mkdirSync(root,{recursive:true});
const dir = mkdtempSync(join(root,new Date().toISOString().replace(/[:.]/g,'-')+'-'));
const saves = join(dir,'saves');
mkdirSync(saves);
console.log('Evidence:',dir);
const code = randomUUID(); // New match-only secret. Never include it or a join form in evidence.
const run = {started:new Date().toISOString(), executable, origin, saves, viewport:{width:960,height:540},
  result:'FAIL', inputs:[], shots:[], errors:[], closed:false};
const start = performance.now();
const ms = () => Math.round(performance.now()-start);
const record = (who,input) => run.inputs.push({ms:ms(),who,input});
const flush = () => writeFileSync(join(dir,'match.json'),JSON.stringify(run,null,2)+'\n');
const players = {};
let browser, flight, exited;

async function unusedPort(requested=0) {
  const server = createServer();
  server.listen(requested,'127.0.0.1');
  await once(server,'listening');
  const n = server.address().port;
  await new Promise(done=>server.close(done));
  return n;
}
async function startFlight() {
  await unusedPort(port);
  flight = spawn(executable,['--no-browser','--port',String(port),'--saves',saves],
    {cwd:dir,windowsHide:true,stdio:['ignore','pipe','pipe']});
  run.pid = flight.pid;
  exited = new Promise(done=>{
    flight.once('exit',(status,signal)=>{run.exit={status,signal};done();});
    flight.once('error',e=>{run.errors.push(e.message);done();});
  });
  // Require the *child's* own bound-address announcement, never probe another session.
  let output='';
  await new Promise((ok,fail)=>{
    const timeout = setTimeout(()=>fail(new Error('Flight startup timed out: '+output)),30000);
    const finish = fn => {clearTimeout(timeout);fn();};
    for(const stream of [flight.stdout,flight.stderr]) stream.on('data',bytes=>{
      output=(output+bytes).slice(-1800);
      if(output.includes('SOLAR CUTTHROATS') && output.includes(origin)) finish(ok);
    });
    exited.then(()=>finish(()=>fail(new Error(`Flight stopped during startup: ${output}`))));
  });
  do {run.gamePort = await unusedPort();} while (!allowed(run.gamePort) || run.gamePort===port);
  browser = await chromium.launch({headless:true,executablePath:chrome,args:[
    '--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling',
    '--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows',
    '--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1',
    '--mute-audio','--disable-audio-output','--disable-audio-input'
  ]});
  run.browser = browser.version();
}
async function shutdown() {
  try {await browser?.close();} finally {
    if(flight && flight.pid && !run.exit) flight.kill();
    await exited;
    run.closed = Boolean(run.exit);
  }
}
// Read just visible HUD strings (including the selected ship number and the prize options).
async function hud(who) {
  return players[who].evaluate(()=>{
    const rows = {};
    for(const id of ['note','ownCode','ownName','berth','wallet','radio','health','target','dist',
      'detail','speeds','bearing','alarm','toast','radarcap','guide','log','meterText','readiness',
      'primary','secondary','sector','sheet','choices']) {
      const el = document.getElementById(id);
      if(el?.getClientRects().length) rows[id] = el.innerText.trim().replace(/\s+/g,' ');
    }
    return rows;
  });
}
async function shot(stage, ...names) {
  const list = names.length ? names : Object.keys(players);
  const shots = await Promise.all(list.map(async who=>{
    const file = `${stage}-${who}.png`;
    const view = {stage,who,file,ms:ms(),hud:await hud(who)};
    await players[who].screenshot({path:join(dir,file),timeout:12000});
    return view;
  }));
  run.shots.push(...shots);
  console.log(stage, shots.map(s=>`${s.who}: ${s.hud.wallet}, ${s.hud.alarm||s.hud.dist}`).join(' | '));
  flush();
}
async function see(who,id,re,timeout=10000) {
  try {
    await players[who].waitForFunction(([id,pattern])=>{
      const el=document.getElementById(id);
      return el?.getClientRects().length && new RegExp(pattern,'i').test(el.innerText.replace(/\s+/g,' '));
    },[id,re.source],{timeout,polling:75});
  } catch(err) {throw new Error(`${who}: expected #${id} ${re}; saw ${(await hud(who))[id]} (${err.message})`);}
}
async function key(who,k) {
  assert(!/^v$/i.test(k));
  record(who,k);
  await players[who].keyboard.press(k);
}
const both = (names,fn) => Promise.all(names.map(fn));
const racers = ['miner','captain'], raiders = ['captain','officer'];
async function click(who,keyName) {
  record(who,`Click ${keyName}`);
  await players[who].locator(`#choices button[data-key="${keyName}"]`).click();
}
async function launch(who,name,design,berth) {
  const page = players[who] = await browser.newPage({viewport:run.viewport, permissions:[], serviceWorkers:'block'});
  page.setDefaultTimeout(12000);
  page.on('pageerror',e=>run.errors.push(`${who}: ${e.message}`));
  page.on('console',m=>{if(m.type()==='error')run.errors.push(`${who}: ${m.text().slice(0,400)}`);});
  page.on('response',r=>{if(r.status()>=400)run.errors.push(`${who}: ${r.status()} ${r.url()}`);});
  await page.route('**/*',route=>new URL(route.request().url()).origin===origin ? route.continue() : route.abort());
  await page.goto(origin+'/');
  await page.waitForSelector('#launch:enabled');
  await page.click('#menu .sound');
  await see(who,'menu',/sound off/);
  await page.locator('#menu .quality').dblclick({delay:115});
  await see(who,'menu',/graphics · lean/);
  await page.click(`[data-design="${design}"]`);
  await page.click('[data-raid="0"]');
  const mode=who==='miner'?'host':'join';
  await page.click(`[data-mode="${mode}"]`);
  await page.fill('#callsign',name);
  await page.fill('#port',String(run.gamePort));
  await page.fill('#code',code);
  if(mode==='join') {
    await page.fill('#address','127.0.0.1');
    await page.selectOption('#join',berth ? '1' : '0');
    if(berth) await page.fill('#joinId',berth);
  }
  record(who,`Sound off; Lean; ${name}; hull ${design}; Free sail; ${mode} ${berth?'ship #'+berth:mode==='join'?'rival':'match'}; private ${run.gamePort}; launch`);
  await page.click('#launch');
  await page.waitForSelector('#game:not([hidden]), #menu:not([hidden]) #note.bad',{timeout:65000});
  assert(await page.isVisible('#game'),await page.innerText('#note'));
  await see(who,'berth',berth?/officer/:/captain.*helm/);
  await see(who,'health',new RegExp(name));
}
async function race() {
  await launch('miner','Cobalt',5);
  await launch('captain','Flint',10);
  const number = (await hud('captain')).ownCode.match(/#(\d+)/)[1];
  await launch('officer','Wren',2,number);
  await see('miner','radio',/2 LINK/);
  await see('officer','ownName',/Shearwater/);
  await key('officer','j');
  await see('officer','choices',/Flint/);
  await both(racers,async who=>{await key(who,'n');await see(who,'target',/^iron/);});
  assert.equal((await hud('captain')).target,(await hud('miner')).target);
  await shot('01-chart');
  await key('officer','j');
  // Start the two ships together. Each presses M independently on reaching mining speed.
  await both(racers,who=>key(who,'Enter'));
  await both(racers,who=>players[who].waitForFunction(()=>
    /pilot engaged/i.test(document.getElementById('radarcap').innerText) &&
    Number(document.getElementById('speeds').innerText.match(/([\d.]+) m\/s/i)?.[1])>12));
  await shot('02-race',...racers);
  await both(racers,async who=>{
    await players[who].waitForFunction(()=>parseInt(document.getElementById('dist').innerText)<53 &&
      Number(document.getElementById('speeds').innerText.match(/([\d.]+) m\/s/i)?.[1])<6,{},{timeout:20000,polling:65});
    await key(who,'m');
  });
  await see('miner','meterText',/extract iron/);
  await see('captain','toast',/claimed|occupied|another crew/);
  await shot('03-contested',...racers);
  await both(raiders,async who=>{await key(who,'t');await see(who,'target',/Silk Knife/);});
  await key('captain','k');
  await click('captain','area:4');
  await see('captain','sector',/ion drive/);
  await key('captain','k');
  // Give the lance a stern angle, using the displayed distance as the braking cue.
  const pirate = players.captain;
  record('captain','S down');await pirate.keyboard.down('s');
  try {await pirate.waitForFunction(()=>parseInt(document.getElementById('dist').innerText)>=51);}
  finally {record('captain','S up');await pirate.keyboard.up('s');}
  await key('captain','c');
  await key('officer','5');await see('officer','berth',/watch/);
  await key('officer','f');await see('captain','log',/marked/);
  await see('miner','wallet',/84 hold/,17000);
  await see('miner','log',/iron secured/);
  await shot('04-loaded');
}
async function capturePrize() {
  await key('captain','Space');
  await see('captain','detail',/disabled/,4500);
  await see('miner','alarm',/disabled/);
  await shot('05-disabled',...racers);
  if(parseInt((await hud('captain')).dist)>=63) {
    await key('captain','Enter');
    await players.captain.waitForFunction(()=>parseInt(document.getElementById('dist').innerText)<60);
  }
  await both(raiders,async who=>{await key(who,'b');await see(who,'berth',/boarding/);});
  await see('miner','alarm',/hostile aboard/);
  await shot('06-boarding');
  // Both sides fight: no voluntary yield. The boarding party targets the defending skipper.
  for(let round=0;round<6;round++) {
    if(/review terms/i.test((await hud('captain')).primary)) break;
    await both(['miner',...raiders],async who=>{
      if(/sidearm/i.test((await hud(who)).secondary)) await key(who,'f');
    });
    await players.captain.waitForTimeout(810); // normal sidearm recovery
  }
  await see('captain','primary',/review terms/);
  await see('miner','alarm',/colours struck/);
  await key('captain','Space');
  await see('captain','choices',/claim bounty/);
  await shot('07-terms',...racers);
  await click('captain','execute');
  await see('miner','alarm',/rescue skiff/);
  await both(raiders,who=>see(who,'wallet',/234 hold/));
  await see('captain','log',/bounty claimed/);
  await shot('08-prize');
  await key('captain','j'); // Close the automatically opened appointment panel, leave prize uncrewed.
}
async function bank() {
  await key('captain','p');
  await see('captain','target',/anchorage/);
  await players.captain.waitForFunction(()=>parseInt(document.getElementById('dist').innerText)<95,null,{timeout:25000});
  await see('captain','detail',/lockout/);
  await key('captain','o');await see('captain','toast',/port closed/);
  await shot('09-lockout','captain');
  await see('miner','berth',/captain.*helm/,12000);
  await see('captain','detail',/neutral port/,45000);
  await key('officer','o');await see('officer','toast',/captain/);
  await shot('10-refused');
  await key('captain','o');
  await both(raiders,async who=>{await see(who,'alarm',/serviced/);await see(who,'log',/\+117 cr/);});
  await both(raiders,async who=>{assert.doesNotMatch((await hud(who)).toast||'',/port closed|captain at helm|only the captain/i,who+' still sees a docking refusal after service');});
  await shot('11-paid');
  await key('captain','o');
  await both(raiders,who=>see(who,'log',/clear of anchorage/));
  await key('captain','o');
  await both(raiders,who=>see(who,'log',/\+0 cr/));
  await shot('12-redock');
}
try {
  await startFlight();
  await race();
  await capturePrize();
  await bank();
  run.receipt = verify(run);
  await key('miner','Escape');
  await players.miner.locator('#leave').click();record('miner','End hosted match');
  await both(Object.keys(players),who=>players[who].waitForSelector('#menu'));
  assert.deepEqual(run.errors,[]);
  run.result = 'PASS';
} catch(error) {
  run.failure = String(error.stack||error).replaceAll(code,'[private]');
  console.error(run.failure);
  for(const who of Object.keys(players)) {
    if(!await players[who].isVisible('#game').catch(()=>false)) continue;
    await shot('fault',who).catch(err=>run.errors.push(String(err)));
    console.error(who,await hud(who).catch(()=>null));
  }
  process.exitCode=1;
} finally {
  await shutdown();
  run.saveFiles=readdirSync(saves);
  run.elapsedMs=ms();
  if(!run.closed || run.errors.length || run.saveFiles.length) {run.result='FAIL';process.exitCode=1;}
  flush();
  console.log(run.result,JSON.stringify(run.receipt||run.errors), 'own host closed:',run.closed);
}
