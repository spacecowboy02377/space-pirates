// After python -B Tests/Recovery/recovery.py: node --experimental-vm-modules Playtest/qa/recovery.mjs
// Replay an actual Check-D solo frame through the source controller, not the bundled renderer.
// Node-only test doubles for the DOM, graphics, sound and socket. No browser, GPU or network.
import assert from 'node:assert/strict';
import {readFileSync, writeFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import vm from 'node:vm';

const root = new URL('../../Evidence/Recovery/', import.meta.url);
const {run, completed} = JSON.parse(readFileSync(new URL('latest.json', root), 'utf8'));
assert(completed && /^\d{8}T\d{6}\.\d{6}Z$/.test(run), 'Run the Python recovery suite first');
const frame = readFileSync(new URL(`${run}/input-frame.json`, root), 'utf8');
const source = readFileSync(new URL('../src/flight.js', import.meta.url), 'utf8');
const trace = {run, sourceSha256:createHash('sha256').update(source).digest('hex'), cases:[]};
const controls = [], listeners = new Map(), elements = new Map();
let socket, tick, clock = 0, trim, releases = 0;
const noop = () => {};
function $(id) {
  if (!elements.has(id)) elements.set(id, {
    value:'', dataset:{}, style:{setProperty:noop}, classList:{remove:noop, add:noop, toggle:noop},
    append:noop, focus:noop, getContext:()=>({fillRect:noop, clearRect:noop})
  });
  return elements.get(id);
}
class Socket {
  constructor(url) { assert.equal(url,'ws://127.0.0.1:39189/flight'); socket = this; }
  send(text) { controls.push(JSON.parse(text)); }
}
class Readout {
  reset() {} message() {}
  paint(data, ship, hand, radio, fps, aim) { trim = [aim.x, aim.y]; }
}
class Foley {
  begin() {} end() {} start() {} setMute() {} update() {} play() {}
  release() { releases++; }
}
class Ocean { prepare() {} reset() {} draw() {} snapshot() {} }
const imports = {
  './hud.js': {$, all:()=>[], say:(id,text)=>{$(id).textContent=text;}, ships:[[2,'Keelwing','Cutter',44,'cyan']], Readout},
  './audio.js': {Foley}, './stage.js': {Ocean}
};
const context = vm.createContext({
  window:{addEventListener:(name,listener)=>listeners.set(name,listener)},
  document:{createElement:()=>$('button'),documentElement:$('html')},
  location:{host:'127.0.0.1:39189'}, localStorage:{getItem:()=>null,setItem:noop},
  innerWidth:1, innerHeight:1, requestAnimationFrame:f=>{tick=f;}, setTimeout:noop, WebSocket:Socket, console
});
const controller = new vm.SourceTextModule(source,{context});
await controller.link(name => new vm.SyntheticModule(Object.keys(imports[name]),function() {
  for (const [key,value] of Object.entries(imports[name])) this.setExport(key,value);
},{context}));
await controller.evaluate();
socket.readyState=1;
socket.onopen();
const packet=JSON.parse(frame);
$('callsign').value=packet.world.people.find(p=>p.id===packet.id).name;
listeners.get('click')({target:{closest:()=>({dataset:{raid:String(Number(packet.world.raiders))}})}});
const pulse = () => tick(clock+=100);
const key = code => listeners.get('keydown')({code,preventDefault:noop});
const launch = async () => {
  await $('commission').onsubmit({preventDefault:noop});
  assert.equal(controls.at(-1).op,'start');
  socket.onmessage({data:frame});
  assert.equal($('game').hidden,false);
  pulse();
};
const zero = {op:'move',x:0,y:0,z:0};
function hold() {
  for (const k of ['KeyD','KeyE','KeyW','ArrowRight']) key(k);
  pulse();
  assert.deepEqual(controls.at(-2),{op:'lift',x:1,y:1,z:0,n:1});
  assert.deepEqual(controls.at(-1),{op:'lift',x:1,y:1,z:1,n:0});
  assert(trim[0]>0);
}
function neutral(label, from) {
  const emitted = controls.slice(from);
  assert.deepEqual(emitted[0],zero,label);
  assert.deepEqual(emitted.at(-1),zero,label);
  assert.deepEqual(trim,[0,0],label);
  trace.cases.push({label,emitted,trim});
}
await launch();
// No key-up is sent in these scenarios. Only the controller can clear the held keys.
hold(); let from=controls.length;
listeners.get('blur')(); pulse(); neutral('blur',from);
hold(); from=controls.length;
key('Escape'); key('Escape'); pulse(); neutral('pause/resume',from);
hold(); from=controls.length;
listeners.get('click')({target:{closest:()=>({dataset:{ui:'leave'}})}});
assert($('menu').hidden===false && $('game').hidden===true);
await launch(); neutral('leave/relaunch',from);
hold(); from=controls.length;
const before=releases;
socket.readyState=3;
socket.onclose({code:1006});
pulse(); key('KeyW'); pulse();
assert(releases>before && $('menu').hidden===false && $('game').hidden===true);
assert.equal(controls.length,from,'sent input after disconnect');
trace.cases.push({label:'abnormal close',menu:true,launchDisabled:$('launch').disabled,note:$('note').textContent});
writeFileSync(new URL(`${run}/controller.json`,root),JSON.stringify(trace,null,2)+'\n');
console.log(JSON.stringify(trace));
