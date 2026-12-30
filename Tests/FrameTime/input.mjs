// Run the actual Flight event handlers, not a second implementation of movement.
// No renderer, browser, audio or network. Times in ms; hide means RAF is suspended.
import {readFileSync, writeFileSync} from 'node:fs';
import vm from 'node:vm';
const js=readFileSync(process.argv[2],'utf8').replace(/^import .*?;\s*$/gm,'');
const script=new vm.Script(js,{filename:'flight.js'});
async function simulate(name,hz,ops,online=true,end=6000) {
  const listeners={}, moves=[], intervals=new Map(), widgets=new Map();
  let now=0, raf, serial=0, draws=0, hidden=false;
  const on=(name,fn)=>(listeners[name]??=[]).push(fn);
  function $(id){
    if(!widgets.has(id))widgets.set(id,{value:0,classList:{toggle(){}},focus(){},getContext:()=>({})});
    return widgets.get(id);
  }
  const document={addEventListener:on,get hidden(){return hidden;},get visibilityState(){return hidden?'hidden':'visible';}};
  class WebSocket {
    readyState=1;
    send(data){const {op,x,y,z}=JSON.parse(data);if(op==='move'||op==='pause')moves.push({ms:now,op,x,y,z});}
  }
  const ctx=vm.createContext({$,all:()=>[],say(){},ships:[],console,WebSocket,document,
    innerWidth:0,innerHeight:0,location:{host:'in-memory'},performance:{now:()=>now},
    Readout:class {paint(){} reset(){} message(){}},Foley:class {setMute(){} release(){}},
    localStorage:{getItem(){return null;},setItem(){}}, addEventListener:on,
    requestAnimationFrame(f){raf=f;},setInterval(f,dt){intervals.set(++serial,{f,dt,at:now+dt});return serial;},
    clearInterval(id){intervals.delete(id);},draw(){draws++;},online});
  ctx.window=ctx;
  script.runInContext(ctx);
  vm.runInContext(`ws.onopen(); inGame=started=true; scene={draw}; state={ui:{room:1},online,host:true};`,ctx);
  let i=0, frame=0;
  while(true){
    const tick=frame*1000/hz;
    now=Math.min(tick,ops[i]?.[0]??Infinity,...Array.from(intervals.values(),t=>t.at));
    if(now>=end)break;
    while(ops[i]?.[0]===now){
      const [,kind,code]=ops[i++];
      if(kind==='visibilitychange')hidden=code;
      for(const fn of listeners[kind]??[])fn({code,preventDefault(){}});
    }
    for(const t of intervals.values())if(t.at<=now){t.at+=t.dt;t.f();}
    if(now===tick){frame++;if(!hidden)raf(now);}
  }
  return {name,hz,draws,moves};
}
const traces=[];
const d=[0,'keydown','KeyD'];
for(const hz of [1,2,3,5,10,15,24,30,59.94,60,75,90,120,144,165,240])
  traces.push(await simulate('turn',hz,[d]));
for(const hz of [5,15,30,60,144])
  traces.push(await simulate('tap',hz,[[41,'keydown','KeyD'],[139,'keyup','KeyD']]));
for(const blur of [true,false])traces.push(await simulate(blur?'blur':'hide',60,
  [d,...(blur?[[205,'blur']]:[]),[206,'visibilitychange',true],[13420,'visibilitychange',false],[13421,'focus']],true,14000));
for(const online of [true,false])traces.push(await simulate(online?'hostMenu':'soloMenu',60,
  [d,[205,'keydown','Escape'],[1405,'keydown','Escape']],online,2000));
writeFileSync(process.argv[3],JSON.stringify(traces));
