// From game root: node --test Tests/OwnWatch/check.mjs
import {after,before,test} from 'node:test';
import assert from 'node:assert/strict';
import {boot,close,cold,record,shot,start} from './offline.mjs';
before(boot);after(close);
const choose=(p,value)=>p.selectOption('#join',value);
const count=(p,n)=>p.textContent('#count').then(text=>assert.equal(text,`${n} / 12`));
const step=(p,n)=>p.getByRole('button',{name:n===1?'Add hand':'Remove hand'}).click();
const press=(p,k)=>p.keyboard.press(k);
const tab=async(p,selector,back=false)=>{
  await press(p,back?'Shift+Tab':'Tab');
  assert.equal(await p.locator(selector+':focus-visible').count(),1,'Tab → '+selector);
  if(selector.startsWith('['))assert(await p.locator(selector).evaluate(e=>{
    const s=getComputedStyle(e);return s.outlineStyle==='solid'&&parseFloat(s.outlineWidth)>=2;
  }),'button focus ring');
};

test('Join crew → Captain a rival ship changes the crew in the real start order',async t=>{
  const p=await cold(t,1440,900);
  await p.click('[data-mode=join]');
  assert.equal(await p.inputValue('#join'),'-1');
  assert(!await p.isVisible('#stepper'));
  await p.selectOption('#join',{label:'Captain a rival ship'});
  assert.equal(await p.inputValue('#join'),'0');
  await shot(p,'wide-rival');
  assert(await p.isVisible('#stepper'),'Captain a rival ship must expose the crew stepper without leaving Join crew');
  await step(p,-1);await step(p,-1);await count(p,3);
  await p.click('#launch');assert(await p.isVisible('#code:invalid:focus'));
  await p.evaluate(()=>fillPrivate());
  for(let crew=3;crew<=12;crew++){
    if(crew!==3)await step(p,1);
    if(crew===12)await step(p,1);
    await count(p,crew);assert(await p.isVisible('#menu.join [data-mode=join].chosen'));
    await start(p,{crew});
    assert(await p.evaluate(()=>matchesPrivate()));
  }
});

test('native keyboard path, labelled controls, 90 s priority and no stray submit',async t=>{
  const p=await cold(t,390,844);
  for(let i=0;i<10&&!await p.isVisible('[data-mode=join]:focus');i++)await press(p,'Tab');
  assert(await p.isVisible('[data-mode=join]:focus-visible'));await press(p,'Enter');
  for(const id of ['callsign','address','code','port','join'])await tab(p,'#'+id);
  await press(p,'ArrowDown');assert.equal(await p.inputValue('#join'),'0');
  assert(await p.getByRole('group',{name:/crew.*3–12.*including you.*4\+ advised/i}).isVisible());
  assert(await p.getByRole('status',{name:/crew size/i}).isVisible());
  await tab(p,'[data-count="-1"]');await press(p,'Enter');await count(p,3);
  await tab(p,'[data-count="1"]');await p.keyboard.down('Space');await p.keyboard.down('Space');
  await p.keyboard.up('Space');await count(p,4);
  await p.keyboard.down('Enter');await p.keyboard.down('Enter');await p.keyboard.up('Enter');await count(p,5);
  for(let n=6;n<=12;n++)await press(p,'Space');
  await count(p,12);await shot(p,'narrow-rival-12');
  await tab(p,'#launch');await tab(p,'[data-count="1"]',true);await tab(p,'[data-count="-1"]',true);await tab(p,'#join',true);
  await press(p,'ArrowDown');await tab(p,'#joinId');await tab(p,'#launch');
  await tab(p,'#joinId',true);await tab(p,'#join',true);await press(p,'Home');await tab(p,'#launch');
  await tab(p,'#join',true);await press(p,'ArrowDown');await count(p,12);
  await p.evaluate(()=>fillPrivate());await tab(p,'[data-count="-1"]');await tab(p,'[data-count="1"]');await tab(p,'#launch');
  await start(p,{crew:12},true);
  assert.match(await p.textContent('#note'),/held hand.*90 s.*host time/i);
});

test('one shared count, retained inputs and hull; numbered validation and all other orders',async t=>{
  const p=await cold(t,1366,768);
  assert.deepEqual(await p.locator('[data-mode]').evaluateAll(bs=>bs.map(b=>b.dataset.mode)),['solo','host','join']);
  assert.deepEqual(await p.locator('#join option').evaluateAll(opts=>opts.map(o=>[o.value,o.text])),
    [['-1',"Join the host's crew"],['0','Captain a rival ship'],['1','Join by ship number']]);
  assert.deepEqual(await p.locator('[data-design]').evaluateAll(bs=>bs.map(b=>+b.dataset.design)),[2,5,10,24]);
  await count(p,4);await shot(p,'wide-solo');
  await p.click('[data-design="24"]');await p.click('[data-raid="0"]');await p.click('[data-mode=join]');
  assert(await p.isHidden('#stepper')&&await p.isHidden('#waters')&&await p.isHidden('#joinId'));
  assert.match(await p.textContent('#note'),/same code and port/);await shot(p,'wide-host-crew');
  await choose(p,'1');assert(await p.isHidden('#stepper')&&await p.isVisible('#joinId:required:enabled'));
  assert.equal(await p.inputValue('#joinId'),'');assert.match(await p.textContent('#note'),/Held hand first.*90 s.*host time.*no transfer/);
  await shot(p,'wide-numbered');
  await p.fill('#address','192.0.2.5');await p.fill('#callsign','Brine');await p.fill('#port','39393');await p.evaluate(()=>fillPrivate());
  const cfg={name:'Brine',address:'192.0.2.5',port:39393,design:24,raid:false,crew:5};
  for(const value of ['','0','-1','1.5','2147483648','1e2']){
    await p.fill('#joinId',value);await p.click('#launch');assert(await p.isVisible('#joinId:focus'));
    assert(await p.isHidden('#loading'));assert.deepEqual(await p.evaluate(()=>orders),[]);
  }
  await p.fill('#joinId','0');await choose(p,'0');
  assert(await p.isHidden('#joinId:disabled')&&await p.evaluate(()=>!document.getElementById('joinId').willValidate));
  assert(await p.isVisible('#stepper')&&await p.isHidden('#waters'));
  await step(p,1);await count(p,5);await start(p,cfg);
  await choose(p,'-1');assert(await p.isHidden('#stepper'));await start(p,{...cfg,join:-1});
  await choose(p,'1');assert.equal(await p.inputValue('#joinId'),'0');
  await p.fill('#joinId','2147483647');await start(p,{...cfg,join:2147483647});
  await choose(p,'0');await p.click('[data-mode=host]');
  assert(await p.isVisible('#waters')&&await p.isHidden('#address')&&await p.isHidden('#join'));
  await count(p,5);await step(p,1);await start(p,{...cfg,mode:'host',join:-1,crew:6});
  await p.click('[data-mode=solo]');assert(await p.isHidden('#code')&&await p.isVisible('#waters'));
  await count(p,6);await step(p,-1);await start(p,{...cfg,mode:'solo',join:-1});
  await p.click('[data-mode=join]');assert.equal(await p.inputValue('#join'),'0');await count(p,5);await start(p,cfg);
  assert(await p.evaluate(()=>matchesPrivate()));
  assert.equal(await p.locator('#stepper').count(),1);assert.equal(await p.locator('[data-count]').count(),2);
  await p.evaluate(()=>link.onclose({code:1006}));
  assert(await p.isVisible('#reloadFlight')&&await p.isHidden('#stepper'));
  assert(await p.evaluate(()=>!document.getElementById('code').value));
});

test('declined host berth → retry as rival without losing form data',async t=>{
  const p=await cold(t,1280,720);
  await p.click('[data-mode=join]');await p.click('[data-design="5"]');
  await p.fill('#callsign','Echo');await p.evaluate(()=>fillPrivate());
  const cfg={name:'Echo',design:5};
  await start(p,{...cfg,join:-1},false,'No host ship • captain a rival ship or join by HUD #');
  assert(await p.isHidden('#stepper')&&await p.isVisible('#menu.join #launch:enabled'));
  await choose(p,'0');assert(!await p.isVisible('#note.bad'));
  assert.match(await p.textContent('#note'),/held hand.*90 s/i);
  assert(await p.evaluate(()=>matchesPrivate()));
  for(let i=4;i<7;i++)await step(p,1);
  await count(p,7);await start(p,{...cfg,crew:7});
});

function measure(){
  const q=s=>document.querySelector(s),rect=s=>q(s).getBoundingClientRect();
  const ink=s=>{const a=document.createRange();a.selectNodeContents(q(s));return a.getBoundingClientRect();};
  const errors=[];
  for(const b of document.querySelectorAll('.manifest button,.manifest input,.manifest select,#ships button')){
    if(!b.getClientRects().length)continue;
    const r=b.getBoundingClientRect(),id=b.id||b.dataset.mode||b.dataset.count||b.dataset.design;
    if(r.top<0||r.left<0||r.right>innerWidth||r.bottom>innerHeight)errors.push('outside '+id);
    for(const x of [.1,.5,.9])if(!b.contains(document.elementFromPoint(r.x+r.width*x,r.y+r.height/2)))errors.push('blocked '+id);
  }
  const rival=q('#join').value==='0';
  if(rival){
    for(const s of ['#crewLabel','#count'])if(parseFloat(getComputedStyle(q(s)).fontSize)<10)errors.push('small text '+s);
    if(rect('#crewLabel').height>parseFloat(getComputedStyle(q('#crewLabel')).lineHeight)+1)errors.push('wrapped label');
    if(rect('#count').height>rect('#stepper').height||rect('#count').width===0)errors.push('count overflow');
    if(rect('#stepper').bottom>rect('#launch').top||rect('#join').bottom>rect('#crewLabel').top)errors.push('crew overlap');
    if(rect('#stepper').width!==rect('#join').width)errors.push('misaligned fields');
  }
  const heading=rect('.wordmark').height?rect('.wordmark'):rect('#modes'),header=rect('header');
  // Short landscape places the tools to the right, in the same row as the tabs.
  const topGap=innerWidth<=innerHeight?rect('#modes').top-rect('#registry').bottom:
    heading.right<=header.left?Math.min(heading.top,header.left-heading.right):heading.top-header.bottom;
  const bottomGap=rect('#selection').top-ink('#note').bottom;
  return {height:rect('.manifest').height,topGap,bottomGap,errors};
}

test('cold compact view; rival controls stay inside the numbered-join height budget',async t=>{
  const p=await cold(t,800,520);await p.click('[data-mode=join]');await choose(p,'0');
  for(let i=4;i<12;i++)await step(p,1);
  await shot(p,'compact-rival-12');
  const problems=[];
  for(const [width,height] of [[800,520],[800,500],[800,600],[640,480],[720,540],[768,576],[854,480],[960,540],[980,640],[981,641],[1024,768],[1152,648],[1280,720],
    [1366,768],[1440,900],[1600,900],[1920,1080],[2560,1080],[2560,520],[320,568],[360,640],[375,667],[360,740],[390,844],[412,915],[768,1024],[810,960],
    [800,450],[1024,600],[960,720],[1280,800],[1440,810],[1360,640],[1280,671],[1024,671],[1000,700],[1200,675],[900,671],[2560,720],
    [480,640],[600,800],[800,800],[1024,1024],[1280,1024],[1536,864],[1920,1200],[3440,1440],[3840,2160],
    [2560,500],[2560,671],[2560,768],[2560,800],[2560,900],[1366,671],[1280,690],[1024,700],[1366,700],[1280,750],[799,799],[900,900],[980,980],
    [768,500],[780,520],[768,512],[740,500],[720,520],[768,600],[790,671],[900,520],[896,414],[812,375],[844,390],[667,375],[640,360]]){
    await p.setViewportSize({width,height});await p.evaluate(()=>document.fonts.ready);
    await choose(p,'1');const numbered=await p.evaluate(measure);
    await choose(p,'0');const rival=await p.evaluate(measure);
    if(width===320||width===854||width===640&&height===360||width===2560&&height===671||width===800&&height===800)await shot(p,`rival-${width}x${height}`);
    const errors=[...rival.errors];
    if(rival.height>numbered.height+.1)errors.push('taller than numbered');
    if(rival.topGap<0||rival.bottomGap<0)errors.push('title or note overlap');
    const view={width,height,numbered,rival};record(view);
    if(errors.length)problems.push([width,height,errors]);
  }
  assert.deepEqual(problems,[]);
});
