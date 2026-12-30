// node Tests/FireCard/check.mjs (from the project root). No server or game client.
import assert from 'node:assert/strict';
import {existsSync, mkdirSync, readFileSync, writeFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';

const root = new URL('../../', import.meta.url);
const card = new URL('Docs/Fire-control.html', root);
const output = new URL('Evidence/FireCard/', root);
const read = file => readFileSync(new URL(file,root),'utf8');
const evidence = name => fileURLToPath(new URL(name,output));
const {chromium} = createRequire(new URL('Playtest/package.json', root))('playwright-core');
assert.ok(existsSync(card), 'Captain needs a standalone Docs/Fire-control.html');
mkdirSync(output,{recursive:true});
const simulation=execFileSync('dotnet',['run','--project','Tests/FireCard','-c','Release','--disable-build-servers'],{
  cwd:root,stdio:['ignore','pipe','inherit'],encoding:'utf8',windowsHide:true,
  env:{...process.env,DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1'}
}).trim().split(/\r?\n/);
console.log(simulation.join('\n'));
const measured=JSON.parse(read('Evidence/FireCard/Simulation.json'));
const keys=Object.keys(measured.passes);
assert.equal(keys.length,4*2*4*3*3*2);
const source=read('Docs/Fire-control.html');
const embedded=source.match(/<script type="application\/json" id="measurements">([\s\S]+?)<\/script>/);
assert(embedded,'The standalone school needs its recorded flights');
assert.deepEqual(JSON.parse(embedded[1]),measured,'Stale or missing recorded flights');
const browser = await chromium.launch({
  executablePath:process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  headless:true, args:['--disable-gpu','--disable-background-networking','--mute-audio']
});
try {
  const page = await browser.newPage({offline:true,serviceWorkers:'block',viewport:{width:1440,height:900}});
  page.setDefaultTimeout(4500);
  const errors = [], requests = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', msg => { if(msg.type()==='error') errors.push(msg.text()); });
  page.on('request', r => requests.push(r.url()));
  await page.goto(card.href);
  assert.equal(await page.getByRole('heading',{level:1}).innerText(),'Wind & shot');
  assert.equal(await page.getByLabel('Hull',{exact:true}).locator('option').count(),4);
  assert.equal(await page.getByLabel('Round',{exact:true}).locator('option').count(),4);
  const current=async (key,mode='neutral') => {
    const row=measured.passes[key], pass=row[mode];
    assert.equal(await page.locator('#sight').innerText(),row.hint, key+' K reading');
    assert.equal(await page.locator('#zone').innerText(),pass.zone, key+' trial outcome');
    assert.equal(await page.locator('#trace').count(),1);
    assert((await page.locator('#drawing').getAttribute('aria-label')).includes(pass.zone));
  };
  await current('02/head/0/300/24/0');
  await page.getByRole('radio',{name:'Try trim'}).focus();
  await page.keyboard.press('Space');
  await current('02/head/0/300/24/0','trimmed');
  await page.keyboard.press('ArrowLeft');
  await current('02/head/0/300/24/0');
  await page.getByRole('checkbox',{name:'Lookout mark'}).focus();
  await page.keyboard.press('Space');
  await current('02/head/0/300/24/1');
  await page.getByRole('radio',{name:'Headwind'}).focus();
  await page.keyboard.press('ArrowRight');
  await current('02/tail/0/300/24/1');
  await page.keyboard.press('ArrowLeft');
  await page.getByRole('checkbox',{name:'Lookout mark'}).click();
  await current('02/head/0/300/24/0');
  await page.locator('#lesson').click();
  await page.locator('#plot').screenshot({path:evidence('Zero-trim.png')});
  const save=async name=>page.screenshot({path:evidence(name+'.png'),fullPage:true,animations:'disabled'});
  const sizes={};
  const inspect=async (width,height) => {
    await page.setViewportSize({width,height});
    const result=await page.evaluate(()=>{
      const all=[...document.querySelectorAll('body,main,header,nav,div,section,fieldset,label,table,th,td,figure,p,li,footer,select,button,legend,a')];
      const shown=all.filter(n=>n.clientWidth>1 && n.getBoundingClientRect().width>1);
      const overflow=shown.filter(n=>n.scrollWidth>n.clientWidth+1).map(n=>n.id||n.className||n.tagName);
      const small=[...document.querySelectorAll('a,button,select,.choice label,.mark')].filter(n=>n.getBoundingClientRect().height<43.9).map(n=>n.innerText);
      const bodyType=Math.min(...[...document.querySelectorAll('p:not(.sr),label,select,td,dd')].map(n=>parseFloat(getComputedStyle(n).fontSize)));
      const diagram=document.querySelector('#drawing').getBoundingClientRect();
      return {height:document.documentElement.scrollHeight,overflow,small,bodyType,diagram:Math.round(diagram.width)};
    });
    assert.deepEqual(result.overflow,[],`${width}px text overflow: ${result.overflow.join(', ')}`);
    assert.deepEqual(result.small,[],`${width}px touch targets: ${result.small.join(', ')}`);
    assert(result.bodyType>=14.9 && result.diagram>=289,JSON.stringify({width,...result}));
    sizes[width]=result;
  };
  const viewportList=[[320,640],[375,667],[390,844],[491,800],[540,870],[680,900],[681,900],[720,960],[768,1024],[860,900],[861,740],[960,768],[1024,768],[1061,768],[1200,800],[1280,720],[1366,768],[1920,1080],[1440,900]];
  for(const [width,height] of viewportList){
    await inspect(width,height);
    if([390,1024,1440].includes(width)) await save(`Proof-${width}`);
  }
  const texts=async query=>page.locator(query).evaluateAll(nodes=>nodes.map(n=>[...n.cells].map(c=>c.textContent)));
  const names=await page.locator('#round option').allTextContents();
  const presenter=read('Unity/Assets/Scripts/Session/Instruments.cs');
  assert.deepEqual(names,JSON.parse('['+presenter.match(/string\[\] Weapons=\{([^}]+)\}/)[1]+']'));
  const hulls=['02','05','10','24'];
  const fleet=hulls.map(id=>[id+' '+measured.fleet[id].name,...measured.fleet[id].sails]);
  assert.deepEqual(await texts('#fleet tbody tr'),fleet);
  assert.deepEqual(await page.locator('#hull option').allTextContents(),fleet.map(row=>row[0]));
  assert.deepEqual(await texts('#specs tbody tr'),names.map((n,i)=>{const r=measured.rounds[i];return[n,String(r.speed),r.reload+' s',String(r.loss)]}));
  assert.deepEqual(await texts('#hits tbody tr'),names.map((n,i)=>[n,...measured.hits[i].map(String)]));
  assert.equal(await page.locator('#drills li').count(),3);
  assert.equal(await page.locator('#crew dt').count(),3);
  assert.equal(await page.locator('audio,video,iframe,link,script[src],img,object,embed').count(),0);
  assert.equal(await page.locator('[role=status][aria-atomic=true]').count(),1);
  const checks=await page.evaluate(table=>{
    const get=id=>document.getElementById(id);
    const radio=(name,v)=>document.querySelector(`input[name="${name}"][value="${v}"]`).checked=true;
    const check=(ok,reason)=>{if(!ok)throw new Error(reason)};
    const approx=(a,b)=>Math.abs(a-b)<=.11;
    const count={states:0,contacts:0,misses:0,returns:0};
    for(const [key,row] of Object.entries(table)) {
      const [hull,wind,round,distance,cross,mark]=key.split('/');
      get('hull').value=hull;get('round').value=round;radio('wind',wind);radio('range',distance);radio('cross',cross);get('mark').checked=mark==='1';
      const expected=row.offset.map((v,i)=>v?`${Math.abs(v)} m ${i===0?v>0?'right':'left':v>0?'up':'down'}`:null).filter(Boolean).join(' · ')||'Hold centre';
      for(const mode of ['neutral','trimmed']) {
        const pass=row[mode],where=key+'/'+mode;
        radio('trim',mode);get('hull').dispatchEvent(new Event('change',{bubbles:true}));
        check(get('sight').textContent===row.hint && get('zone').textContent===pass.zone,where+' wrong display');
        check(get('adjust').textContent===expected,where+' wrong correction');
        const fields=row.hint.split(' · ');
        check(get('windRead').textContent===fields[1].slice(5) && get('leadRead').textContent===fields[2].slice(5),where+' meters');
        check(get('full').textContent===distance+' m' && get('low').textContent===Number(distance)/3+' m',where+' range');
        check(get('windTag').textContent===(wind==='head'?'Wind left':'Wind right'),where+' gust direction');
        check(get('windIcon')?.textContent===(wind==='head'?'⇇':'⇉'),where+' legend disagrees with gust');
        const compare=mode==='trimmed' && row.offset.some(v=>v!==0);
        check(get('baseline')?.getAttribute('visibility')===(compare?'visible':'hidden'),where+' zero-trim overlay');
        if(compare)check(get('baseline').points.numberOfItems===row.neutral.path.length/2,where+' incomplete neutral overlay');
        check(get('live').textContent.includes(expected) && get('live').textContent.includes(pass.zone),where+' spoken result');
        const pts=get('trace').points, end=pts.getItem(pts.numberOfItems-1);
        const pin=get('pin').transform.baseVal.getItem(0).matrix;
        check(pts.numberOfItems*2===pass.path.length && approx(end.x,pin.e) && approx(end.y,pin.f),where+' missing samples');
        const maxX=Math.max(24,...[row.neutral,row.trimmed].flatMap(p=>[p.target,...p.path.filter((_,i)=>i%2===0)]).map(Math.abs));
        for(let i=0;i<pts.numberOfItems;i++) {
          const p=pts.getItem(i);
          check(approx(p.x,340+195*pass.path[i*2]/maxX) && approx(p.y,286-220*pass.path[i*2+1]/Number(distance)),where+' incorrect trace');
          check(p.x>70 && p.x<640 && p.y>13 && p.y<=286,where+' trace out of bounds');
        }
        const target=get('rival').transform.baseVal.getItem(0).matrix;
        check(approx(target.e,340+195*pass.target/maxX) && approx(target.f,286-220*pass.depth/Number(distance)),where+' wrong target');
        check(get(pass.zone==='Miss'?'miss':'hit').getAttribute('visibility')==='visible',where+' wrong pin');
        if(pass.zone==='Miss')count.misses++;else count.contacts++;
        if(pass.path.some((z,i)=>i%2===1 && z>pass.path.at(-1)+3))count.returns++;
        count.states++;
      }
    }
    return count;
  },measured.passes);
  assert.equal(checks.states,2*keys.length);
  assert(checks.returns>0 && checks.contacts>0 && checks.misses>0);
  console.log('PASS keyboard, tables, all chart states and endpoint markers',checks);
  const load=async (num,key)=>{
    const a=page.getByRole('link',{name:new RegExp(`Load drill ${num}`)});
    await a.focus();await page.keyboard.press('Enter');await current(key);
    assert.equal(await page.evaluate(()=>location.hash),'#plot');
    assert(await page.evaluate(()=>scrollY<130),'Drill did not return to plot');
  };
  await load(1,'02/head/0/300/24/0');
  await page.keyboard.press('Tab');
  assert.equal(await page.evaluate(()=>document.activeElement.id),'hull');
  await page.keyboard.press('ArrowDown');await current('05/head/0/300/24/0');
  await page.keyboard.press('Tab');
  assert.equal(await page.evaluate(()=>document.activeElement.id),'round');
  await page.keyboard.press('ArrowDown');await current('05/head/1/300/24/0');
  await page.keyboard.press('Tab');await page.keyboard.press('ArrowRight');await current('05/tail/1/300/24/0');
  await page.keyboard.press('Tab');await page.keyboard.press('ArrowRight');await current('05/tail/1/450/24/0');
  await page.keyboard.press('Tab');await page.keyboard.press('ArrowLeft');await current('05/tail/1/450/0/0');
  await page.keyboard.press('ArrowLeft');await current('05/tail/1/450/-24/0');
  await page.keyboard.press('Tab');await page.keyboard.press('Space');await current('05/tail/1/450/-24/1');
  await page.keyboard.press('Tab');await page.keyboard.press('ArrowRight');await current('05/tail/1/450/-24/1','trimmed');
  await load(2,'05/head/0/300/24/0');
  const click=async label=>page.getByText(label,{exact:true}).first().click();
  await click('Tailwind');await current('05/tail/0/300/24/0');
  await page.getByText('Try trim',{exact:true}).first().click();await current('05/tail/0/300/24/0','trimmed');
  await page.locator('#plot').screenshot({path:evidence('Tailwind.png')});
  await load(3,'24/head/1/450/24/0');await page.getByRole('checkbox',{name:'Lookout mark'}).click();
  await current('24/head/1/450/24/1');
  await page.locator('#round').selectOption('3');await current('24/head/3/450/24/1');
  await page.locator('#round').selectOption('1');await click('300 m');await current('24/head/1/300/24/1');
  await page.locator('#plot').screenshot({path:evidence('Guided-return.png')});
  await load(1,'02/head/0/300/24/0');await click('Try trim');await current('02/head/0/300/24/0','trimmed');
  await page.locator('#plot').screenshot({path:evidence('Correction.png')});
  await page.setViewportSize({width:320,height:680});
  await click('Left');
  await page.locator('figure').screenshot({path:evidence('Port-phone.png')});
  await click('Still');
  await page.locator('figure').screenshot({path:evidence('Still-phone.png')});
  // The widest crossing towards port must clear the outside edge of the range label.
  await page.locator('#round').selectOption('1');
  await click('Left');await click('Tailwind');
  const clearance=await page.evaluate(()=>document.getElementById('rival').getBoundingClientRect().left-document.getElementById('full').getBoundingClientRect().right);
  assert(clearance>=4,'Horizontal room between range label and target: '+clearance+'px');
  await page.setViewportSize({width:1440,height:900});
  await load(1,'02/head/0/300/24/0');await click('Try trim');
  await page.evaluate(()=>{window.print=()=>{document.title='Print requested'}});
  await page.getByRole('button',{name:'Print card'}).click();assert.equal(await page.title(),'Print requested');
  await page.emulateMedia({media:'print'});
  assert.equal(await page.locator('select:visible,button:visible,.choice:visible,.interactive:visible').count(),0,'No controls on paper');
  const printType=await page.locator('p:not(.sr), th, td, caption, kbd, dt, dd, samp, .label').evaluateAll(nodes=>Math.min(...nodes.filter(n=>n.getBoundingClientRect().width>1).map(n=>parseFloat(getComputedStyle(n).fontSize))));
  assert(printType>=15.99,'Print text must be 12pt: '+printType);
  await page.setViewportSize({width:718,height:1047});
  await save('Print-preview');
  const paper={};
  for(const format of ['A4','Letter']) {
    const pdf=await page.pdf({format,printBackground:false,displayHeaderFooter:false,path:evidence(`Print-${format}.pdf`)});
    paper[format]=pdf.toString('latin1').match(/\/Type\s*\/Page\b/g)?.length;
    assert.equal(paper[format],2,'Expected two print sheets on '+format);
  }
  const plain=await browser.newPage({offline:true,javaScriptEnabled:false,viewport:{width:1280,height:820}});
  plain.on('request',r=>requests.push(r.url()));
  await plain.goto(card.href);
  assert.equal(await plain.locator('.interactive:visible').count(),0);
  assert.equal(await plain.locator('#sight').innerText(),measured.passes['02/head/0/300/24/0'].hint);
  assert.equal(await plain.locator('tbody tr:visible').count(),12);
  assert(await plain.locator('#drawing').isVisible());
  assert.deepEqual(requests,[card.href,card.href]);
  assert.deepEqual(errors,[]);
  const report={browser:browser.version(),file:card.href,offline:true,requests,errors,simulation,keyboard:true,staticExample:true,drills:3,sizes,checks,paper,printMinPt:printType*72/96};
  writeFileSync(evidence('Report.json'),JSON.stringify(report,null,2)+'\n');
  console.log(`PASS ${viewportList.length} viewports, ${report.drills} drills, no-script example, ${JSON.stringify(paper)}, ${errors.length} browser errors, ${requests.length} local file requests`);
} finally { await browser.close(); }
