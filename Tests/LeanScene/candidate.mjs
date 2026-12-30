import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {root,local,sha} from '../FleetPerf/site.mjs';

// Other changes to Debris can land during a test. Use its original, byte-pinned
// module as the in-memory compiler input. Never replace the working copy.
export const sourceFile=local(root,'Evidence/FarTearsFinal/landed/source/Playtest/src/ships.js');
const once=(s,from,to)=>{assert.equal(s.split(from).length,2,from);return s.replace(from,()=>to);};
export function applyProposal(source){
  assert.equal(sha(source),'805af2a1e5ca4d727a614b8c453722e6346124ba22da8f0541451672ff3f41e2','source no longer matches the tested Stage-L ship module');
  const banks=once(source,'this.root=root;this.mesh=[[],[]];','this.root=root;this.banks=sections.slice(5,7);this.mesh=[[],[]];');
  return once(banks,'  this.root.updateMatrixWorld();this.inverse.copy(this.root.matrixWorld).invert();',
`  // Scars need the posed sail pivots and the vessel inverse, not a second
  // walk of every hull mesh, crew member and repair drone before rendering.
  for(const bank of this.banks)bank?.updateWorldMatrix(true,false);
  this.inverse.copy(this.root.matrixWorld).invert();`);
}

// Reproduce the two *exact* byte strings from the initial write:false esbuild
// run, even after other Flight modules have changed. No live imports in browser.
// Both full bundle hashes and the candidate source hash are non-negotiable.
export async function pairHook(site,provenance){
  const base=site.original;
  assert.equal(sha(base),'d79d6c4c5d42334aead7dfdc858964bd4f518b1df8daf41fde5acff01ee329aa');
  const ctor=once(base,'this.root=e,this.mesh=[[],[]],','this.root=e,this.banks=t.slice(5,7),this.mesh=[[],[]],');
  const candidate=once(ctor,'this.root.updateMatrixWorld(),this.inverse.copy(this.root.matrixWorld)',
    'for(let o of this.banks)o?.updateWorldMatrix(!0,!1);this.inverse.copy(this.root.matrixWorld)');
  assert.equal(sha(candidate),'15de2cb608f86f5b50ca59410e37cbf58b8323fd8105271fd1c68da17d362421');
  const classBounds=js=>{
    const at=js.indexOf('this.inverse.copy(this.root.matrixWorld)');assert(at>0);
    const start=js.lastIndexOf('class{constructor(',at),end=js.indexOf('}},',at)+2;
    assert(start>=0&&end>at);
    return {body:js.slice(start,end),prefix:js.slice(0,start),suffix:js.slice(end)};
  };
  const a=classBounds(base),b=classBounds(candidate);
  assert(a.prefix===b.prefix&&a.suffix===b.suffix,'more than Damage changed');
  assert(a.body.includes('this.root.updateMatrixWorld()')&&b.body.includes('updateWorldMatrix(!0,!1)'));
  const id=a.prefix.match(/([\w$]+)=$/)?.[1];assert(id);
  const transplant=`(globalThis.leanCandidate=${b.body},globalThis.leanStock=${a.body})`;
  site.probe=once(site.probe,a.body,transplant)+`\nglobalThis.chooseClass=use=>{${id}=use?leanCandidate:leanStock};`;
  // Three's UUID generator also consumes Math.random as caches fill. Give only
  // Debris velocity/lifetime their own synchronized stream for pixel witnesses.
  for(const prefix of ['.35+','.65+'])site.probe=once(site.probe,prefix+'Math.random()',prefix+'(globalThis.sparkRandom??Math.random)()');
  provenance.candidateSHA=sha(candidate);provenance.pairedProbe=sha(site.probe);provenance.candidateSource=sha(applyProposal(readFileSync(sourceFile,'utf8')));
  assert.equal(provenance.candidateSource,'76f361eb1fd22d1e5840af432af35324cbb7f0e5cf884ace12380a5299c91375');
  assert.equal(provenance.pairedProbe,'6e4e4a8a1bc5c58efe320127b190f188c3c2137514d3b89ebe54e7986b376a27');
}
