// Exercise the real Flight Readout and stylesheet offline. Do not start flight.js or a networking client.
import assert from 'node:assert/strict';
import {join} from 'node:path';
import {readFileSync} from 'node:fs';
import {createRequire} from 'node:module';

function inspect(name) {
  const packet = window.paint(name), {ui:v}=packet;
  const id = key=>document.getElementById(key);
  const box = e=>e.getBoundingClientRect();
  const panel = id('choices'), buttons = [...panel.children], faults = [];
  const check = (ok,why)=>{ if(!ok)faults.push(why); };
  const inside = (a,b)=>a.left>=b.left-1 && a.right<=b.right+1 && a.top>=b.top-1 && a.bottom<=b.bottom+1;
  const viewport = {left:0,top:0,right:innerWidth,bottom:innerHeight};
  const center = rect=>document.elementFromPoint((rect.left+rect.right)/2,(rect.top+rect.bottom)/2);
  let count=0, glyphRuns=0, tags=0;
  function visible(e,bounds) {
    if(!e.textContent)return;
    const range = document.createRange();
    range.selectNodeContents(e);
    for(const r of range.getClientRects()) {
      if(!r.width || !r.height)continue;
      glyphRuns++;
      check(inside(r,bounds) && inside(r,viewport) && e.contains(center(r)),'text clipped/covered: '+e.textContent);
    }
    for(const m of e.textContent.matchAll(/(?:#|\b[PB])\d+\b/g)) {
      range.setStart(e.firstChild,m.index);range.setEnd(e.firstChild,m.index+m[0].length);
      const runs = [...range.getClientRects()].filter(r=>r.width);
      check(runs.length>0 && runs.every(r=>inside(r,bounds) && Math.abs(r.top-runs[0].top)<1),'split ID '+m[0]);tags++;
    }
  }
  check(!id('tray').hidden && id('sheet').textContent===v.heading,'panel');
  check(id('ownCode').textContent.endsWith('/  #'+v.ship),'own ship');
  check(id('target').textContent===v.target && id('detail').textContent.startsWith(v.details),'lock and quote');
  for(const [k,parent] of [['ownCode','vessel'],['wallet','vessel'],['target','lock'],['detail','lock']])visible(id(k),box(id(parent)));
  check(buttons.length===v.items.length,'row count');
  check(panel.scrollWidth<=panel.clientWidth+1 && panel.clientHeight>0,'panel horizontal overflow or no space');
  for(const [i,item] of v.items.entries()) {
    const b=buttons[i], [label,sub]=b.children;
    check(b.dataset.key===item.key && label.textContent===item.text && sub.textContent===item.sub,'row identity '+item.key);
    check(b.classList.contains('on')===(item.tone===1),'highlight '+item.key);
    // A scroll row only needs to be fully visible at one attainable position.
    const start=box(b),clip=box(panel);
    panel.scrollTop+=(start.top+start.bottom-clip.top-clip.bottom)/2;
    const r=box(b);
    check(inside(r,clip) && inside(r,box(id('tray'))) && inside(r,viewport),'unreachable row '+item.text);
    if(item.key) {
      check(b.matches('button:enabled') && center(r)?.closest('button')===b,'wrong centre hit '+item.key);
      count++;
    }
    visible(label,r);visible(sub,r);
  }
  panel.scrollTop=0;
  return {name,rows:buttons.length,hits:count,glyphRuns,tags,scrollHeight:panel.clientHeight,faults};
}

async function pointer(page,record,mode) {
  const prepare = await page.evaluate(({kind,key,mode})=>{
    const p=window.paint('before-'+kind,mode.startsWith('bound')?key:null);
    const index=p.ui.items.findIndex(r=>r.key===key);
    const el=document.getElementById('choices').children[index];
    el.scrollIntoView({block:'center'});
    window.down=el;window.keys=[];
    const b=el.getBoundingClientRect();
    return {x:b.left+b.width/2,y:b.top+b.height/2,first:el.dataset.key,caption:el.innerText};
  },{kind:record.kind,key:record.drawn.key,mode});
  await page.mouse.move(prepare.x,prepare.y);await page.mouse.down();
  const repaint = await page.evaluate(({kind,key,mode})=>{
    const name=(mode.endsWith('control')?'before-':'swap-')+kind;
    window.paint(name,mode.startsWith('bound')?key:null);
    const hover=document.elementFromPoint(...window.hit)?.closest('button');
    return {same:window.down===hover,second:hover?.dataset.key,caption:hover?.innerText};
  },{kind:record.kind,key:record.drawn.key,mode});
  await page.mouse.up();
  const clicks = await page.evaluate(()=>window.keys);
  if(mode.endsWith('control'))assert.deepEqual(clicks,[prepare.first],record.kind+' fresh pointer control');
  if(mode==='bound')assert.deepEqual(clicks,[],record.kind+' changed recipient must not issue a click');
  return {kind:record.kind,mode,prepare,repaint,clicks};
}

export async function audit({root,stage,out,frames,races}) {
  const {chromium}=createRequire(join(root,'Playtest/package.json'))('playwright-core');
  const source=file=>readFileSync(join(root,'Playtest/src',file),'utf8');
  const doc=source('index.html');
  const game=doc.slice(doc.indexOf('<div id="game"'),doc.indexOf('<div id="pause"')).replace('id="game" hidden','id="game"');
  assert(game.includes('id="choices"'));
  const css=source('style.css').replace(/url\((fonts\/[\w-]+\.woff2)\)/g,(_,f)=>`url(data:font/woff2;base64,${readFileSync(join(stage,'Flight',f)).toString('base64')})`);
  const executablePath=process.env.GAME_BROWSER || join(process.env.ProgramFiles,'Google/Chrome/Application/chrome.exe');
  const browser=await chromium.launch({executablePath,headless:true,args:['--disable-gpu','--disable-webgl','--disable-background-networking','--disable-sync','--no-first-run','--host-resolver-rules=MAP * ~NOTFOUND']});
  try {
    const context=await browser.newContext({offline:true,serviceWorkers:'block',deviceScaleFactor:1});
    const page=await context.newPage(),errors=[];
    page.on('pageerror',e=>errors.push(String(e)));
    page.on('request',r=>errors.push('Request '+r.url().slice(0,60)));
    page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
    await page.setContent(`<!doctype html><html lang="en"><meta charset="utf-8"><style>${css}</style><body>${game}</div></body></html>`);
    await page.evaluate(async ({frames,src})=>{
      const {Readout}=await import(src);
      const hud=new Readout(),byName=new Map(frames.map(p=>[p.name,p]));
      window.paint=(name,boundKey)=>{
        const p=byName.get(name);
        const hand=p.world.people.find(h=>h.id===p.id),ship=p.world.ships.find(s=>s.id===hand.ship);
        let ui=p.ui;
        if(boundKey)ui={...ui,items:ui.items.map(r=>r.key===boundKey?{...r,key:r.key+':'+ui.locked}:r)};
        hud.paint({...p,ui},ship,hand,'',0,{x:0,y:0});
        return p;
      };
      document.addEventListener('pointerdown',e=>{window.hit=[e.clientX,e.clientY];});
      document.addEventListener('click',e=>{
        const b=e.target.closest('button');if(b)window.keys.push(b.dataset.key);
      });
      window.paint(frames[0].name);
      await Promise.all([...document.fonts].map(f=>f.load()));await document.fonts.ready;
      if([...document.fonts].length!==3)throw Error('Expected all three Flight fonts');
    },{frames,src:'data:text/javascript;base64,'+Buffer.from(source('hud.js')).toString('base64')});
    const measures=[],captures=[],pointers=[];
    for(const [width,height] of [[800,500],[960,540],[1280,720],[1920,1080]]) {
      await page.setViewportSize({width,height});
      for(const f of frames) {
        if(!f.ui.tab)continue;
        const stats=await page.evaluate(inspect,f.name);
        measures.push({width,height,...stats});
        if(width===800 && ['replacements','crew-names','split-Iron-2','before-replacement','swap-replacement','synthetic-crew','long-crew'].includes(f.name)) {
          const file=f.name.replace('split-Iron-2','split-Iron')+'.png';
          await page.screenshot({path:join(out,file),animations:'disabled'});captures.push(file);
          if(f.name==='crew-names')for(const [target,lang] of [['100005','cjk'],['100008','rtl']]) {
            await page.locator(`[data-key="pick:${target}"]`).evaluate(b=>b.scrollIntoView({block:'center'}));
            const label='crew-'+lang+'.png';
            await page.screenshot({path:join(out,label),animations:'disabled'});captures.push(label);
          }
        }
      }
      if(width===960)for(const record of races.filter(r=>r.redraw && !r.trial))
        for(const mode of ['control','actual','bound-control','bound'])pointers.push(await pointer(page,record,mode));
    }
    assert.deepEqual(errors,[]);
    const failures=measures.filter(m=>m.faults.length);
    const totals=Object.fromEntries(['rows','hits','glyphRuns','tags'].map(k=>[k,measures.reduce((a,m)=>a+m[k],0)]));
    return {version:browser.version(),captures,pointers,totals,views:measures.length,failures,measures};
  } finally {await browser.close();}
}
