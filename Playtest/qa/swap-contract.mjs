// Reopen a signed prize from Raid in Free sail. Use only with a disposable save root.
import {chromium} from 'playwright-core';
import {fileURLToPath} from 'node:url';
import {mkdirSync,mkdtempSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';

const url=new URL(process.argv[2]);
assert(process.argv.includes('--disposable')&&url.hostname==='127.0.0.1'&&url.protocol==='http:'&&url.port&&url.pathname==='/'&&!url.username&&!url.password,'Supply the loopback QA URL and --disposable. Test will change the 05 save.');
const base=fileURLToPath(new URL('../../Evidence/BridgeDeck/',import.meta.url));mkdirSync(base,{recursive:true});
const out=mkdtempSync(join(base,'Factor-'));
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--mute-audio','--enable-webgl','--disable-renderer-backgrounding']});
const records=[],errors=[];
let p;
async function waitFor(q,phrase){await p.waitForFunction(([q,t])=>document.querySelector(q)?.innerText.toLowerCase().includes(t.toLowerCase()),[q,phrase],{timeout:8000});}
const option=k=>p.locator('#choices button[data-key="'+k+'"]');
const key=k=>p.keyboard.press(k);
async function walk(k,arrived){
 await p.keyboard.down(k);
 try{await arrived();}finally{await p.keyboard.up(k);}
}
async function market(raid,expected){
 p=await browser.newPage({viewport:{width:1280,height:720}});
 p.on('pageerror',e=>errors.push(String(e)));
 p.setDefaultTimeout(7000);
 await p.addInitScript(()=>{localStorage.setItem('sc-muted','1');localStorage.setItem('sc-quality','0');});
 await p.goto(url.href);await p.waitForSelector('#launch:enabled');
 await p.click('[data-design="5"]');await p.click(`[data-raid="${+raid}"]`);await p.click('#launch');
 await p.waitForSelector('#game:not([hidden])',{timeout:60000});await waitFor('#berth','Helm');
 await key('o');await waitFor('#alarm','serviced');await key('g');await waitFor('#berth','Anchorage');
 await walk('w',()=>option('buy:4').waitFor());
 await walk('d',()=>expected?waitFor('#choices','Signed'):option('quest:3').waitFor());
 if(expected)await waitFor('#choices',expected);
}
async function capture(step,ids){
 const sheet=await p.locator('#choices').innerText(),wallet=await p.locator('#wallet').innerText();
 const offers=await p.locator('#choices button[data-key^="quest:"]').evaluateAll(rows=>rows.map(row=>row.dataset.key));
 records.push({step,sheet,wallet,offers});
 await p.screenshot({path:join(out,step+'.png')});
 assert.deepEqual(offers,ids.map(id=>'quest:'+id),step+' available jobs');
 assert.match(wallet,/250\s*cr\s*·\s*0\s*hold/i,'A contract change cannot transfer credits');
}
async function leave(){await key('Escape');await p.click('#leave');await p.waitForSelector('#menu:visible');await p.close();p=null;}
try{
 await market(true,'');await capture('01-First-visit',[1,2,3]);
 await option('quest:3').click();await waitFor('#choices','Signed');await capture('02-Raid',[]);await leave();
 await market(false,'Take a prize');await waitFor('#choices','Swap to');await waitFor('#choices','175 on sale');await capture('03-Peaceful',[1,2]);
 await option('quest:2').click();await waitFor('#choices','Gold run');await p.waitForSelector('[data-key="quest:2"]',{state:'detached'});
 await capture('04-Swap',[]);await leave();
 await market(true,'Gold run');await capture('05-Reload',[]);await leave();assert.deepEqual(errors,[]);
 console.log('PASS real factor: kept active Raid prize; swapped in Free sail; gold restored in Raid, wallet unchanged');
} catch(e){if(p&&!p.isClosed())await p.screenshot({path:join(out,'failed.png')}).catch(()=>{});throw e;}
finally{writeFileSync(join(out,'proof.json'),JSON.stringify({records,errors},null,2));console.log('Evidence:',out);await browser.close();}
