// Run the existing optics QA as written, with only its output folder redirected.
import assert from 'node:assert/strict';
import {mkdirSync,readFileSync} from 'node:fs';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
const qa=new URL('../../Playtest/qa/',import.meta.url),out=fileURLToPath(new URL('../../Evidence/ClothMotion/',import.meta.url));
const test=readFileSync(new URL('optics.mjs',qa),'utf8');
assert.equal(test.split('../../Evidence/QA/').length,2,'Confirm QA evidence path before running');
mkdirSync(out,{recursive:true});
const run=spawnSync(process.execPath,['--input-type=module'],{cwd:fileURLToPath(qa),env:{...process.env,TMP:out,TEMP:out,TMPDIR:out},
 input:test.replace('../../Evidence/QA/','../../Evidence/ClothMotion/'),stdio:['pipe','inherit','inherit']});
if(run.error)throw run.error;
assert.equal(run.status,0);
