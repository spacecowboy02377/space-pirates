// Only borrow an explicitly named, disposable QA URL. Never fall back to a running game.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {existsSync, mkdirSync, mkdtempSync, realpathSync} from 'node:fs';
import {createServer} from 'node:net';
import {dirname, isAbsolute, join, relative, resolve} from 'node:path';
import {fileURLToPath} from 'node:url';

const root = fileURLToPath(new URL('../../',import.meta.url));
const ip = '127.0.0.1', playerPort = 39422;
const protectedPort = port => port === 39175 || port === 39180;
function local(path) {
  const rel = relative(root,path).replaceAll('\\','/');
  assert(rel && !isAbsolute(rel) && !/^(?:\.\.|Unity|Builds(?!\/Milestones\/))(?:\/|$)/i.test(rel),
    'Use a dedicated Flight package or staged player under the project, not a shared build');
  return path;
}
export function target(value='Builds/Milestones/Flight-03') {
  if (/^http:\/\/127\.0\.0\.1:[1-9]\d{3,4}\/?$/.test(value)) {
    const url = new URL(value);
    assert(Number(url.port)>=1024 && !protectedPort(Number(url.port)), 'Reserved port');
    return {url:url.href};
  }
  assert(value && !/^(?:[\\/]{2}|[a-z]+:\/\/)/i.test(value), 'Expected a local Flight folder or dedicated http://127.0.0.1:PORT/');
  const dir = local(realpathSync(local(resolve(root,value))));
  const folder = [dir,join(dir,'Flight'),join(dir,'Builds/Playtest/Flight')].find(p=>existsSync(join(p,'index.html')) && existsSync(join(p,'flight.js')));
  assert(folder, 'Missing Flight site in '+dir);
  const site = local(realpathSync(folder));
  const exe = local(realpathSync(join(dirname(site),'SolarCutthroats.exe')));
  return {exe,site,url:`http://${ip}:${playerPort}/`};
}
export function evidence() {
  const parent = join(root,'Evidence/Lookout');
  mkdirSync(parent,{recursive:true});
  return mkdtempSync(join(parent,new Date().toISOString().replace(/[:.]/g,'-')+'-'));
}
async function available(port) {
  const probe = createServer().listen({host:ip,port,exclusive:true});
  await once(probe,'listening');
  const result = probe.address().port;
  await new Promise(done=>probe.close(done));
  return result;
}
export async function matchPort(url) {
  const port = await available(0);
  assert(!protectedPort(port) && port!==Number(new URL(url).port),'Match port collision');
  return port;
}
export async function launch(selection,folder,info) {
  if (!selection.exe) return async ()=>{};
  await available(playerPort);
  const saves = join(folder,'saves');
  mkdirSync(saves);
  const args = ['--no-browser','--port',String(playerPort),'--saves',saves,'--site',selection.site];
  const child = spawn(selection.exe,args,{cwd:folder,windowsHide:true,stdio:['ignore','pipe','inherit'],
    env:{...process.env,DOTNET_BUNDLE_EXTRACT_BASE_DIR:join(process.env.TEMP,'bundle')}});
  info.pid = child.pid;
  info.args = args;
  // Process cancellation need not unwind the async caller's finally block.
  const terminate = ()=>{if(child.pid && child.exitCode===null && child.signalCode===null)child.kill();};
  process.once('exit',terminate);
  child.once('exit',()=>process.off('exit',terminate));
  const stop = async ()=>{
    if (!child.pid || child.exitCode!==null || child.signalCode!==null) return;
    const closed = once(child,'exit');
    terminate();
    await closed;
    info.stopped = true;
    console.log('Stopped owned player',child.pid);
  };
  try {
    await new Promise((ready,fail)=>{
      const timer = setTimeout(()=>fail(new Error('No private player startup banner')),30000);
      let banner='';
      child.once('error',e=>{clearTimeout(timer);fail(e);});
      child.once('exit',code=>{clearTimeout(timer);fail(new Error('Player exited '+code));});
      child.stdout.on('data',chunk=>{
        banner=(banner+chunk).slice(-512);
        if (banner.includes('SOLAR CUTTHROATS   /   '+selection.url.slice(0,-1))) {clearTimeout(timer);ready();}
      });
    });
    console.log('Launched owned player',child.pid,selection.url);
    return stop;
  } catch (error) {await stop();throw error;}
}
