// Publish paths are opt-out, but malformed QA flags must never fall back to a live release.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {resolve} from 'node:path';
import {outputPath} from '../stage-paths.mjs';
const parent=resolve('space pirates');
test('normal release path is unchanged',()=>assert.equal(outputPath(parent,[]),resolve(parent,'Builds/Playtest/Flight')));
test('separate QA directory for each workstream',()=>{
 for(const name of ['E','Tactical-101','UI_2'])assert.equal(outputPath(parent,['--debug','--stage='+name]),resolve(parent,'Evidence/Builds/Stage-'+name+'/Flight'));
});
test('missing, malformed, duplicate and traversal arguments are rejected',()=>{
 for(const args of [['--stage'],['--stage','A'],['--stage='],['--stage=D:/'],['--stage=../a'],['--stage=one','--stage=two'],['--stage=a b'],['--stage=two.'],['--stgae=abc']])assert.throws(()=>outputPath(parent,args));
});
