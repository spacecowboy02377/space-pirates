// Compose camera studies with real pointer and wheel input. No writes to gameplay state.
import {chromium} from 'playwright-core';
import {mkdirSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
const dir=fileURLToPath(new URL('../../Evidence/Studies/',import.meta.url));mkdirSync(dir,{recursive:true});
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--enable-webgl','--ignore-gpu-blocklist']});
try{
 const page=await browser.newPage({viewport:{width:1440,height:810}});
 await page.goto('http://127.0.0.1:39175/');await page.waitForSelector('#launch:enabled');
 for(let d of [2,24]){
  await page.click(`[data-design="${d}"]`);await page.click('#launch');await page.waitForSelector('#game',{timeout:45000});
  await page.waitForFunction(n=>document.querySelector('#ownCode').innerText.includes(String(n).padStart(2,'0')),d);await page.waitForTimeout(550);
  let [az,el,zm]=process.argv.slice(2).length?process.argv.slice(2).map(Number):[38,24,67];
  for(const [a,e,z] of [[55,30,67],[65,36,70],[77,25,69],[102,29,68],[115,35,74],[80,39,76],[-42,32,69],[-81,26,64]]){
   await page.mouse.move(775,374);await page.mouse.down({button:'right'});await page.mouse.move(775+(a-az)/.26,374+(e-el)/.21,{steps:3});await page.mouse.up({button:'right'});await page.mouse.wheel(0,(z-zm)/.043);az=a;el=e;zm=z;
   await page.waitForTimeout(300);await page.screenshot({path:dir+`${d}-${a}_${e}_${z}.jpg`,quality:89});
  }
  await page.keyboard.press('Escape');await page.click('#leave');
 }
}finally{await browser.close();}
