// Offline framebuffer proof with the real Harbor GLBs, cabin fittings and Three.js.
import assert from 'node:assert/strict';
import { mkdir, mkdtemp, rm, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { join, resolve, sep } from 'node:path';
import { execFileSync } from 'node:child_process';
import { chromium } from '../../Playtest/node_modules/playwright-core/index.mjs';

const root = fileURLToPath(new URL('../../', import.meta.url)), evidence = join(root, 'Evidence/Fencing');
const scratch = await mkdtemp(join(root, 'Tests/Fencing/.local-'));
await mkdir(evidence, { recursive: true });
process.env.TEMP = process.env.TMP = process.env.TMPDIR = scratch;
const errors = [];
let browser;
try {
  browser = await chromium.launch({
    executablePath: process.env.GAME_BROWSER || process.env.CHROME_BIN || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--disable-background-networking', '--disable-component-update']
  });
  const page = await browser.newPage();
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  await page.route('**/*', route => {
    const url = new URL(route.request().url());
    if (url.hostname !== 'fencing.local') return route.abort();
    if (url.pathname === '/') return route.fulfill({contentType:'text/html', body:
      '<!doctype html><script type="importmap">{"imports":{"three":"/three/build/three.module.js","three/":"/three/"}}</script>'});
    const [, kind, ...rest] = url.pathname.split('/');
    const dir = {three:'Playtest/node_modules/three', src:'Playtest/src', art:'Art/Harbor/Web', fit:'Art/Fitout'}[kind];
    if (!dir) return route.abort();
    const base = resolve(root, dir), path = resolve(base, ...rest);
    if (!path.startsWith(base + sep)) return route.abort();
    return route.fulfill({path, contentType: path.endsWith('.glb') ? 'model/gltf-binary' : path.endsWith('.json') ? 'application/json' : 'text/javascript'});
  });
  await page.goto('http://fencing.local/');
  const frames = await page.evaluate(async () => {
    const T = await import('three');
    const { Fencing } = await import('/src/fencing.js');
    const { Shipyard } = await import('/src/assets.js');
    const r = new T.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
    r.toneMapping = T.ACESFilmicToneMapping; r.toneMappingExposure = 1.02;
    const scene = new T.Scene(), cam = new T.PerspectiveCamera(36, 16/9, .14, 12000);
    scene.background = new T.Color('#101926'); scene.fog = new T.FogExp2(0x14223b, .042);
    const yard = new Shipyard(r);
    yard.cabin = await (await fetch('/fit/cabin.json')).json();
    const cabin = yard.interior(), pivot = new T.Group(); scene.add(cabin, pivot);
    const pirate = async key => (await yard.glb.loadAsync(`/art/${key}.glb`)).scene;
    const [captain, officer, crew] = await Promise.all(['Captain', 'Officer', 'Crew'].map(pirate));
    scene.add(new T.HemisphereLight(0xfff4df, 0x7788ba, 1.45));
    for (const [x, y, z, tint, power] of [[-4,7,5,0xfcdcb2,2], [2,4,-5,0x7de5ff,2.7]]) {
      const l = new T.DirectionalLight(tint, power); l.position.set(x,y,z); scene.add(l);
    }
    const f = new Fencing(), ship = {id: -3, mode: 1};
    const self = {id: -11, rank: 2, room: 0, ship: 12, aboard: -3, hp: 240};
    const foe = {id: -8, rank: 0, room: 0, ship: -3, aboard: 0, hp: 120};
    const people = new Map([[self.id, captain], [foe.id, crew]]);
    const world = {frame: 60, ships: [ship,{id:12}], people:[self,foe], events:[]};
    const frame = dt => f.draw(world, ship, self, people, dt);
    function aim(walk) {
      if (walk) {
        cam.position.copy(captain.position).add(new T.Vector3(0,9.5,-6.1));
        cam.lookAt(captain.position.x,1,captain.position.z+1.15); cam.fov = 56;
      } else {
        cam.position.set(.15,4.05,7.15); cam.lookAt(0,1,1.65); cam.fov = 34;
      }
      cam.updateProjectionMatrix();
    }
    function setDuel(kind) {
      f.reset(); pivot.clear(); world.events.length = 0; world.frame = 60;
      foe.rank = kind === 'bullet' ? 1 : 0;
      const target = foe.rank ? officer : crew;
      pivot.add(captain, target); people.set(foe.id,target);
      captain.position.set(-1.8,0,1.7); target.position.set(1.8,0,1.7);
      for (let i = 0; i < 30; i++) frame(1/30);
    }
    function strike(kind, id) {
      const reversed = kind === 'bullet';
      world.events.push({id, kind, ship: ship.id, frame: world.frame, who: reversed ? foe.id : self.id, victim: reversed ? self.id : foe.id});
    }
    function render() {
      r.render(scene,cam);
      if (r.getContext().getError()) throw Error('WebGL error');
      return r.info.render.calls;
    }
    function pixels() {
      const gl = r.getContext(), w = gl.drawingBufferWidth, h = gl.drawingBufferHeight, out = new Uint8Array(w*h*4);
      gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,out); return out;
    }
    const data = () => r.domElement.toDataURL('image/png').split(',')[1];
    const results = [];
    for (const kind of ['cutlass','bullet']) {
      setDuel(kind); r.setSize(960,540); aim(false); render();
      const baseline = r.info.memory.geometries;
      strike(kind, -7); frame(1/60); frame(kind === 'cutlass' ? .1 : .07);
      const mesh = pivot.children.find(x => x.isMesh);
      for (const walk of [false,true]) {
        aim(walk); const withFx = render(), sample = pixels(), png = data();
        mesh.visible = false; const without = render(), plain = pixels(); mesh.visible = true;
        let changed = 0;
        for (let i=0; i<sample.length; i+=4) {
          if (Math.abs(sample[i]-plain[i])+Math.abs(sample[i+1]-plain[i+1])+Math.abs(sample[i+2]-plain[i+2]) > 60) changed++;
        }
        results.push({ kind, walk, extraDraws: withFx - without, changed, png });
      }
      frame(.6); if (mesh.visible) throw Error('stuck FX');
      f.reset(); render();
      if (baseline !== r.info.memory.geometries || pivot.children.length !== 2) throw Error('FX did not release');
    }
    setDuel('bullet'); r.setSize(640,360); aim(false);
    window.sequence = i => {
      world.frame = 60 + Math.floor(i * 30 / 24);
      captain.position.x = -2.5 + Math.min(1, i/12) * 1.05 - Math.min(1,Math.max(0,(i-47)/12)) * 1.05;
      if (i === 15) strike('cutlass', -1);
      if (i === 37) strike('bullet', -2);
      frame(1/24); render(); return data();
    };
    return results;
  });
  for (const {kind,walk,extraDraws,changed,png} of frames) {
    assert.equal(extraDraws,1); assert.ok(changed > (walk ? 35 : 180), `low contrast: ${kind} ${changed}`);
    console.log('PASS', kind, walk ? 'walking camera' : 'close view', {extraDraws,changed});
    await writeFile(join(scratch,`${kind}-${walk}.png`), Buffer.from(png,'base64'));
  }
  for (let i = 0; i < 60; i++) {
    const frame = await page.evaluate(i => window.sequence(i), i);
    await writeFile(join(scratch, String(i).padStart(2,'0')+'.png'), Buffer.from(frame,'base64'));
  }
  assert.deepEqual(errors, []);
  execFileSync('python', ['-B', join(root,'Tools/Fencing/proof.py'), scratch, evidence], {stdio:'inherit'});
} finally {
  await browser?.close(); await rm(scratch, {recursive:true,force:true,maxRetries:5});
}
