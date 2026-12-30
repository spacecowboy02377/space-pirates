import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {copyFileSync,mkdirSync,mkdtempSync,readFileSync,rmSync} from 'node:fs';
import {join} from 'node:path';
import {root,sha} from '../FleetPerf/site.mjs';
import {here,output} from './inputs.mjs';
import {applyProposal,sourceFile} from './candidate.mjs';

// Dry-run the current file. Actually apply only to a private disposable copy
// of the frozen module and compare every byte with the tested proposal.
const patch=join(here,'pivots.patch');
const git=(cwd,flags=[])=>execFileSync('git',['-c','core.autocrlf=false','apply','--no-index',...flags,patch],{cwd});
git(root,['--check']);
mkdirSync(output,{recursive:true});const tmp=mkdtempSync(join(output,'.patch-'));
try{
  mkdirSync(join(tmp,'Playtest/src'),{recursive:true});
  const f=join(tmp,'Playtest/src/ships.js');copyFileSync(sourceFile,f);git(tmp);
  const expected=sha(applyProposal(readFileSync(sourceFile,'utf8')));
  assert.equal(sha(readFileSync(f)),expected);
  assert.equal(expected,'76f361eb1fd22d1e5840af432af35324cbb7f0e5cf884ace12380a5299c91375');
  console.log('Dry run OK. Frozen module with proposal:',expected);
}finally{rmSync(tmp,{recursive:true,force:true});}
