// Fixed candidate and loopback port. Never attach to a listener already there.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createHash} from 'node:crypto';
import {once} from 'node:events';
import {cpSync, lstatSync, mkdirSync, mkdtempSync, readFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

const evidence = fileURLToPath(new URL('../../Evidence/', import.meta.url));
const port = 39427, host = '127.0.0.1';
export const stage = {url:`http://${host}:${port}/`, candidate:'Stage-H'};
export function stageFolder() {
  const parent = join(evidence,'ScreenQA');
  mkdirSync(parent,{recursive:true});
  return mkdtempSync(join(parent,new Date().toISOString().replace(/[:.]/g,'-')+'-'));
}

export async function launchStage(folder,run) {
  const probe=createServer().listen({host,port,exclusive:true});
  await once(probe,'listening');
  await new Promise(resolve=>probe.close(resolve));
  const original=join(evidence,'Builds',stage.candidate);
  const cwd=join(folder,'temp',stage.candidate), site=join(cwd,'Flight'), saves=join(folder,'saves');
  cpSync(original,cwd,{recursive:true,force:false,errorOnExist:true,filter:path=>{
    assert(!lstatSync(path).isSymbolicLink(),'A QA copy cannot contain links');
    return true;
  }});
  const hash=path=>createHash('sha256').update(readFileSync(path)).digest('hex');
  const manifest=JSON.parse(readFileSync(join(cwd,'flight-build.json'),'utf8'));
  for(const [file,digest] of Object.entries(manifest)) assert.equal(hash(join(site,file)),digest,file);
  run.sha256={dll:hash(join(cwd,'SolarCutthroats.dll')),flight:manifest['flight.js']};
  assert.equal(run.sha256.dll,hash(join(original,'SolarCutthroats.dll')));
  mkdirSync(saves);
  run.args=['SolarCutthroats.dll','--site',site,'--no-browser','--port',String(port),'--saves',saves];
  const child=spawn('dotnet',run.args,{cwd,windowsHide:true,stdio:['ignore','pipe','inherit']});
  run.pid=child.pid;
  const terminate=()=>{if(child.pid && child.exitCode===null && child.signalCode===null) child.kill();};
  process.once('exit',terminate);
  child.once('exit',()=>process.off('exit',terminate));
  const stop=async()=>{
    if(child.pid && child.exitCode===null && child.signalCode===null) {
      const exit=once(child,'exit');
      terminate();
      await exit;
      run.stopped=true;
    }
  };
  try {
    await new Promise((resolve,reject)=>{
      const timer=setTimeout(()=>reject(Error('No startup banner from Stage-H')),30000);
      const end=err=>{clearTimeout(timer);err?reject(err):resolve();};
      child.once('error',end);
      child.once('exit',code=>end(Error('Stage-H exited: '+code)));
      let text='';
      child.stdout.on('data',chunk=>{
        text=(text+chunk).slice(-512);
        if(text.includes('SOLAR CUTTHROATS   /   '+stage.url.slice(0,-1))) end();
      });
    });
    return stop;
  } catch(error) {await stop();throw error;}
}
