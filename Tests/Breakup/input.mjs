// Keep the original Stage-P evidence read-only when replaying current Flight.
import assert from 'node:assert/strict';
import {existsSync,mkdirSync,readFileSync,readdirSync,writeFileSync,copyFileSync} from 'node:fs';
import {join,relative} from 'node:path';
import {prepare,root,sha} from '../FleetPerf/site.mjs';
export const current=process.argv.includes('--current')||process.env.BREAKUP_CURRENT==='1';
export const base=join(root,'Evidence/Breakup'),dir=current?join(root,'Evidence/Aftermath/WebGL'):base;
if(current)mkdirSync(dir,{recursive:true});
export const managed=JSON.parse(readFileSync(join(base,'managed.json')));
export const tape=readFileSync(join(base,'tape.jsonl.gz'));
const staged=join(root,managed.stage,'Flight');
assert.equal(sha(tape),managed.gzip);
assert.equal(sha(readFileSync(join(staged,'flight.js'))),managed.js);
const src=join(dir,'source');
export const fileFor=path=>current&&['style.css','index.html','mark.svg'].includes(path)?join(src,path):join(staged,path);
export const verifyAssets=(served,manifest)=>{
 for(const [name,digest] of Object.entries(served)){
  const file=fileFor(name);assert(existsSync(file),name);assert.equal(sha(readFileSync(file)),digest,name);
  if(file.startsWith(staged))assert.equal(digest,manifest[name],name);
 }
};
export async function source(freeze=false){
 if(current){
  if(freeze){
   const live=join(root,'Playtest/src'),files=readdirSync(live).filter(f=>/\.(js|css|html|svg)$/.test(f));
   const digest=Object.fromEntries(files.map(f=>[f,sha(readFileSync(join(live,f)))]));
   mkdirSync(src,{recursive:true});
   for(const f of files)copyFileSync(join(live,f),join(src,f));
   writeFileSync(join(dir,'source.json'),JSON.stringify(digest,null,2));
  }
  for(const [f,digest] of Object.entries(JSON.parse(readFileSync(join(dir,'source.json')))))assert.equal(sha(readFileSync(join(src,f))),digest,f);
 }
 const site=await prepare(managed.stage,current?relative(root,src):null);
 if(!current)assert.equal(sha(site.original),managed.js);
 return site;
}
// A cold viewer cannot recover the erased v. Compare the seven independent
// vertex poses after removing ONLY the authoritative rigid drift of the warm run.
export function drift(run){
 if(!current)return [0,0,0];
 const loss=run.find(s=>s.tag==='lost'),late=run.find(s=>s.tag==='age153');
 const dt=(late.frame-loss.frame)/30,v=loss.velocity;
 return loss.mode===3?[-v.x*dt,v.y*dt,v.z*dt]:[0,0,0];
}
