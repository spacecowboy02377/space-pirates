// Actual Flight input and readout, no network. Replay each emitted panel press through the guest and host.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import {once} from 'node:events';
import {writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {createRequire} from 'node:module';
const require=createRequire(resolve('Playtest/package.json'));
const {chromium}=require('playwright-core'),src=resolve('Playtest/src'),out=process.argv[2];
const bundle=await require('esbuild').build({absWorkingDir:src,entryPoints:['flight.js'],bundle:true,format:'esm',write:false,
  plugins:[{name:'devices-off',setup(b){
    b.onLoad({filter:/[/\\]stage\.js$/},()=>({contents:`export class Ocean {prepare(){} reset(){} snapshot(){} draw(){} resize(){} quality(){}}`}));
    b.onLoad({filter:/[/\\]audio\.js$/},()=>({contents:`export class Foley {begin(){} start(){} end(){} setMute(){} update(){} release(){} play(){}}`}));
  }}]});
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||join(process.env.ProgramFiles,'Google/Chrome/Application/chrome.exe'),headless:true,
  args:['--disable-background-networking','--disable-webgl','--disable-audio-input','--mute-audio','--host-resolver-rules=MAP * ~NOTFOUND']});
const child=spawn('dotnet',['SolarCutthroats.dll'],{stdio:['pipe','pipe','inherit'],windowsHide:true});
const exit=once(child,'exit'),lines=createInterface({input:child.stdout})[Symbol.asyncIterator]();
const p=await browser.newPage({offline:true,serviceWorkers:'block',permissions:[],viewport:{width:800,height:500}});
const errors=[],results=[],trace=[];let state;
const ship=id=>state.world.ships.find(s=>s.id===id),person=id=>state.world.people.find(h=>h.id===id);
const focus=()=>p.evaluate(()=>document.activeElement.dataset.key||document.activeElement.id);
const sent=()=>p.evaluate(()=>window.presses.splice(0));
const row=re=>p.locator('#choices button').filter({hasText:re});
const order=(op,n,m=0)=>assert.deepEqual(state.sent.map(a=>[a.op,a.n,a.m]),[[op,n,m]],'wrong authoritative verb or IDs');
async function fixture(cmd,draw=true){
  child.stdin.write((typeof cmd==='string'?cmd:JSON.stringify(cmd))+'\n');
  const {value,done}=await lines.next();assert(!done,'session exited during '+JSON.stringify(cmd));state=JSON.parse(value);
  assert.equal(state.world.ships.filter(s=>s.name==='Secondhand Ghost').length,5);
  trace.push({op:cmd.key??cmd,orders:state.sent.map(({op,n,m})=>[op,n,m]),lock:state.ui?.locked,nav:ship(state.home).nav,
    aboard:person(state.id).aboard,escort:ship(state.prize).order,notice:state.notice,contract:person(state.id).contract});
  if(draw)await p.evaluate(packet=>window.deliver(packet),state);
}
async function dispatch(){const actions=await sent();assert.equal(actions.length,1,JSON.stringify(actions));await fixture(actions[0]);return actions[0].key;}
async function hit(re){const b=row(re);assert.equal(await b.count(),1,'unique visible action '+re);await b.click();return dispatch();}
async function tap(key){await p.keyboard.press(key);return dispatch();}
async function choose(id){if(state.ui.tab!==1)await tap('Tab');await hit(new RegExp('^#'+id+'\\b'));assert.equal(state.ui.locked,id);}
async function start(kind){await fixture('start '+kind);await p.focus('#sky');await sent();}
async function test(name,fn){
  const from=trace.length;
  try{await fn();results.push({name,pass:true,trace:trace.slice(from)});}
  catch(e){console.error(name,e.message);results.push({name,pass:false,error:e.stack,trace:trace.slice(from)});}
}
async function exercise(){
  for(const [kind,re,loss,verb] of [['chart',/^Sail to /,'dock','course'],['trade',/^Chart course/,'dock','course'],
                                     ['crew',/^Order #/,'dock','command'],['board',/^Board #/,'lose','board']]){
    for(const mode of ['unpainted','refreshed','held pointer','held space'])await test(kind+' '+mode,async()=>{
      await start(kind);
      const {home,rival,prize}=state,b=row(re);
      assert.equal(state.ui.locked,rival);assert.equal(await b.count(),1);
      if(kind!=='trade')assert.match(await b.textContent(),new RegExp('#'+rival+'\\b'));
      if(kind==='crew')assert.match(await b.textContent(),new RegExp('#'+prize+'\\b'));
      const old=await b.getAttribute('data-key');
      if(mode==='held pointer'){
        await b.hover();await p.mouse.down();
      }else if(mode==='held space'){
        await p.keyboard.press('Shift+Tab');
        for(let i=0;i<10&&await focus()!==old;i++)await p.keyboard.press('ArrowDown');
        assert.equal(await focus(),old);await p.keyboard.down('Space');
      }
      await fixture(loss,false);
      if(mode!=='unpainted')await fixture('view',mode.startsWith('held'));
      if(mode.startsWith('held')){
        if(mode==='held pointer')await p.mouse.up();else await p.keyboard.up('Space');
        assert.deepEqual(await sent(),[],'changed target activated on release');assert.equal(await focus(),'tray');
        await p.keyboard.press('Enter');assert.deepEqual(await sent(),[],'parked focus activated a course');
      }else{
        await b.click();assert.equal(await dispatch(),old);
        assert.deepEqual(state.sent,[],'stale click escaped to the host');assert.match(state.notice,/changed/i);
      }
      const next=state.ui.locked;assert.notEqual(next,rival);
      assert.equal(ship(home).nav,0);assert.equal(ship(prize).order,0);assert.equal(person(state.id).aboard,0);
      const now=await hit(re);assert.notEqual(now,old);
      if(kind==='crew'){order(verb,prize,next);assert.equal(ship(prize).order,next);assert.equal(ship(prize).nav,next);}
      else{order(verb,next);assert.equal(kind==='board'?person(state.id).aboard:ship(home).nav,next);}
    });
  }
  await test('Gunnery board cannot retarget; fresh boarding and withdrawal',async()=>{
    await start('board');const {rival,twin,id}=state;await tap('k');assert.equal(state.ui.tab,3);
    await fixture('lose',false);await hit(/^Board/);assert.deepEqual(state.sent,[]);assert.equal(state.ui.locked,twin);
    await hit(/^Board/);order('board',twin);assert.equal(person(id).aboard,twin);
    await tap('b');order('return',0);assert.equal(person(id).aboard,0);assert.notEqual(twin,rival);
  });
  await test('Gunnery stop cannot become set course; fresh F shortcut',async()=>{
    await start('chart');await tap('n');const ore=state.ui.locked;await tap('k');assert.equal(state.ui.tab,3);
    await hit(/^Set course/);order('course',ore);await fixture('stop',false);
    await hit(/^Stop course/);assert.deepEqual(state.sent,[]);await tap('f');order('course',ore);
  });
  await test('withdraw from terms does not accept, promote or claim',async()=>{
    await start('prize');const {rival,id}=state;
    await hit(/^Board #/);order('board',rival);await fixture('yield');await tap('j');
    await hit(/^Withdraw to vessel/);order('return',0);assert.equal(person(id).aboard,0);assert.equal(ship(rival).grantor,0);
  });
  await test('course stop cannot restart on same lock; keyboard still toggles',async()=>{
    await start('chart');const {rival,home}=state;
    const sail=await hit(/^Sail to /);order('course',rival);await fixture('stop',false);
    const stop=await hit(/Disengage/);assert.deepEqual(state.sent,[]);assert.notEqual(stop,sail);assert.equal(ship(home).nav,0);
    await tap('Enter');order('course',rival);await tap('Enter');order('course',0);
  });
  await test('same-name promotion, bound escort, stale recall, release and authority',async()=>{
    await start('prize');const {rival,home,twin}=state;
    const board=await hit(/^Board #/);order('board',rival);await tap('j');
    await fixture({key:board});assert.deepEqual(state.sent,[]);assert.equal(person(state.id).aboard,rival);
    await hit(/Return to vessel/);order('return',0);await tap('b');order('board',rival);
    await fixture('yield');await tap('j');await hit(/Accept their crew/);order('accept',rival);
    assert.equal(ship(rival).grantor,home);assert.equal(person(3).ship,home);
    const first=2147483646,second=2147483647;
    await hit(/^P2147483646\b/);const stale=await row(/^Promote /).getAttribute('data-key');
    await hit(/^P2147483647\b/);assert.equal(state.ui.pick,second);
    await fixture({key:stale});assert.deepEqual(state.sent,[]);
    await p.screenshot({path:join(out,'promotion.png')});
    await hit(/^Promote P2147483647(?!\d)/);order('appoint',rival,second);
    assert.equal(person(second).ship,rival);assert.equal(person(second).rank,2);assert.equal(person(first).ship,home);
    await tap('j');const recall=await row(/^Recall /).getAttribute('data-key');
    await hit(/^Release helm /);order('command',rival,0);
    await choose(twin);await tap('j');await fixture({key:recall});assert.deepEqual(state.sent,[]);
    const send=await hit(/^Order #/);order('command',rival,twin);await fixture('override');assert.equal(ship(rival).order,twin);
    await hit(/^Flag: /);await fixture({key:send});assert.deepEqual(state.sent,[]);assert.equal(ship(rival).order,twin);
    await hit(/^Recall /);order('command',rival,home);assert.equal(ship(rival).order,home);
    await hit(/^Release helm /);order('command',rival,0);await fixture('released');assert.equal(ship(rival).leader,home);assert.equal(ship(rival).nav,-1);
    await p.screenshot({path:join(out,'namesakes.png')});
  });
  await test('malformed or incomplete bindings do not issue orders',async()=>{
    await start('crew');const {prize,rival}=state;
    const cmd=await row(/^Order #/).getAttribute('data-key');
    for(const key of [`command:${prize}`,`command:${prize}:`,cmd+':0',`command:${prize}:2147483648`,
                      `command:0${prize}:${rival}`,`course:${rival}:wrong`,`board:${rival}:wrong`,`course:2147483648`]){
      await fixture({key});assert.deepEqual(state.sent,[],key);
    }
    await hit(/^Order #/);order('command',prize,rival);
  });
  await test('contract, extraction and payout attach to correct twin and vessel',async()=>{
    await start('market');const {home,id}=state,peer=person(1).ship,iron=state.world.nodes[0];
    assert.equal(person(1).name,person(id).name);assert.equal(person(1).contract,1);assert.equal(person(id).contract,0);
    const balances=state.world.people.map(h=>[h.id,h.credits]);
    await hit(/^Iron run/);order('quest',1);assert.equal(person(id).contract,1);assert.equal(person(2147483647).contract,0);
    assert(state.world.events.some(e=>e.text==='Contract signed'&&e.who===id&&e.ship===home));
    const receipt=async re=>{
      const line=p.locator('#log > div').filter({hasText:re});
      assert.equal(await line.count(),1,'one local contract receipt');assert(await line.isVisible());
      const text=await line.textContent();assert.match(text,new RegExp('^P'+id+'\\b'));
      assert.match(await p.locator('#ownCode').textContent(),new RegExp('#'+home+'\\b'));
      assert.equal(await line.evaluate(e=>e.scrollWidth<=e.clientWidth&&e.scrollHeight<=e.clientHeight),true);
      trace.at(-1).receipt=text;
    };
    await receipt(/Contract signed/);
    await hit(/^Cast off/);order('dock',0);await fixture('ore');await tap('Tab');
    await hit(new RegExp('^Iron · '+iron.id+' /'));assert.equal(state.ui.locked,iron.id);
    await tap('u');await hit(/^Mine deposit/);order('mine',iron.id);await fixture('cut');
    assert.equal(person(id).progress,1);assert.equal(person(1).progress,0);assert.equal(ship(peer).cargo,0);assert.equal(ship(home).cargo,iron.worth);
    await fixture('port');await hit(/^Dock at Anchorage/);order('dock',0);
    assert.equal(person(1).contract,1);assert.equal(person(id).contract,0);
    assert(state.world.events.some(e=>e.who===id&&e.ship===home&&/Contract paid/.test(e.text)));
    for(const [pid,credits] of balances){const h=person(pid);assert.equal(h.credits,credits+(h.ship===home&&!h.bot?iron.worth/3:0)+(pid===id?175:0));}
    await receipt(/Contract paid.*175 cr/);
    assert.match(await p.locator('#wallet').textContent(),new RegExp('^'+person(id).credits+' cr'));
    await p.screenshot({path:join(out,'contract.png')});
    await tap('j');await hit(/^Voyage log/);assert.equal(state.ui.tab,8);
    const rows=await p.locator('#choices .row').allTextContents();trace.at(-1).ledger=rows;
    for(const expected of [`Deliveries 1 · Pay ${iron.worth/3+175} cr`,'Captain · Contracts 1',
       `Last sale ${iron.worth} cr · 3 crew`,`Your share ${iron.worth/3} · Contract 175 cr`])assert(rows.includes(expected),expected);
  });
}
try{
  p.on('pageerror',e=>errors.push(e.message));p.on('websocket',ws=>errors.push(ws.url()));p.setDefaultTimeout(6000);
  await p.route('**/*',route=>{
    const {origin,pathname:path}=new URL(route.request().url());assert.equal(origin,'http://127.0.0.1');
    if(path==='/flight.js')return route.fulfill({body:Buffer.from(bundle.outputFiles[0].contents),contentType:'application/javascript'});
    if(path.startsWith('/fonts/'))return route.fulfill({path:resolve('Flight'+path)});
    if(path==='/'||path==='/style.css'||path==='/mark.svg')return route.fulfill({path:join(src,path==='/'?'index.html':path)});
    if(/^\/cards\/\d\d\.jpg$/.test(path))return route.fulfill({path:join(src,'mark.svg')});
    errors.push(path);return route.abort();
  });
  await p.addInitScript(()=>{
    let draw,now=0;window.requestAnimationFrame=callback=>{draw=callback;return 1;};
    window.presses=[];window.WebSocket=class{
      constructor(){window.ws=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
      send(text){const c=JSON.parse(text);if(c.op==='press')window.presses.push(c);}
      close(){this.readyState=3;}
    };
    window.deliver=packet=>{ws.onmessage({data:JSON.stringify(packet)});draw(now+=100);};
  });
  await p.goto('http://127.0.0.1/');await p.focus('#launch');await p.keyboard.press('Enter');
  await p.evaluate(()=>document.fonts.ready);await exercise();
}finally{
  await browser.close();child.stdin.end();const [code]=await exit;
  writeFileSync(join(out,'live.json'),JSON.stringify({errors,code,results},null,2)+'\n');
  console.log('Live Chromium -> guest -> host:',results.filter(t=>t.pass).length,'/',results.length,'passed; session exit',code,'browser errors',errors);
  if(code||errors.length||results.some(t=>!t.pass))process.exitCode=1;
}
