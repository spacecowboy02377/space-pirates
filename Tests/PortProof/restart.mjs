// Use the same Reembark wire assertions and two genuine shop purchases on the shipped EXE.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {basename, dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
import {exercise} from '../Reembark/solo.mjs';
import {sha} from '../Reembark/snapshot.mjs';

const work=process.cwd(),out=dirname(work),stage=join(work,'player');
assert.equal(dirname(out),fileURLToPath(new URL('../../Evidence/PortProof',import.meta.url)),'Use run.py --interruption');
assert(basename(out).startsWith('run-')&&basename(work)==='work'&&process.env.TEMP===join(work,'tmp'));
const meta={exeHash:sha(readFileSync(join(stage,'SolarCutthroats.exe'))),bundleHash:sha(readFileSync(join(stage,'Flight','flight.js')))};
const flags=['--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-gpu-compositing','--disable-accelerated-2d-canvas'];
const result=await exercise({stage,meta,flags,packaged:true,early:true},out,work,chromium);
assert.deepEqual(result.starts,[24,2,24,2]);
console.log('PASS early retry kept the card; two restored banks, no stale steering, private port released');
