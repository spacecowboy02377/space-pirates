// Real WebGL Readout and real Bridge.Frame, with only its drawing destinations replaced.
import {readFileSync} from 'node:fs';
import {resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';
const {Readout} = await import(pathToFileURL(resolve('hud.mjs')).href);
const nop=()=>{};
class Element {
  constructor(localName){Object.assign(this,{localName,textContent:'',dataset:{},style:{setProperty:nop},children:[],classList:{toggle:nop,add:nop,remove:nop}});}
  append(...kids){for(const e of kids){e.parent=this;this.children.push(e);}}
  prepend(e){e.parent=this;this.children.unshift(e);}
  replaceChildren(...kids){this.children=[];this.append(...kids);}
  replaceWith(e){e.parent=this.parent;this.parent.children[this.parent.children.indexOf(this)]=e;}
  remove(){this.parent.children.splice(this.parent.children.indexOf(this),1);}
  get firstElementChild(){return this.children[0];}
  getContext(){return new Proxy({},{get:(o,k)=>o[k]??nop});}
}
let now=0;
Object.defineProperty(globalThis,'performance',{value:{now:()=>now}});
function screen(){
  const elements=new Map();
  const get=id=>{if(!elements.has(id))elements.set(id,new Element('div'));return elements.get(id);};
  const doc={getElementById:get,createElement:t=>new Element(t),createTextNode:t=>({textContent:t}),querySelectorAll:()=>[]};
  get('meter').append(new Element('i'));
  globalThis.document=doc;
  const hud=new Readout();
  return data=>{
    globalThis.document=doc;
    const h=data.world.people.find(q=>q.id===data.id), s=data.world.ships.find(q=>q.id===h.ship);
    assert(h && s && h.room===data.ui.room);
    hud.paint(data,s,h,'',60,{x:0,y:0});
    return {text:Object.fromEntries([...elements].filter(([,e])=>!e.hidden && (e.textContent||e.dataset.label)).map(([k,e])=>[k,e.textContent||e.dataset.label])),
      rows:get('tray').hidden?[]:get('choices').children.map(e=>[e.dataset.key,...e.children.map(c=>c.textContent)])};
  };
}
const [meta,...frames]=readFileSync('frames.ndjson','utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
const screens=new Map();
for(const f of frames){
  now=f.tick*1000/30;
  if(!screens.has(f.view)) screens.set(f.view,screen());
  f.web=screens.get(f.view)(f.packet);
  const u=f.packet.ui;
  f.presenter={...u,rows:u.items.map(i=>[i.key,i.text,i.sub])};
  const launches=f.history.filter(h=>h.signal && h.frame===f.tick-f.age);
  f.confirmed=launches.length>0 && launches.every(h=>f.packet.world.events.some(e=>e.id===h.signal && e.who===h.who));
  assert.deepEqual(f.web.rows,f.presenter.rows,'WebGL panel and shared choices disagree');
  if(f.web.rows.length) delete f.web.rows;
  delete f.packet;
}
process.stdout.write(JSON.stringify({...meta,node:process.version,frames}));
