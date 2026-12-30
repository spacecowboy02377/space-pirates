import assert from 'node:assert/strict';
import test from 'node:test';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {prepare, instrument, inside} from './site.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const stage=resolve(root,'Builds/Playtest');

test('real minified site; no read outside the selected Flight tree',async()=>{
  const site=await prepare(stage);
  assert.equal(site.root,join(stage,'Flight'));
  assert.ok(site.full[24]>120000);
  assert.ok(site.probe.includes('__fleetOcean'));
  assert.ok(site.probe.includes('__fleetFrame'));
  assert.ok(site.probe.includes('__fleetSocket'));
  assert.throws(()=>inside(site.root,'../../secret'));
  assert.throws(()=>inside(site.root,join(root,'Builds/Playtest/FlightOther/not-a-sibling')));
  assert.throws(()=>instrument('const ocean = 1;'));
});

test('can bundle a fresh source tree without writing to its stage',async()=>{
  const bundled=await prepare(join(stage,'Flight'),join(root,'Playtest/src'));
  assert.ok(bundled.original.length>400000);
  assert.equal(bundled.probe.split('globalThis.__fleetFrame(').length,3);
  assert.equal(bundled.probe.split('globalThis.__fleetOcean=').length,2);
  assert.equal(bundled.probe.split('new globalThis.__fleetSocket(').length,2);
});
