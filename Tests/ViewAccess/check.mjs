// node Tests/ViewAccess/check.mjs --flight03 [--loss] [--shots]
// or supply an isolated http://127.0.0.1:PORT/ instead of --flight03. Docking writes a save.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {writeFileSync} from 'node:fs';
import {open} from './player.mjs';
import {inspect} from './layout.mjs';
import {occlusions,screenContrast} from './metrics.mjs';

const sizes = [[800,520], [1280,720], [2560,1080]];
const photos = {gun:1280,boarding:2560,'repair-chart':800};
const require = createRequire(new URL('../../Playtest/package.json', import.meta.url));

export function staleTip({toast,guide,primary,secondary}) {
  return (/O dock\b/i.test(toast?.label) && /O undock\b/i.test(guide?.label)) ||
    (/Space lance/i.test(toast?.label) && /cannon/i.test(primary?.label)) ||
    (/F volley/i.test(toast?.label) && /next round/i.test(secondary?.label));
}

export async function run({page:p,folder,info}, {shots=false,loss=false}={}) {
  const record = {...info, started:new Date().toISOString(),loss,shots,frames:[],actions:[],complete:false};
  const save = () => writeFileSync(resolve(folder,'layout.json'),JSON.stringify(record,null,2)+'\n');
  const key = k => p.keyboard.press(k);
  const cmd = id => p.locator(`#hud button[data-key="${id}"]`).first().click();
  const see = (sel,re,timeout=7500) => p.locator(sel).filter({hasText:re}).first().waitFor({timeout});
  const gone = sel => p.locator(sel).waitFor({state:'hidden'});
  const resize = async ([width,height]) => {
    await p.setViewportSize({width,height});
    await p.mouse.move(1,1);
    await p.evaluate(async()=>{ await document.fonts.ready; await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))); });
  };
  const action = (name, details={}) => record.actions.push({name,...details});
  async function frame(stage, size) {
    const f = {stage,...await p.evaluate(inspect)};
    assert.deepEqual([f.width,f.height],size, 'Viewport did not settle');
    assert.ok(f.buttons.length>0 && (f.modal==='pause' || f.text.berth), `HUD not visible: ${stage}`);
    f.flags.push(...occlusions(f));
    if (staleTip(f.text)) f.flags.push({what:'stale-launch-tip',id:'toast'});
    if (shots && photos[stage]===f.width) {
      const {PNG} = require('playwright-core/lib/utilsBundle');
      f.photo=`${stage}-${f.width}.png`;
      const png=PNG.sync.read(await p.screenshot({path:resolve(folder,f.photo),timeout:15000}));
      assert.deepEqual([png.width,png.height],size);
      f.contrast=screenContrast(f.text,png);
    }
    const compact = f.buttons.filter(b=>Math.min(b.width,b.height)<24);
    f.advisories={smallButtons:compact.length,noPointerOptions:!f.modal && !f.buttons.some(b=>b.id==='pauseToggle'),
      under10px:Object.keys(f.text).filter(k=>f.text[k].px<10),
      contrastReview:Object.keys(f.contrast||{}).filter(k=>f.contrast[k].ratio<4.5)};
    record.frames.push(f);
    return f;
  }
  async function across(stage, check=()=>{}) {
    for (const size of sizes) {
      await resize(size);
      await check(await frame(stage,size));
    }
    console.log(stage,record.frames.slice(-sizes.length).map(f=>`${f.width}:${f.buttons.length} buttons/${f.flags.length} findings`).join('  '));
    save();
  }
  async function start(raid) {
    await resize(sizes[0]);
    await p.click('[data-mode="solo"]');
    await p.click('[data-design="24"]');
    await p.click(`[data-raid="${Number(raid)}"]`);
    await p.click('#launch');
    await p.waitForSelector('#game:visible, #note.bad:visible',{timeout:65000});
    assert(await p.isVisible('#game'),await p.innerText('#note'));
    await see('#berth',/helm/i);
    await see('#ownName',/Secondhand Ghost/i);
    await p.waitForFunction(()=>Number(document.getElementById('sky').dataset.craft)>0);
    await see('#target',raid?/Keelwing/i:/Iron|Gold/i);
    action('launch',{raid});
  }
  async function leave() {
    await key('Escape'); await p.click('#leave'); await p.waitForSelector('#launch:enabled');
  }
  async function testPause() {
    for (const size of sizes) {
      await resize(size);
      // Start from the canvas as a keyboard player would, not from a focus trap mock.
      await p.mouse.click(size[0]/2,size[1]/2);
      await key('Escape'); await p.waitForSelector('#pause:visible');
      const f=await frame('options',size);
      const active = () => p.evaluate(()=>{
        const e=document.activeElement;
        return {id:e.id||e.dataset.key||e.dataset.ui||e.localName, behind:!!e.closest('#hud,#sky')};
      });
      f.focus = [await active()];
      await key('3'); await key('o');
      for (const k of ['Tab','Shift+Tab','Shift+Tab']) { await key(k); f.focus.push(await active()); }
      if (f.focus.slice(1).some(x=>x.behind)) f.flags.push({what:'focus-behind-options',id:'pause'});
      await p.click('#pause [data-ui="pause"]'); await gone('#pause');
      await see('#alarm',/serviced/i); await see('#berth',/helm/i); await see('#sheet',/Chart/i);
      action('resume-still-docked',{width:size[0]});
    }
    save();
  }
  async function port() {
    await start(false);
    await key('o'); await see('#alarm',/serviced/i); await see('#sheet',/Trade/i);
    await across('docked');
    await cmd('tab:1'); await see('#sheet',/Chart/i);
    await across('chart',f=>assert(f.buttons.some(b=>b.scrolled),'Expected a scrollable chart'));
    await testPause();
    await resize(sizes[0]);
    await p.locator('#choices').hover();
    await p.mouse.wheel(0,5000);
    await p.waitForFunction(()=>{const s=document.getElementById('choices');return s.scrollTop>0 && s.scrollTop+s.clientHeight>=s.scrollHeight-2;});
    const ore=p.locator('#choices button[data-key^="target:"]').last();
    const expected=(await ore.locator('span').innerText()).split('/')[0].trim();
    await ore.click();
    await p.waitForFunction(name=>document.getElementById('target').textContent===name,expected);
    action('wheel-and-select-last-deposit',{target:expected});
    await cmd('tab:0'); await gone('#tray');
    await p.click('#primary'); await see('#berth',/Anchorage/i);
    await p.keyboard.down('w');
    try { await p.waitForSelector('#choices [data-key="buy:4"]',{timeout:3500}); }
    finally { await p.keyboard.up('w'); }
    await across('market',f=>assert(f.buttons.some(b=>b.id==='buy:4')));
    await leave();
  }
  async function board() {
    await start(true);
    await cmd('tab:3'); await cmd('area:4'); await see('#sector',/ion drive/i);
    await cmd('tab:0'); await gone('#tray');
    await p.click('#primary'); await see('#detail',/disabled/i); await p.click('#pilot');
    await p.waitForFunction(()=>parseFloat(document.getElementById('dist').textContent)<62,undefined,{timeout:16000});
    await key('b'); await see('#berth',/Boarding/i);
    await across('boarding',f=>assert.match(f.text.berth.label,/Boarding/i));
    await cmd('tab:5'); await p.waitForSelector('#choices .row');
    await across('boarding-crew');
    await cmd('tab:0'); await gone('#tray');
    for(let n=0;n<10 && !/review terms/i.test(await p.innerText('#primary'));n++) {
      await p.click('#secondary');
      await p.waitForTimeout(745); // sidearm reload
    }
    await see('#primary',/review terms/i); await p.click('#primary');
    await p.waitForSelector('[data-key="execute"]');
    await across('terms',f=>{
      for(const id of ['execute','accept']) assert(f.buttons.some(b=>b.id===id), `Missing ${id}`);
    });
    // Do not accept, execute or buy anything. Centre-hit checks suffice for destructive choices.
    await leave();
  }
  async function damage() {
    await start(true);
    await cmd('tab:4'); await cmd('assist'); await see('#choices',/Standby/i);
    await cmd('tab:0'); await cmd('gun'); await see('#berth',/Starboard|Port/i);
    await see('#primary',/cannon/i); await key('ArrowRight');
    await across('gun');
    await cmd('tab:3'); await p.waitForSelector('[data-key="area:4"]');
    await across('gunnery');
    await cmd('tab:0'); await gone('#tray');
    await see('#alarm',/air leak/i,38000);
    await cmd('cabin'); await see('#berth',/lower deck/i);
    await cmd('tab:4'); await see('#choices',/air leak/i);
    await across('breach',f=>assert(f.buttons.some(b=>b.id.startsWith('repair:'))));
    await resize(sizes[0]);
    await p.locator('#choices [data-key^="repair:"]').filter({hasText:/air leak/i}).first().click();
    await see('#meterText',/deploy/i);
    await across('placing',f=>assert.ok(f.text.meterText && f.text.alarm));
    await see('#meterText',/hands free/i); await cmd('helm'); await see('#berth',/Helm/i);
    await cmd('tab:1'); await see('#sheet',/Chart/i);
    await across('repair-chart',f=>assert.match(f.text.meterText.label,/hands free/i));
    if (/R to repair/i.test(await p.innerText('#alarm'))) {
      await key('r');
      await p.waitForFunction(()=>/No unattended damage/i.test(document.getElementById('toast').textContent)||/deploy/i.test(document.getElementById('meterText').textContent),undefined,{timeout:2000});
      const reply=await p.innerText('#toast');
      action('advertised-repair',{reply});
      if (/No unattended damage/i.test(reply)) record.frames.at(-1).flags.push({what:'contradictory-repair',id:'alarm',reply});
    }
    if (loss) {
      await resize(sizes[0]);
      await p.waitForSelector('#loss button:enabled',{timeout:150000});
      const firstLoss=record.frames.length;
      await across('loss',f=>assert(f.buttons.some(b=>b.id==='relaunch')));
      await resize(sizes[0]);
      const small=record.frames[firstLoss];
      if (small.panel && small.buttons.some(b=>b.id==='tab:4') && !small.flags.some(x=>x.what==='center-blocked'&&x.id==='tab:4')) {
        await cmd('tab:4');
        const changed=await see('#sheet',/repairs/i,1000).then(()=>true,()=>false);
        action('repairs-behind-loss',{changed});
        if (changed && await p.isVisible('#loss')) small.flags.push({what:'changed-panel-behind-loss',id:'tab:4'});
      }
      await p.click('#loss button'); await gone('#loss'); await see('#berth',/helm/i);
      action('relaunch');
    }
    await leave();
  }
  try {
    await port(); await board(); await damage();
    record.complete=true;
  } catch (err) {
    record.failure={reason:err.message,screen:(await p.innerText('body').catch(()=>'' )).slice(0,2200)};
    throw err;
  } finally {
    record.finished=new Date().toISOString();
    record.findings=record.frames.reduce((n,f)=>n+f.flags.length,0);
    save();
    console.log(`${record.frames.length} frames, ${record.findings} flags, ${record.errors.length} browser errors. ${folder}`);
  }
  return record;
}

if (process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  const [target,...args]=process.argv.slice(2);
  assert(args.every(a=>['--shots','--loss'].includes(a)), 'Unknown option');
  const client=await open(target);
  try {
    const report=await run(client,{loss:args.includes('--loss'),shots:args.includes('--shots')});
    if (report.errors.length || report.findings) process.exitCode=1;
  } finally { await client.close(); }
}
