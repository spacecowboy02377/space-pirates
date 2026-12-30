import test from 'node:test';
import assert from 'node:assert/strict';
import {gunTape, readTape} from './tape.mjs';
import {mkdtempSync, mkdirSync, rmSync} from 'node:fs';
import {join, resolve} from 'node:path';
import {fileURLToPath} from 'node:url';

const here = fileURLToPath(new URL('.', import.meta.url));
const evidence = resolve(here, '../../Evidence/FleetPerf');

test('real World combat, range sentinels and replacement identities survive serialization', () => {
  mkdirSync(evidence, {recursive:true});
  const scratch = mkdtempSync(join(evidence, 'test-'));
  try {
    const tape = readTape(gunTape(scratch, 80, 3));
    const packets = name => tape[name].map(p => JSON.parse(p));
    for (const name of ['packed','range']) {
      const battle = packets(name);
      assert.equal(battle.length, 80);
      const ids = new Set(battle[0].world.ships.map(s => s.id));
      assert.equal(ids.size, 12);
      assert.equal(new Set(battle[0].world.ships.map(s => s.design)).size, 4);
      assert.ok(battle.some(p => p.world.holes.length > 0), 'projectile hit');
      assert.ok(battle.some(p => p.world.shots.length >= 8), 'simultaneous ordnance');
      assert.ok(new Set(battle.flatMap(p => p.world.shots.map(s => s.kind))).size >= 4);
      for (const [index,{world:w,ui,id}] of battle.entries()) {
        assert.equal(w.frame, battle[0].world.frame + index);
        assert.equal(w.people.length, 144);
        assert.equal(w.nodes.length, 32);
        assert.equal(w.people.find(h => h.id===id).room, 1);
        assert.ok(ids.has(ui.locked));
        assert.ok(w.ships.every(s => ids.has(s.id) && !s.docked && s.mode===0 && s.combat>0));
        const a = w.ships[0].p;
        const within = n => w.ships.filter(({p}) => Math.hypot(p.x-a.x,p.y-a.y,p.z-a.z) <= n).length;
        assert.deepEqual([within(640),within(1000)], name==='packed' ? [12,12] : [8,10]);
      }
    }
    let prior;
    for (let i=0; i<3; ++i) {
      const [alive,split,respawn] = packets(`cycle${i}`).map(p=>p.world);
      if (prior) assert.deepEqual(alive.ships.map(s=>s.id),prior);
      assert.equal(alive.ships.length,12);
      assert.ok(split.ships.every(s=>s.mode===3 && s.wreck>25));
      assert.ok(respawn.frame-split.frame>=150);
      prior = respawn.ships.map(s=>s.id);
      assert.equal(new Set(prior).size,12);
      assert.ok(split.ships.every(s=>!prior.includes(s.id)));
      assert.ok(respawn.people.every(h=>prior.includes(h.ship)));
      assert.ok(respawn.ships.every(s=>s.protection>0 && s.mode===0));
    }
  } finally { rmSync(scratch,{recursive:true,force:true}); }
});
