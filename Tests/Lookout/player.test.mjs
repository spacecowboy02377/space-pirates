import {test} from 'node:test';
import assert from 'node:assert/strict';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {target} from './player.mjs';

const root = fileURLToPath(new URL('../../',import.meta.url));
const baseline = join(root,'Builds/Milestones/Flight-03');
const player = join(baseline,'Builds/Playtest');
const site = join(player,'Flight');
test('milestone, player and Flight directories select the matching player and site', () => {
  for (const directory of [undefined,baseline,player,site]) {
    const selection = target(directory);
    assert.equal(selection.exe,join(player,'SolarCutthroats.exe'));
    assert.equal(selection.site,site);
    assert.equal(selection.url,'http://127.0.0.1:39422/');
  }
});
test('dedicated URL is borrowed, never launched or stopped', () => {
  assert.deepEqual(target('http://127.0.0.1:39422'),{url:'http://127.0.0.1:39422/'});
  assert.deepEqual(target('http://127.0.0.1:39555/'),{url:'http://127.0.0.1:39555/'});
});
test('reject live ports, ambiguous sites and nonlocal targets without making a connection', () => {
  for (const value of ['http://127.0.0.1:39175/', 'http://127.0.0.1:39180', 'http://127.0.0.1:039180/',
    'http://localhost:39422/', 'https://127.0.0.1:39422', 'http://127.0.0.1:39422/flight',
    'http://127.0.0.1:39422@invalid/', 'http://127.0.0.1:39422/?query', 'http://127.0.0.1:99999',
    '//server/share', 'C:/', '../', 'Unity', 'Builds/Playtest', 'Builds/Playtest/Flight', '']) {
    assert.throws(()=>target(value), undefined, value);
  }
});
