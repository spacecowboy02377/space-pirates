// Compare an isolated trial (before touching production) or the current working tree.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
const root=new URL('../../',import.meta.url),dir=new URL('Evidence/LeanScene/integrated/',root);
const sha=data=>createHash('sha256').update(data).digest('hex');
const trial=process.argv.includes('--trial');
const source=new URL('Playtest/src/ships.js',root),before=new URL('before.js',dir),privateCopy=new URL('trial/Playtest/src/ships.js',dir);
const selected=trial?privateCopy:source;
function hashes(){
 const src=['assets','canvas-wind','cloth-hit','crests','fencing','heraldry','livery','PoseRig','stage','wakes','wreckage'];
 return Object.fromEntries([...src.map(f=>`Playtest/src/${f}.js`),'Art/Anchors/fleet.json','Tests/LeanScene/replay-current.mjs',
  'Tests/LeanScene/overlay.mjs'].map(path=>[path,sha(readFileSync(new URL(path,root)))]));
}
const inputs=hashes(),controlSHA=sha(readFileSync(before)),actualSHA=sha(readFileSync(selected));
assert.equal(controlSHA,'6d279b1279fab186c15038a0ab32c47425065cffef11102bc0807b2e5f76005d');
// Git Bash's private git apply can use CRLF. Do not normalize the working tree itself.
const canonical=file=>sha(readFileSync(file,'utf8').replaceAll('\r\n','\n'));
assert.equal(canonical(selected),'0c64cc66c7e1106d7a1d454753c516445a66c5db083e385ba53e412d8d8bd74b','not the tested pivot-only change');
if(trial)assert.equal(sha(readFileSync(source)),controlSHA,'trial expects the pre-change checkout');
function run(variant,digest){
 const argv=variant?['--experimental-loader=./Tests/LeanScene/overlay.mjs']:[];
 return JSON.parse(execFileSync(process.execPath,['--no-warnings',...argv,'Tests/LeanScene/replay-current.mjs'],{
  cwd:fileURLToPath(root),encoding:'utf8',env:{...process.env,LEAN_VARIANT:variant,LEAN_SHA:digest}}));
}
const a=run('before',controlSHA),b=run(trial?'trial':'',actualSHA);
assert.deepEqual(hashes(),inputs,'concurrent source edit');assert.equal(sha(readFileSync(selected)),actualSHA);
assert.deepEqual(a.inputs,b.inputs);assert.equal(a.node,b.node);assert.equal(a.three,b.three);
assert.deepEqual(Object.keys(a.runs),Object.keys(b.runs));
const totals={},saved={};
for(const [name,stock] of Object.entries(a.runs)){
 const live=b.runs[name];
 for(const key of ['counts','pre','draw','worstM'])assert.deepEqual(live[key],stock[key],name+' '+key);
 assert.equal(live.work.render,stock.work.render,'scene traversal changed');
 assert(stock.work.extraMeshes>0);assert.equal(live.work.extraMeshes,0);
 saved[name]=100*(1-live.work.total/stock.work.total);
 assert(saved[name]>(stock.tick77?30:0),name+' budget');
 if(stock.tick77)assert.equal(live.tick77.render,stock.tick77.render);
 for(const [k,n] of Object.entries(live.counts))totals[k]=(totals[k]??0)+n;
 console.log(name,stock.work.total,'->',live.work.total,`(${saved[name].toFixed(2)}% fewer); pre-render meshes`,stock.work.extraMeshes,'->',live.work.extraMeshes);
}
assert.equal(totals.frames,1035);assert.equal(totals.split,682);assert.equal(totals.vertices,7*totals.split);
const output={scope:'Node CPU; no framebuffer, timings, GL, HUD or unrelated layers. Fresh + held snapshots, then Three scene traversal.',
 trial,controlSHA,actualSHA,canonicalSHA:canonical(selected),inputs,node:a.node,three:a.three,fixtures:a.inputs,totals,savedPercent:saved,before:a.runs,after:b.runs};
console.log('Exact input-state and mesh witnesses agree.',totals);
const label=process.argv.find(s=>s.startsWith('--record='))?.slice(9);
if(label){assert.match(label,/^[a-z0-9-]+$/i);writeFileSync(new URL(label+'.json',dir),JSON.stringify(output,null,2)+'\n',{flag:'wx'});}
