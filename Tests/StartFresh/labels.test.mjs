import assert from 'node:assert/strict';
import test from 'node:test';
import {autoLoad, contradicts, receipt, resetAction} from './labels.mjs';

test('the menu describes conditional, automatic, per-hull loading, not just saving',()=>{
  assert(autoLoad('Set sail — loads this hull’s last port save, if any.'));
  assert(autoLoad('Automatically restores the selected design’s port save when available.'));
  for(const text of ['Solo equipment saves at port.', 'Load a hull at port.',
    'Auto-loads the last port save, if any.', 'Never loads this hull’s port save, if any.',
    'Loads this hull’s last port save.', 'This ship loads cargo if any.'])assert(!autoLoad(text),text);
});

test('only a visible, successful receipt for the right hull and start type counts',()=>{
  assert(receipt('loaded',2,'Hull 02 · Port save loaded.'));
  assert(receipt('new',5,'Hull 05 · No port save yet. Dock to save.'));
  assert(receipt('new',5,'New solo voyage · Hull 05. Dock to save.'));
  assert(receipt('new',5,'Hull 05 · Fresh voyage.'));
  assert(receipt('explicit',10,'Hull 10 · Fresh start. Docking replaces any port save.'));
  for(const text of ['', '8302 cr', 'Loading hull 02', 'Hull 02 · Port save not loaded.',
    'Hull 02 · Port save loaded from backup.', 'Hull 05 · Port save loaded.',
    'Hull 02 · No port save yet. Dock to save.', 'Hull 02 · Fresh start. Docking replaces any port save.']){
    assert(!receipt('loaded',2,text),text);
  }
  assert(!receipt('new',2,'Hull 02 · Port save loaded.'));
  assert(!receipt('explicit',2,'Hull 02 · New voyage. Dock to save.'));
  assert(!receipt('explicit',2,'Hull 02 · Docking will not replace this save.'));
});

test('missing guidance is not a false claim; wrong outcomes and hull IDs are',()=>{
  assert(!contradicts('loaded',2,''));
  assert(!contradicts('loaded',2,'Port save loaded.'));
  assert(!contradicts('explicit',2,'Hull 02 · Fresh start.'));
  assert(contradicts('loaded',2,'Hull 05 · Port save loaded.'));
  assert(contradicts('new',2,'Hull 02 · Port save loaded.'));
  assert(contradicts('loaded',2,'Hull 02 · No port save yet.'));
  assert(contradicts('explicit',2,'Loaded port save.'));
});

test('no reset affordance; Free sail and rescue are not destructive actions',()=>{
  for(const label of ['Free sail No raiders','Relaunch','Set sail','Refresh','Resume'])assert(!resetAction(label),label);
  for(const label of ['Start fresh','New game','resetSave','Delete port save','Replace this hull’s save','Start over','data-fresh'])assert(resetAction(label),label);
});
