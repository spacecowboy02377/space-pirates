// Rebuild twice in separate processes. A red contract must reproduce, not be masked.
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
const dir=fileURLToPath(new URL('.',import.meta.url)),out=new URL('../../Evidence/KeyParity/',import.meta.url);
const digest=name=>createHash('sha256').update(readFileSync(new URL(name,out))).digest('hex');
const run=file=>{
  const r=spawnSync(process.execPath,['--disable-warning=ExperimentalWarning',file],{cwd:dir,encoding:'utf8',stdio:['ignore','pipe','inherit']});
  if(r.error)throw r.error;
  if(r.signal||!r.stdout.startsWith('{')&&file==='run.mjs')throw Error('runner did not produce a summary: '+r.stdout);
  return r;
};
const runs=[];
for(let pass=1;pass<=2;pass++){
  const r=run('run.mjs'),summary=JSON.parse(r.stdout.split('\n')[0]);
  assert.equal(r.status,summary.failed?1:0);
  assert.deepEqual(summary,JSON.parse(readFileSync(new URL('results.json',out))).summary);
  const validation=run('inspect.mjs');assert.equal(validation.status,0);
  console.log('Run',pass,validation.stdout.trim());
  runs.push({exitCode:r.status,resultsSha256:digest('results.json'),casesSha256:digest('cases.tsv')});
}
assert.deepEqual(runs[0],runs[1],'Different outputs: check for source edits between runs');
writeFileSync(new URL('repeat.json',out),JSON.stringify({identical:true,runs},null,2)+'\n');
console.log('Both fresh builds returned byte-identical traces and tables.');
process.exitCode=runs[0].exitCode;
