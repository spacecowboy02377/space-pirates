// FlightFocus-style event, time and socket boundary. No browser, GPU, devices or network.
import {Script,createContext} from 'node:vm';
import assert from 'node:assert/strict';
import {Ocean as RealOcean} from '../../Playtest/src/stage.js';
import {Vessel} from '../../Playtest/src/ships.js';
import {Gallery} from '../../Playtest/src/gallery.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';

export async function webFlight(read,probeCamera,cfg={mode:'solo',hull:2,fixture:'free'}){
  const handlers={},els=new Map(),timers=new Map(),sent=[];
  let time=0,serial=0,raf,socket,scene,radio,camera=false,aim={x:0,y:0};
  const noop=()=>{};
  // Like Tests/Parallax/sink.mjs: drive real Readout.paint, including its button labels.
  class Element extends EventTarget {
    constructor(tag='div',id=''){
      super();
      const classes=new Set();
      const classList={add:k=>classes.add(k),remove:k=>classes.delete(k),contains:k=>classes.has(k),
        toggle(k,on=!classes.has(k)){if(on)classes.add(k);else classes.delete(k);return on;}};
      Object.assign(this,{localName:tag,id,children:[],dataset:{},style:{setProperty:noop},classList,isConnected:true,value:'',textContent:''});
    }
    append(...all){for(const e of all){e.parent=this;this.children.push(e);}}
    prepend(e){e.parent=this;this.children.unshift(e);}
    replaceChildren(...all){this.children=[];this.append(...all);}
    replaceWith(e){e.parent=this.parent;this.parent.children[this.parent.children.indexOf(this)]=e;}
    remove(){this.parent.children.splice(this.parent.children.indexOf(this),1);}
    get firstElementChild(){return this.children[0];}
    getContext(){return new Proxy({},{get:(o,k)=>o[k]??noop});}
    getClientRects(){return this.hidden?[]:[1];}
    focus(){doc.activeElement=this;}
    blur(){doc.activeElement=doc.body;}
    closest(sel){if(sel==='button')return this.localName==='button'?this:null;if(sel==='[inert]')return this.inert?this:this.parent?.closest(sel);}
    querySelector(sel){return this.children.find(c=>c.localName===sel);}
    setPointerCapture(id){this.pointer=id;}
    hasPointerCapture(id){return id===this.pointer;}
    releasePointerCapture(){this.pointer=null;}
  }
  const get=id=>{if(!els.has(id))els.set(id,new Element('div',id));return els.get(id);};
  const button=(data,id)=>{const e=id?get(id):new Element();e.localName='button';e.dataset=data;return e;};
  const listen=(name,fn)=>(handlers[name]??=[]).push(fn);
  const fire=(name,e)=>{for(const fn of handlers[name]??[])fn(e);};
  const doc={getElementById:get,documentElement:get('html'),body:get('body'),activeElement:get('sky'),hasFocus:()=>true,
    createElement:t=>new Element(t),createTextNode:s=>({textContent:s}),addEventListener:listen,
    querySelectorAll(sel){
      if(sel==='#loss button:enabled')return get('loss').children.filter(c=>c.localName==='button'&&!c.disabled);
      if(sel==='#pause button:enabled')return get('pause').children;
      if(sel==='#pause [data-ui="pause"]')return [get('resume')];
      if(sel==='#hud > :not(#loss)')return get('hud').children.filter(c=>c.id!=='loss');
      return [];
    }};
  get('pause').hidden=true;get('loss').hidden=true;get('meter').append(get('fill'));
  get('hud').append(get('tray'),get('stations'),get('navigation'),get('loss'),get('primary'),get('secondary'),get('sector'));
  get('tray').append(get('choices'));
  // Only construct real static buttons named in index.html. Readout supplies the dynamic ones.
  const html=read('Playtest/src/index.html'),menu=[];
  for(const [,id,value] of html.matchAll(/<input id="([^"]+)"[^>]*? value="([^"]+)"/g))get(id).value=value;
  const berths=[...html.match(/<select id="join">(.*?)<\/select>/)[1].matchAll(/<option value="([^"]+)"/g)].map(m=>m[1]);
  get('join').value=berths[0];
  for(const [_,attrs] of html.matchAll(/<button\b([^>]*)>/g)){
    const val=k=>attrs.match(new RegExp('(?:^| )'+k+'="([^"]+)"'))?.[1];
    for(const name of ['mode','count','raid'])if(val('data-'+name))menu.push(button({[name]:val('data-'+name)}));
    if(val('data-key')){
      const b=button({key:val('data-key')},val('id')||val('data-key'));
      if(b.dataset.key==='relaunch')get('loss').append(new Element('h2'),b);
    }
  }
  for(const id of ['pause','quality','sound','screen','leave'])get('pause').append(button({ui:id},id==='pause'?'resume':'opt-'+id));
  const sandbox={document:doc,console,addEventListener:listen,innerWidth:0,innerHeight:0,location:{host:'in-memory.invalid'},
    localStorage:{getItem:()=>null,setItem:noop},performance:{now:()=>time},requestAnimationFrame:f=>{raf=f;},setTimeout:noop,
    setInterval(fn,ms){timers.set(++serial,{fn,ms,next:time+ms});return serial;},clearInterval:id=>timers.delete(id),
    WebSocket:class {constructor(){socket=this;this.readyState=1;}send(data){sent.push(JSON.parse(data));}},
    Foley:class {constructor(){radio=this;this.active=false;}begin(){} start(){} end(){} setMute(){} play(){} update(){} push(){this.active=true;}release(){this.active=false;}},
    Ocean:class {
      constructor(canvas){
        scene=this;Object.assign(this,{canvas,gallery:new Gallery(),fencing:{reset:noop},post:{flow:{reset:noop}},fleet:new Map(),people:new Map()});
        if(probeCamera)Object.assign(this,{camera:new T.PerspectiveCamera(51,16/9,.14,12000),pose:new T.Quaternion(),look:new T.Matrix4(),
          cabin:new T.Group(),market:new T.Group(),level:1,fx:{sync:noop,reset:noop,scars:new Map()},yard:{clone:()=>new T.Group()}});
        RealOcean.prototype.bind.call(this);
      }
      prepare(){} reset(){RealOcean.prototype.reset.call(this);}
      targetPoint(aim){return RealOcean.prototype.targetPoint.call(this,aim);}
      snapshot(p,home,hand){
        if(!probeCamera)return;
        // Parallax's CPU-only Vessel seam. No renderer, animation or GPU load.
        for(const s of p.world.ships)if(!this.fleet.has(s.id))this.fleet.set(s.id,Object.assign(Object.create(Vessel.prototype),{
          design:s.design,root:new T.Group(),next:new T.Vector3(),rotation:new T.Quaternion(),axis:new T.Matrix4(),dispose:noop}));
        RealOcean.prototype.snapshot.call(this,p,home,hand);
        for(const b of this.fleet.values()){b.root.position.copy(b.next);b.root.quaternion.copy(b.rotation);b.root.updateMatrixWorld(true);}
      }
      draw(dt,track,trim){
        camera=track;aim=trim;
        if(probeCamera){
          RealOcean.prototype.observe.call(this,2,track);
          const root=this.fleet.get(this.s.id).root;
          this.orbitZ=root.worldToLocal(this.camera.position.clone()).z;
        }
      }
    }};
  sandbox.window=sandbox;
  const flight=read('Playtest/src/flight.js');
  const hud=read('Playtest/src/hud.js');
  // Link unchanged top-level handlers; only module imports/exports are replaced.
  const program=new Script(`{${hud.replace(/^export /gm,'')}\n${flight.replace(/^import .*;$/gm,'')}\n}`,{filename:'flight+hud.js'});
  program.runInContext(createContext(sandbox));
  socket.onopen();
  // Use the actual menu listeners. The private C# lab admits each seat separately;
  // startup packets never reach StartRun, a filesystem save or a listening host.
  function choose(key,value){
    const target=[...menu,...get('ships').children].find(b=>String(b.dataset[key])===String(value));
    assert(target,`missing launch option: ${key} ${value}`);fire('click',{target});
  }
  const guest=['officer','deckhand','captain'].includes(cfg.mode);
  choose('design',cfg.hull);choose('raid',Number(cfg.fixture==='raid'));
  choose('mode',guest?'join':cfg.mode);
  if(guest){
    const berth=cfg.mode==='captain'?'0':'-1';assert(berths.includes(berth));
    get('join').value=berth;get('join').onchange();
  }else{
    choose('count',1);choose('count',1);
  }
  if(cfg.mode!=='solo')get('code').value='test-only';
  get('callsign').value=guest?'Mate':'Pilot';
  await get('commission').onsubmit({preventDefault:noop});
  assert.equal(sent.length,1,'one launch packet');
  const {op,mode,design,crew,raid,join}=sent.pop();assert.equal(op,'start','must pass through launch handler');
  const sky=get('sky');
  return {
    launch:{mode,design,crew,raid,join},
    feed(packet){socket.onmessage({data:JSON.stringify(packet)});raf(time);},
    clear:()=>sent.splice(0),
    advance(ms){time+=ms;for(const t of timers.values())while(t.next<=time){t.next+=t.ms;t.fn();}}, 
    key(event,code,repeat=false){fire(event,{code,repeat,target:doc.activeElement,preventDefault:noop});},
    click(key){
      const b=get('choices').children.find(e=>e.dataset.key===key)??get(key);
      assert(b.localName==='button'&&b.dataset.key===key&&!b.disabled,'button not enabled: '+key);
      fire('click',{target:b});
    },
    mouse(action){
      if(sky.inert)return;
      const e={target:sky,pointerId:3,button:2,clientX:action==='drag'?160:100,clientY:action==='drag'?120:100,deltaY:-100,preventDefault:noop};
      const which={down:'pointerdown',drag:'pointermove',up:'pointerup',wheel:'wheel'}[action];
      sky['on'+which](e);fire(which,e);
    },
    local(){return {hidden:get('hud').hidden===true,track:camera,trim:[aim.x,aim.y],menu:!get('pause').hidden,voice:radio.active,
      pose:{az:scene.az,el:scene.el,zoom:scene.zoom,...(probeCamera?{orbitZ:scene.orbitZ}:{})},strip:get('secondary').dataset.label?.split('·').slice(1).join('·'),
      holdLit:get('secondary').classList.contains('on'),
      buttons:[...get('stations').children,...get('navigation').children].map(b=>b.dataset.label),active:doc.activeElement?.id};}
  };
}
