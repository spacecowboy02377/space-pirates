import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {mkdirSync, mkdtempSync} from 'node:fs';
import {resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createRequire} from 'node:module';

const require = createRequire(new URL('../../Playtest/package.json', import.meta.url));
const {chromium} = require('playwright-core');
const root = fileURLToPath(new URL('../../', import.meta.url));
const output = resolve(root, 'Evidence/ViewAccess');
const exe = resolve(root, 'Builds/Milestones/Flight-03/Builds/Playtest/SolarCutthroats.exe');

export function flight(address) {
  if (!/^http:\/\/127\.0\.0\.1:[1-9]\d{3,4}\/?$/.test(address)) throw Error('Supply a disposable http://127.0.0.1:PORT/ Flight root');
  const url = new URL(address);
  if (['39175', '39180'].includes(url.port)) throw Error('Reserved Flight instance');
  return url.href;
}

// Wait for the banner of *our own* process. Never fall back to another running copy.
async function ready(child, origin) {
  await new Promise((ok, fail) => {
    const timeout = setTimeout(() => fail(Error('Flight-03 did not start')), 20000);
    let log = '';
    child.stdout.on('data', bytes => {
      log += bytes;
      if (log.includes(origin)) { clearTimeout(timeout); ok(); }
    });
    child.once('error', e => { clearTimeout(timeout); fail(e); });
    child.once('exit', n => { clearTimeout(timeout); fail(Error(`Flight-03 exited ${n}: ${log}`)); });
  });
}

export async function open(target) {
  const owned = target === '--flight03';
  const url = flight(owned ? 'http://127.0.0.1:39424/' : target);
  const origin = new URL(url).origin;
  mkdirSync(output, {recursive:true});
  const folder = mkdtempSync(resolve(output, owned ? 'Flight-03-' : 'QA-'));
  let child, browser;
  const stop = () => { if (child?.pid && child.exitCode === null && !child.signalCode) child.kill(); };
  const close = async () => {
    try { await browser?.close(); }
    finally {
      if (child?.pid && child.exitCode === null && !child.signalCode) {
        const exit = once(child, 'exit');
        stop(); await exit;
      }
      process.off('exit', stop);
    }
  };
  try {
    if (owned) {
      const saves = resolve(folder, 'saves');
      mkdirSync(saves);
      child = spawn(exe, ['--no-browser','--port','39424','--saves',saves],
        {cwd:folder, windowsHide:true, stdio:['ignore','pipe','inherit']});
      process.once('exit', stop);
      await ready(child, origin);
    }
    browser = await chromium.launch({headless:true,
      executablePath:process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-audio-input',
            '--disable-background-networking','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1']});
    const page = await browser.newPage({viewport:{width:1280,height:720}, permissions:[], serviceWorkers:'block'});
    const errors = [];
    await page.route('**/*', route => {
      if (new URL(route.request().url()).origin === origin) return route.continue();
      errors.push('Blocked unexpected request');
      return route.abort();
    });
    await page.routeWebSocket('**/*', ws => {
      if (ws.url() === `ws://${new URL(url).host}/flight`) ws.connectToServer();
      else { errors.push('Blocked unexpected socket'); return ws.close(); }
    });
    page.on('pageerror', error => errors.push(error.message));
    page.on('console', msg => { if (msg.type()==='error') errors.push(msg.text().slice(0,350)); });
    page.on('response', r => { if (r.status() >= 400) errors.push(`${r.status()} ${r.url()}`); });
    page.setDefaultTimeout(7500);
    await page.goto(url);
    await page.waitForSelector('#launch:enabled');
    await page.click('#menu .sound');
    await page.locator('#menu .sound').filter({hasText:/sound off/i}).waitFor();
    await page.locator('#menu .quality').dblclick({delay:85});
    await page.locator('#menu .quality').filter({hasText:/lean/i}).waitFor();
    console.log('ViewAccess', url, folder, child?.pid || 'external QA');
    return {page, close, folder, info:{url, source:owned ? exe : 'passed QA URL', chrome:browser.version(), errors}};
  } catch (error) { await close(); throw error; }
}
