import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {dirname} from 'node:path';
import {createInterface} from 'node:readline';
import {boot} from './dom.mjs';
import {autoLoad, contradicts, receipt, resetAction} from './labels.mjs';

const ui=await boot(dirname(dirname(process.argv[2])),process.argv.includes('--proposal'),process.argv.includes('--capture'));
const {page}=ui;
const flight=spawn('dotnet',[process.argv[2]],{stdio:['pipe','pipe','inherit']});
const ended=once(flight,'close');
const lines=createInterface({input:flight.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
const designs=[2,5,10,24];
const start=(design,params={})=>({op:'start',mode:'solo',design,name:'Pilot',crew:4,raid:false,...params});
const press=key=>({op:'press',key});
const stop={op:'stop'};
const click=selector=>page.locator(selector).click();
const choose=(key,value)=>click(`button[data-${key}="${value}"]`);
const key=code=>page.keyboard.press(code);
const text=async selector=>(await page.isVisible(selector))?(await page.textContent(selector)).trim():'';
const submitAgain=()=>page.evaluate(()=>document.getElementById('commission').requestSubmit(document.getElementById('launch')));
const warnings=new Map(),seen=new Set();
const guidance={
  menu:'Solo launch should explain that it automatically loads this hull’s last port save, if any.',
  new:'Missing first-frame acknowledgement that this hull has no port save yet.',
  loaded:'Missing first-frame confirmation that this hull’s port save loaded.',
  explicit:'Protocol fresh:true needs a first-frame warning that docking replaces this hull’s port save.'
};
function diagnose(kind,context,actual){
  if(!warnings.has(kind))warnings.set(kind,[]);
  warnings.get(kind).push(`${context}: ${JSON.stringify(actual)}`);
}

let bank,backup,packet;
async function send(message,expected=bank){
  flight.stdin.write((typeof message==='string'?message:JSON.stringify(message))+'\n');
  const {value,done}=await lines.next();
  assert.ok(!done,`Bridge ended during ${JSON.stringify(message)}`);
  const result=JSON.parse(value);
  if(expected)assert.deepEqual(result.bank,expected,`Unexpected bank change after ${JSON.stringify(message)}`);
  if(message==='seed')backup=result.bank;
  if(backup)assert.deepEqual(result.backup,backup,`Unexpected backup change after ${JSON.stringify(message)}`);
  bank=result.bank;backup=result.backup;packet=result.packet;
  return packet;
}
function checkLive(entry,docked=false){
  assert.ok(packet.world,packet.status||'No active world');
  assert.equal(packet.online,false);
  const h=packet.world.people.find(p=>p.id===packet.id),s=packet.world.ships.find(p=>p.id===h.ship);
  const {credits,kit,blade,gun,contract}=h,{design,plates,rig,level,crawl}=s;
  assert.deepEqual({credits,kit,blade,gun,contract,design,plates,rig,level,crawl},entry,'Unexpected live ledger');
  assert.equal(s.docked,docked,`Hull ${design}, unexpected port state: ${packet.notice}; combat=${s.combat}, room=${h.room}`);
}
async function flush(messages){
  const queue=messages??await ui.take();
  while(queue.length)queue.push(...await ui.deliver(await send(queue.shift())));
}
async function checkMenu(){
  assert(await page.isVisible('#menu'));assert(!await page.isVisible('#loading'));assert(!await page.isVisible('#game'));
  assert(await page.isEnabled('#launch'));assert.deepEqual(ui.errors,[]);
}
async function checkControls(){
  const controls=await page.locator(':is(#menu,#loading,#pause,#loss) :is(button,input,select,option,a,[role=button],[role=checkbox],[role=switch])')
    .evaluateAll(nodes=>nodes.map(n=>[n.id,n.type,n.name,n.title,n.getAttribute('aria-label'),n.textContent,
      ...Object.entries(n.dataset).flat(),...Array.from(n.labels||[],l=>l.textContent)].join(' ')));
  assert.deepEqual(controls.filter(resetAction),[],'Unexpected destructive reset action');
}
async function menuLabels(){
  await checkMenu();await checkControls();
  const action=await text('#action'),note=await text('#note');
  console.log(`MENU Solo: "${action}" — "${note}"`);
  if(!autoLoad(action+' '+note))diagnose('menu','Solo',note);
  const raid=await text('[data-raid="1"]'),free=await text('[data-raid="0"]');
  assert.match(raid,/raid.*rival/i);assert.match(free,/free sail.*no raiders/i);
  console.log(`PASS ${raid} / ${free}; no destructive reset control`);
  await ui.shot('menu','#commission .manifest');
  for(const mode of ['join','host','solo']){
    await choose('mode',mode);
    assert.equal(await text('#note')===note,mode==='solo','Solo guidance should be mode-specific');
  }
}
function ordinary(cfg,design,raid){
  assert.deepEqual([cfg.op,cfg.mode,cfg.design,cfg.raid],['start','solo',design,raid]);
  assert.ok(!Object.hasOwn(cfg,'fresh')||cfg.fresh===false,'Ordinary launch requested a reset');
}
async function cancelLaunch(){
  await choose('design',2);await choose('raid',0);
  await page.evaluate(()=>{window.preparation=new Promise(resolve=>{window.releasePrep=resolve;});});
  await click('#launch');assert(await page.isVisible('#loading'));assert.deepEqual(await ui.take(),[]);
  const cancel='#loading button[data-ui=leave]';assert.equal(await text(cancel),'Cancel');
  await click(cancel);await page.evaluate(()=>window.releasePrep());
  const early=await ui.take();assert.deepEqual(early,[stop],'Cancelled preparation submitted a start');
  await flush(early);assert.equal(packet.world,null);await checkMenu();
  await click('#launch');assert(await page.isVisible('#loading'));await click(cancel);
  const late=await ui.take();assert.deepEqual(late.map(m=>m.op),['start','stop']);ordinary(late[0],2,false);
  await send(late[0]);assert(packet.world);assert.deepEqual(await ui.deliver(packet),[]);
  await page.clock.runFor(20);await checkMenu(); // stale world must not enter play or focus the HUD
  await flush([late[1]]);assert.equal(packet.world,null);await checkMenu();
  console.log('PASS Cancel while preparing and after start before first world: no late launch, bank unchanged');
}
async function request(design,raid){
  await choose('design',design);await choose('raid',Number(raid));await checkControls();
  for(const code of ['Enter','Space','KeyO'])await key(code);
  assert.deepEqual(await ui.take(),[],'Menu key dispatched a gameplay/reset operation');
  await click('#launch');await submitAgain();assert(await page.isVisible('#loading'));
  const batch=await ui.take();assert.equal(batch.length,1,'Expected exactly one launch despite repeat submit');
  ordinary(batch[0],design,raid);return batch[0];
}
async function embark(kind,entry,raid=false,expected=bank){
  const {design}=entry,cfg=await request(design,raid);
  // Only this test, never the form, opts into the existing protocol-only path.
  const first=await send(kind==='explicit'?{...cfg,fresh:true}:cfg,expected);checkLive(entry);
  await flush(await ui.deliver(first));checkLive(entry);
  assert(!await page.isVisible('#menu'));assert(!await page.isVisible('#loading'));assert(await page.isVisible('#game'));
  assert(await page.locator('#sky:focus').count(),'Launch must focus the sky');
  await page.clock.runFor(20);await flush();
  const wallet=await text('#wallet');
  // Do not join unrelated cues (e.g. "Hull 02" on the wallet and "dock" in a key hint).
  const cues=await page.locator('#toast,#alarm,#advice,#guide').evaluateAll(nodes=>nodes.filter(n=>{
    const b=n.getBoundingClientRect();
    return n.checkVisibility({opacityProperty:true,visibilityProperty:true})&&b.width&&b.height&&
      b.top>=0&&b.left>=0&&b.bottom<=innerHeight&&b.right<=innerWidth;
  }).map(n=>[n.id,n.innerText.trim()]));
  const toast=Object.fromEntries(cues).toast||'';
  assert.match(wallet,new RegExp(`^${entry.credits} cr`));assert.match(await text('#ownCode'),new RegExp(`^Hull 0?${design}\\b`));
  if(!seen.has(kind)){
    console.log(`${kind.toUpperCase()} ${design}: fresh=${kind==='explicit'?true:cfg.fresh??'omitted'}, wallet="${wallet}", toast="${toast}", notice="${first.notice}", status="${first.status}"`);
    await ui.shot(kind,'#compass');seen.add(kind);
  }
  if(kind==='recovery'){
    assert(first.signal>0);assert.match(first.notice,/recover.*10.*backup/i);assert.equal(toast,first.notice);
  }else{
    // A wrong success is a safety failure, not merely missing copy. Never count an unpainted status.
    assert(!contradicts(kind,design,toast),`Contradictory ${kind} acknowledgement on ${design}: ${toast}`);
    if(!cues.some(([,cue])=>receipt(kind,design,cue)))diagnose(kind,`hull ${design}, ${raid?'Raid':'Free sail'}`,toast);
  }
  await submitAgain();assert.deepEqual(await ui.take(),[],'Active play accepted another launch');
}
async function leave(exerciseFocus=false){
  await key('Escape');await flush();assert.equal(packet.paused,true);
  assert(await page.isVisible('#pause'));assert(await page.locator('#pause [data-ui=pause]:focus').count());
  assert(await page.evaluate(()=>['sky','scope','hud'].every(id=>document.getElementById(id).inert)));
  await submitAgain();assert.deepEqual(await ui.take(),[],'Paused play accepted another launch');
  await key('KeyO');
  // Handler-only events have no native button activation. A trusted Enter on Resume *should* resume.
  await page.evaluate(()=>{
    for(const code of ['Enter','Space'])for(const repeat of [false,true]){
      const e=new KeyboardEvent('keydown',{bubbles:true,cancelable:true,code,repeat});
      document.activeElement.dispatchEvent(e);
      if(repeat&&!e.defaultPrevented)throw new Error('Held '+code+' can activate a pause control');
      document.activeElement.dispatchEvent(new KeyboardEvent('keyup',{bubbles:true,code}));
    }
  });
  assert.deepEqual(await ui.take(),[],'Paused keys must not issue gameplay commands');
  if(exerciseFocus){
    await checkControls();console.log(`PAUSE "${await text('#pauseTip')}" / "${await text('#leave')}"`);
    await key('Shift+Tab');assert(await page.locator('#leave:focus').count());
    await key('Tab');assert(await page.locator('#pause [data-ui=pause]:focus').count());
    await key('Enter');const resume=await ui.take();assert.deepEqual(resume.map(m=>m.op),['pause','move']);
    await flush(resume);assert.equal(packet.paused,false);assert(await page.locator('#sky:focus').count());
    await key('Escape');await flush();assert.equal(packet.paused,true);
  }
  await click('#leave');await flush();assert.equal(packet.world,null);await checkMenu();
}
async function ordinaryMenu(seed){
  let launches=0;
  for(const design of designs)for(const raid of [false,true]){
    const saved=JSON.parse(seed[design]);await embark('loaded',saved,raid);
    if(raid){
      // A lance shot can lock the port in combat; exercise Space after docking instead.
      const bindings={Enter:'course',Backspace:null,KeyR:'repair',KeyN:'ore',F1:'tab:7',KeyU:'tab:6',KeyO:'dock',Space:'primary'};
      for(const [code,action] of Object.entries(bindings)){
        await page.keyboard.down(code);await page.keyboard.down(code);await page.keyboard.up(code);
        const messages=await ui.take();
        assert.ok(messages.every(m=>m.op==='press'&&!m.fresh),'Non-launch input issued a reset');
        assert.deepEqual(messages.map(m=>m.key),action?[action]:[],`Repeated ${code} must not double-dispatch`);
        await flush(messages);checkLive(saved,code==='KeyO'||code==='Space');
      }
    }
    await leave(!launches);launches++;
  }
  console.log(`PASS ${launches} saved menu launches: all hulls × Free sail/Raid load full ledger; keys, dock, pause, resume and leave preserve all bank contents`);
  const saved=JSON.parse(seed[2]);await embark('loaded',saved);
  await key('KeyP');await flush();await key('Space');await flush();checkLive(saved,true);
  for(const code of ['KeyF','KeyR','KeyW','KeyE','F2','Backspace','Delete','KeyS','KeyG']){
    await key(code);await flush();checkLive(saved,false);
  }
  await leave();console.log('PASS restored hull 02: P → Space dock, F undock, extra keys and leave kept the bank');
}
async function denials(seed){
  await send('hold05');
  for(const explicit of [false,true]){
    const cfg=await request(5,false);
    const denied=await send(explicit?{...cfg,fresh:true}:cfg);
    assert.equal(denied.world,null);assert.equal(denied.ui,null);assert.equal(denied.notice,'');
    assert.equal(denied.id,0);assert.equal(denied.online,false);assert.equal(denied.signal,0);
    assert.match(denied.status,/05.*already in use.*(?:another|other)/i);
    const cleanup=await ui.deliver(denied);assert.deepEqual(cleanup,[stop]);await flush(cleanup);
    await checkMenu();assert.equal(await text('#note.bad'),denied.status);assert.equal(await text('#toast'),'');
    assert.deepEqual(ui.consoleErrors.splice(0),[denied.status],'Only the expected lease refusal should be reported');
    if(!explicit){console.log('DENIED '+denied.status);await ui.shot('denied','#commission .manifest');}
  }
  await choose('design',2);
  const oldNote=await text('#note.bad');
  assert.equal(oldNote,'','the old hull must not look locked after choosing a different ship');
  await embark('loaded',JSON.parse(seed[2]));await leave();
  await send('release05');await embark('loaded',JSON.parse(seed[5]));await leave();
  console.log('PASS occupied 05 rejects ordinary and explicit launch; another hull works; retry after release restores 05');
  await send('hide10',{...seed,10:null});await embark('recovery',JSON.parse(seed[10]),false,seed);await leave();
  console.log('PASS missing primary repaired from its backup; recovery takes priority over ordinary load copy');
}
async function explicitChoice(seed,defaults){
  for(const design of designs){
    const saved=JSON.parse(seed[design]);
    await send(start(design,{fresh:false}));checkLive(saved);
    for(const op of [press('fresh'),press('relaunch'),{op:'fresh'},{op:'press',key:'tab:7',fresh:true},
                     {op:'move',x:1,fresh:true},{op:'pause',fresh:true},{op:'pause'},press('dock'),press('tab:3')]){
      await send(op);checkLive(saved,op.key==='dock'||op.key==='tab:3');
    }
    await send(stop);
    for(const invalid of [start(design,{fresh:'true'}),start(design,{fresh:1}),start(99,{fresh:true}),start(design,{mode:'invalid',fresh:true})]){
      await send(invalid);assert.equal(packet.world,null);assert.ok(packet.status,'Missing invalid-launch explanation');
    }
    const fresh=start(design,{fresh:true});
    await send(fresh);checkLive(defaults[design]);await send(stop);
    await send(start(design));checkLive(saved);await send(stop);
    await send(fresh);checkLive(defaults[design]);
    await send(press('cabin'));await send(press('dock'));checkLive(defaults[design]);
    await send(press('helm'));await send(press('tab:7'));await send({op:'pause'});
    await send(press('dock'));checkLive(defaults[design]);await send(stop);
    await send(start(design));checkLive(saved);await send(stop);
  }
  console.log('PASS fresh:false / omitted restore; non-start fresh, relaunch and invalid starts cannot reset; explicit fresh + leave or denied dock remains reversible');
  for(const design of designs){
    await embark('explicit',defaults[design]);
    if(design===2){await key('KeyP');await flush();}
    const expected={...bank};
    await key(design===2?'Space':'KeyO');const dock=await ui.take();
    assert.deepEqual(dock.map(m=>[m.op,m.key]),[['press',design===2?'primary':'dock']]);
    await send(dock[0],null);checkLive(defaults[design],true);
    assert.notEqual(bank[design],expected[design]);assert.deepEqual(JSON.parse(bank[design]),defaults[design]);
    expected[design]=bank[design];assert.deepEqual(bank,expected,'Fresh docking spilled into another design');
    if(design===2)console.log(`FRESH ${design}: ${JSON.parse(seed[design]).credits} → ${defaults[design].credits} cr on Home + primary dock`);
    await flush(await ui.deliver(packet));await leave();
    await send(start(design));checkLive(defaults[design]);await send(stop);
    // A saved ledger identical to defaults is still a load, not a first voyage.
    await embark('loaded',defaults[design],true);await leave();
  }
  console.log('PASS only an accepted fresh dock replaced its design; old backup retained; normal reload of a banked default ledger on every hull');
}

try{
  await menuLabels();
  const defaults={};let launches=0;
  for(const design of designs){
    await send(start(design));assert.ok(Object.values(bank).every(v=>v===null));assert.deepEqual(backup,bank);
    defaults[design]={design,credits:250,kit:0,blade:0,gun:0,plates:0,rig:0,level:0,contract:0,crawl:false};
    checkLive(defaults[design]);await send(stop);
    await send(start(design,{fresh:true}));checkLive(defaults[design]);await send(stop);
    for(const raid of [false,true]){await embark('new',defaults[design],raid);await leave();launches++;}
  }
  console.log(`PASS ${launches} empty-slot menu launches plus ordinary/explicit starts: all undocked at defaults; immediate leave creates no bank`);
  await send('seed',null);const seed=bank;
  for(const design of designs)assert.deepEqual(JSON.parse(seed[design]),{
    design,credits:8300+design,contract:2,kit:3,blade:1,gun:2,plates:2,rig:1,level:3,crawl:true
  },`Invalid seeded ledger for ${design}`);
  await cancelLaunch();await ordinaryMenu(seed);await denials(seed);await explicitChoice(seed,defaults);
  assert.deepEqual(ui.errors,[]);assert.deepEqual(ui.consoleErrors,[]);assert.deepEqual(await ui.take(),[]);
  for(const [kind,items] of warnings)console.log(`WARN ${guidance[kind]} (${items.length} observed; first ${items[0]})`);
  console.log(`PASS safety checks; ${warnings.size} label warnings`);
  if(process.argv.includes('--strict-labels')&&warnings.size)process.exitCode=1;
}finally{
  flight.stdin.end();await ui.close();const [code]=await ended;assert.equal(code,0,'Private bridge exited unsuccessfully');
}
