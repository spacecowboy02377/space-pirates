// Offline: execute the actual Flight HUD, keyboard and button listeners against two
// serialized in-memory guest readouts. No renderer, network, local storage or saves.
import {readFileSync} from 'node:fs';
import {join} from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
const src=process.argv[2];
const [held,stopped]=readFileSync(0,'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
const nodes=new Map(), handlers={}, sent=[];
function node(localName){
 const classes=new Set();
 return {localName,style:{setProperty(){}},dataset:{},children:[],
  classList:{toggle(name,on){if(on)classes.add(name);else classes.delete(name)},contains:name=>classes.has(name)},
  append(...args){this.children.push(...args)},prepend(...args){this.children.unshift(...args)},replaceChildren(...args){this.children=args},
  replaceWith(next){Object.assign(this,next)},remove(){},blur(){},closest(q){return q==='button'?this:null},
  getContext(){return new Proxy({},{get:()=>()=>{}})}};
}
function get(id){if(!nodes.has(id))nodes.set(id,node('button'));return nodes.get(id)}
get('secondary').dataset.key='secondary';
const context=vm.createContext({document:{getElementById:get,createElement:node,createTextNode:text=>text,querySelectorAll:()=>[]},
 window:{addEventListener:(k,f)=>handlers[k]=f},Foley:class{play(){}},localStorage:{getItem:()=>null},
 sendFrame:x=>sent.push(JSON.parse(x)),performance:{now:()=>100},console});
const read=name=>readFileSync(join(src,name),'utf8');
const hud=read('hud.js').replace(/^export /gm,'');
const flight=read('flight.js').replace(/^import .*$/gm,'').split("select(2);modeSelect('solo');")[0];
vm.runInContext(hud+'\n'+flight+`\nws={readyState:1,send:sendFrame};inGame=alive=true;
 globalThis.load=(packet,paint)=>{state=packet;hand=state.world.people.find(p=>p.id===state.id);ship=state.world.ships.find(s=>s.id===hand.ship);if(paint)paintHud(100)};`,context);
function key(code){handlers.keydown({code,preventDefault(){}});return sent.at(-1).key}
function click(target){handlers.click({target});return sent.at(-1).key}
const binding='hold:'+held.ui.locked;
assert.equal(held.ui.secondary,'Hold fire');assert.equal(stopped.ui.secondary,'Order volley');
context.load(held,true);context.load(stopped,false);
assert.equal(key('KeyF'),binding,'cached F must not re-resolve against acknowledged stop');
assert.equal(click(get('secondary')),binding,'cached command strip');
assert.equal(click(get('choices').children[held.ui.items.findIndex(x=>x.sub==='F')]),binding,'cached K row');
assert(get('secondary').classList.contains('on'));
assert.equal(key('KeyZ'),'sector');assert.equal(key('KeyF'),binding);
key('F2');assert.equal(key('KeyF'),'secondary','hidden strip must not pin Hold');key('F2');
for(const code of ['Digit4','Digit5','KeyT']){
 context.load(held,true);key(code);assert.equal(key('KeyF'),'secondary',code+' + F must resolve in order');
}
context.load(stopped,true);assert(!get('secondary').classList.contains('on'));assert.equal(key('KeyF'),'secondary');
console.log('PASS Flight HUD and input: cached Hold strip / K / F, Z, F2, 4+F, 5+F, T+F, repaint');
