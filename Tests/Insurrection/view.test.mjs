// node Tests/Insurrection/view.test.mjs run-…  (file: only, fresh headless profile)
import assert from 'node:assert/strict';
import {existsSync,mkdtempSync,readFileSync,readdirSync,rmSync} from 'node:fs';
import {join} from 'node:path';
import {pathToFileURL} from 'node:url';
import {createRequire} from 'node:module';
import {root,verify} from './verify.mjs';
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');
const id=process.argv[2]||readdirSync(root).filter(n=>n.startsWith('run-')).sort().at(-1);assert.match(id,/^run-[\w-]+$/);
const folder=join(root,id,'proof');
const r=JSON.parse(readFileSync(join(folder,'match.json'),'utf8'));
assert.equal(r.result,'PASS');const receipt=verify(r,folder);
const tmp=mkdtempSync(join(root,'viewer-'));
process.env.TMPDIR=process.env.TMP=process.env.TEMP=tmp;
let browser;
try {
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--disable-audio-input','--mute-audio','--host-resolver-rules=MAP * ~NOTFOUND']});
  const page=await browser.newPage({viewport:{width:1440,height:920},offline:true,permissions:[],serviceWorkers:'block'});
  const errors=[];
  page.on('pageerror',e=>errors.push(String(e)));
  page.on('request',req=>{if(!req.url().startsWith('file:'))errors.push(req.url());});
  page.on('console',msg=>{if(msg.type()==='error')errors.push(msg.text());});
  await page.goto(pathToFileURL(join(folder,'replay.html')).href);
  let count=0,previous=-1;
  for(const [name,f] of Object.entries(r.frames)) {
    assert.equal(await page.inputValue('select'),name);
    assert.equal(await page.locator('tbody tr').count(),r.contexts);
    const hits=r.hits.filter(h=>h.ms>previous && h.ms<=f.ms);
    assert.deepEqual(await page.locator('li.hit span').allTextContents(),hits.map(h=>`${h.who} → ${h.target}   ${h.before} → ${h.after} HP`));
    previous=f.ms;
    for(const person of f.server.guests) {
      const row=page.locator('tbody tr').filter({hasText:`P${person.id} ${person.name}`});
      assert.equal(await row.locator('td').last().innerText(),String(Math.ceil(person.hp)));
      assert.equal(await row.locator('td').nth(2).innerText(),person.rebel?'Rebel':'Crew');
    }
    for(const who of Object.keys(f.photos)) {
      await page.locator(`button[data-who="${who}"]`).click();
      const img=page.locator('main img');
      assert.equal(await img.getAttribute('src'),`${name}-${who}.png`);
      assert.equal(await img.evaluate(async el=>{await el.decode();return el.naturalWidth;}),r.viewport.width);
      count++;
    }
    if(name==='08-intercept' && !existsSync(join(folder,'inspector.png'))) {
      await page.locator('button[data-who="Vale"]').click();
      await page.locator('main img').evaluate(el=>el.decode());
      await page.screenshot({path:join(folder,'inspector.png')});
    }
    await page.keyboard.press('ArrowRight');
  }
  assert.equal(count,receipt.screenshots);
  assert.equal(await page.inputValue('select'),'11-watch');
  await page.keyboard.press('ArrowLeft');assert.equal(await page.inputValue('select'),'10-suppressed');
  await page.selectOption('select','04-sight');
  await page.locator('button[data-who="Rook"]').click();
  assert.equal(await page.getAttribute('main img','src'),'04-sight-Rook.png');
  await page.setViewportSize({width:390,height:844});
  assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'Phone overflow');
  assert.deepEqual(errors,[]);console.log('PASS',count,'PNG perspectives, offline Chrome, keyboard, navigation and mobile width');
} finally {
  await browser?.close();rmSync(tmp,{recursive:true,force:true,maxRetries:5});
}
