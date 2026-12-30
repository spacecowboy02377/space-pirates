import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {copyFileSync,mkdirSync,mkdtempSync,readFileSync,readdirSync,rmSync} from 'node:fs';
import {join,relative} from 'node:path';
import {gunzipSync} from 'node:zlib';
import {local,root,prepare,sha} from '../FleetPerf/site.mjs';

export const here=join(root,'Tests/LeanScene'), output=join(root,'Evidence/LeanScene');
export const stage=local(root,'Evidence/Builds/Stage-L');
const tapePath=local(root,'Evidence/FleetPerf/I-match-fleet/replay.tsv.gz');
const read=(path)=>readFileSync(path,'utf8');
function positions(tmp){
  const sdk='C:/Program Files/dotnet', ref=join(sdk,'packs/Microsoft.NETCore.App.Ref/8.0.15/ref/net8.0');
  const env={...process.env,DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_CLI_HOME:tmp,DOTNET_NOLOGO:'1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE:'1',TEMP:tmp,TMP:tmp,TMPDIR:tmp};
  function run(args){
    const p=spawnSync('dotnet',args,{env,cwd:tmp,windowsHide:true,encoding:'utf8',maxBuffer:16*1024*1024});
    assert.equal(p.status,0,p.error?.message??(p.stderr+p.stdout).slice(0,2048));return p.stdout;
  }
  copyFileSync(join(stage,'SolarCutthroats.dll'),join(tmp,'SolarCutthroats.dll'));
  run([join(sdk,'sdk/8.0.408/Roslyn/bincore/csc.dll'),'-nologo','-noconfig','-nostdlib+','-out:Positions.dll','-target:exe',
    ...readdirSync(ref).filter(f=>f.endsWith('.dll')).map(f=>'-r:'+join(ref,f)),'-r:SolarCutthroats.dll',join(here,'Positions.cs')]);
  return run(['exec','--runtimeconfig',join(stage,'SolarCutthroats.runtimeconfig.json'),'Positions.dll']).replaceAll('\r','');
}
function options(js){
  const signatures={choices:/\["Lean","High","Cinema"\]/,defaultHigh:/getItem\("sc-quality"\)\?\?1/,dpr:/\[1,1\.25,2\]\[this\.level\]/,
    pixels:/\[1280\*720,1920\*1080,2560\*1440\]\[this\.level\]/,aa:/antialias:!0,powerPreference:"high-performance"/,
    shadow:/this\.r\.shadowMap\.enabled=\w>0/,shadowSize:/===2\?3072:1536/,range:/this\.level\?1e3:640/,
    direct:/if\(!this.level\)\{this.r.setRenderTarget\(null\),this.r.render\(\w,\w\);return\}/,
    globe:/\(1,192,128\)/,haze:/,144,88\)/};
  return {hash:sha(js),matched:Object.fromEntries(Object.entries(signatures).map(([key,re])=>{
    const matches=[...js.matchAll(new RegExp(re,'g'))];assert.equal(matches.length,1,key);
    return [key,{index:matches[0].index,text:matches[0][0]}];
  }))};
}
export async function inputs(){
  mkdirSync(output,{recursive:true});
  const site=await prepare(stage),manifest=JSON.parse(read(join(stage,'flight-build.json')));
  assert.equal(sha(site.original),'d79d6c4c5d42334aead7dfdc858964bd4f518b1df8daf41fde5acff01ee329aa');
  assert.equal(sha(readFileSync(join(stage,'flight-build.json'))),'a03d3bd92f2e72ae43d5562e3901ffb70bf5cc94b1fab4b460e8665053e1bbaa');
  assert.equal(sha(readFileSync(join(stage,'SolarCutthroats.dll'))),'04e4fd5bc47ee893a31d131c0b89ad32993d33707c757403cbe871db4b9c7624');
  for(const [name,digest] of Object.entries(manifest))assert.equal(sha(readFileSync(local(site.root,name))),digest,name);
  const tape=readFileSync(tapePath);assert.equal(sha(tape),'97f59fac64f1d2a500cc4c14b1ca61ead2455c725b71dbfb1644e624818e3fcd');
  const data={};for(const line of gunzipSync(tape).toString().trim().split('\n')){
    const [tag,text]=line.split('\t');if(['range','packed'].includes(tag))(data[tag]??=[]).push(text);
  }
  const tmp=mkdtempSync(join(output,'.position-'));let extra;
  try{extra=positions(tmp);}finally{rmSync(tmp,{recursive:true,force:true,maxRetries:3});}
  for(const line of extra.trim().split('\n')){const [tag,text]=line.split('\t');assert(JSON.parse(text).world);data[tag]=[text];}
  // Do not create an audio context, load samples or touch capture devices.
  const begin=/\b[\w$]+\.begin\(\)(?=;if\()/g;assert.equal(site.probe.match(begin)?.length,1);
  site.probe=site.probe.replace(begin,'Promise.resolve()');
  const provenance={stage:relative(root,stage),published:options(read(local(root,'Builds/Playtest/Flight/flight.js'))),
    staged:options(site.original),checkedFiles:Object.keys(manifest).length,manifest:sha(readFileSync(join(stage,'flight-build.json'))),
    dll:sha(readFileSync(join(stage,'SolarCutthroats.dll'))),extraSHA:sha(extra),tape:sha(tape),probe:sha(site.probe)};
  return {site,data,provenance,manifest};
}
