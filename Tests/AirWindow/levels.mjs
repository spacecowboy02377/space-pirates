// Compare the shipped Flight bundle's closed danger-level function to managed Soundings.Danger.
import {runInNewContext} from 'node:vm';
import assert from 'node:assert/strict';
export function alarms(bundle,levels,frames){
  const source=bundle.toString('utf8');
  const body=source.match(/function [\w$]+\([^()]{1,40}\)\{[^{}]{0,260}\.pressure<=28[^{}]{0,130}\}/g);
  const i=source.indexOf('.pressure<=28');
  assert.equal(body?.length,1,'Cannot isolate 04.4 bell decision: '+source.slice(i-180,i+95));
  const danger=runInNewContext('('+body[0]+')',Object.create(null),{timeout:500});
  const outside=r=>[2,6,7].includes(r);
  for(const c of levels.boundaries)assert.equal(danger(c,c,outside(c.room),c.leak),c.expected,c.label);
  for(const [label,expected] of Object.entries(levels.samples)){
    const {world:w,id}=frames.get(label),h=w.people.find(x=>x.id===id),hull=w.ships.find(s=>s.id===(h.aboard||h.ship));
    const leak=w.holes.some(b=>b.ship===hull.id&&b.open);
    assert.equal(danger(h,hull,outside(h.room),leak),expected,label);
  }
  assert.equal(Object.keys(levels.samples).length*2,frames.size);
  return {cases:levels.boundaries.length,packets:Object.keys(levels.samples).length,source:body[0]};
}
