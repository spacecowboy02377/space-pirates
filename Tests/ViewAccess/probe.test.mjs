import assert from 'node:assert/strict';
import test from 'node:test';
import * as qa from './metrics.mjs';
import {flight} from './player.mjs';
import {staleTip} from './check.mjs';

test('only an explicit, disposable local Flight origin is accepted', () => {
  assert.equal(flight('http://127.0.0.1:39424'), 'http://127.0.0.1:39424/');
  for (const address of [undefined, 'http://example.org/', 'http://127.0.0.1:39175/', 'http://127.0.0.1:39180/',
                         'http://127.0.0.1:39424@elsewhere/', 'http://127.0.0.1:39424/path']) {
    assert.throws(() => flight(address));
  }
});

test('text over opaque backplates uses linear-light contrast, not encoded RGB distance', () => {
  assert.equal(qa.contrast([255,255,255], [0,0,0]), 21);
  assert.equal(qa.contrast([76,110,156], [76,110,156]), 1);
  assert.ok(qa.contrast([119,119,119], [255,255,255]) < 4.5);
  assert.ok(qa.contrast([118,118,118], [255,255,255]) >= 4.5);
});

test('distinguishes clipped prompts from adjacent controls and panel whitespace', () => {
  const meter = [314,370,486,374];
  assert.deepEqual(qa.covered(meter, [477,162,690,413]), [9,4]);
  assert.equal(qa.covered(meter, [477,162,690,370]), null);
  assert.equal(qa.covered(meter, [500,100,700,450]), null);
});

test('a partial loss overlay and clipped progress stay distinct from obscured text', () => {
  const frame = {surfaces:{tray:[477,126,690,414],meter:[315,374,485,378],loss:[278,196,522,324]},
    text:{meterText:{bounds:[340,358,460,369]}, guide:{bounds:[320,400,480,414]}}};
  assert.deepEqual(qa.occlusions(frame).map(x=>[x.id,x.by,x.pixels]), [
    ['meter','tray',[8,4]], ['guide','tray',[3,14]], ['tray','loss',[45,128]]]);
});

test('image contrast uses adjacent backplate pixels, ignoring ink and clipping at the viewport', () => {
  const pixels = {width:9,height:5,data:Buffer.alloc(9*5*4,255)};
  pixels.data.fill(0, 9*4, 9*4*4);
  const text = {black:{bounds:[0,1,8,4],rgb:[0,0,0]}, white:{bounds:[0,1,8,4],rgb:[255,255,255]}};
  assert.equal(qa.screenContrast(text,pixels).black.ratio,21);
  assert.equal(qa.screenContrast(text,pixels).white.ratio,1);
});

test('launch tips must track the current station, not overwrite a new command', () => {
  const helm = {toast:{label:'F volley · Space lance'},primary:{label:'SPACESTORM LANCE'},secondary:{label:'FORDER VOLLEY'}};
  assert.equal(staleTip(helm),false);
  assert.equal(staleTip({...helm,primary:{label:'SPACE CANNON'},secondary:{label:'F NEXT ROUND'}}),true);
  assert.equal(staleTip({toast:{label:'O dock · N ore'},guide:{label:'G market · O undock'}}),true);
  assert.equal(staleTip({guide:{label:'G market · O undock'}}),false);
});
