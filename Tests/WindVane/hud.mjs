import {readFileSync} from 'node:fs';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';
const {Readout}=await import(pathToFileURL(process.argv[2]));
// CPU-only sinks for real Flight Test Readout.paint() and its 2D canvas.
let tip;
const ctx={setTransform(){},clearRect(){},beginPath(){},moveTo(){},lineTo(x,y){this.end=[x,y]},
  arc(){},fill(){},stroke(){if(this.strokeStyle==='#7bffe8')tip=this.end}};
const elem=()=>({children:[],append(...a){this.children.push(...a)},prepend(){},replaceChildren(){},
  style:{setProperty(){}},dataset:{},classList:{toggle(){}},getContext(){return ctx}});
const dom={};global.document={getElementById:id=>dom[id]??=elem(),createElement:elem,createTextNode:String};
const hud=new Readout(),fails=new Map();let n=0,disagree=0;
for(const row of readFileSync(0,'utf8').trim().split(/\r?\n/)) {
  const data=JSON.parse(row),{tag,ship,hand,ui:u,unity:{dots,cover,label,bearing}}=data;
  tip=null;hud.paint(data,ship,hand,'',60,{x:0,y:0});n++;
  assert.equal(dom.advice.textContent,u.advice||'');
  const x=u.windX,y=-u.windZ,m=Math.hypot(x,y);
  const check=(ok,key,detail)=>{if(ok)return;const f=fails.get(key)??{count:0,first:`${tag} #${ship.design} frame ${data.world.frame} X=${x.toFixed(4)} Z=${(-y).toFixed(4)}: ${detail}`};f.count++;fails.set(key,f)};
  const route=dom.advice.textContent.match(/Iron #(\d+).*?(headwind|tailwind|crosswind)/);
  if(route)assert.equal(data.unity.advice,dom.advice.textContent);
  const lock=data.world.nodes.find(n=>n.id===u.locked);
  if(route&&lock&&!lock.gold&&!lock.cool&&!lock.owner&&!ship.nav&&hand.contract===1)
    check(Number(route[1])===u.locked,'advice leg',`forecast for #${route[1]} instead of valid iron lock #${u.locked}`);
  const index=Math.round(Math.abs(y)*100),wanted=index?(y<0?'+':'-')+index:'0';
  for(const [client,str] of [['Unity',label],['Flight',dom.speeds.textContent]]) {
    const got=str.match(/^SOL(?: WIND)?\s+(\S+)/)[1];
    check(got===wanted,client+' SOL',`${got} expected ${wanted}`);
  }
  const sol=str=>str.match(/^SOL(?: WIND)?\s+(\S+)/)[1];
  if(sol(label)!==sol(dom.speeds.textContent))disagree++;
  const course=(u.bearing<0?'PORT':'STARBOARD')+' '+Math.round(Math.abs(u.bearing))+'°';
  for(const str of [bearing,dom.bearing.textContent])assert.equal(str.toUpperCase().replace(/^LOCK\s+\/\s+/,'').replace(/\s+/g,' '),course);
  if(tag==='beam'||tag.startsWith('steep')||tag==='radial') console.log(`${tag}: X=${x.toFixed(4)} Z=${(-y).toFixed(4)} SOL Unity/Flight=${sol(label)}/${sol(dom.speeds.textContent)} vane tip radii=${Math.hypot(...(dots.at(-1)??[0,0])).toFixed(2)}/${Math.hypot(...(tip??[0,0])).toFixed(2)}`);
  if(m<.005){check(!dots.length&&!tip,'radial deadband','omit meaningless heading');continue;}
  assert.ok(cover.length&&dots.length===6&&tip,'missing draw calls');
  const visible=dots.some(([a,b])=>!cover.some(([l,t,r,d])=>a-1>=l&&a+1<=r&&b-1>=t&&b+1<=d));
  if(m>=.05)check(visible,'Unity masked','all six wind boxes fully covered by helm glyph');
  for(const [client,[a,b]] of [['Unity',dots.at(-1)],['Flight',tip]]) {
    check(Math.hypot(a,b)>=8,client+' clearance','tip inside 8-unit clearance');
    check(a*x+b*y>0 && Math.abs(a*y-b*x)/m<.01,client+' direction',`tip [${a.toFixed(3)},${b.toFixed(3)}], expected axis [${x.toFixed(4)},${y.toFixed(4)}]`);
  }
}
assert.ok(n>0);console.log(`${n} paired HUD samples; ${disagree} differing SOL labels; ${fails.size} failed checks`);
for(const [k,f] of fails)console.log(`${k}: ${f.count}; ${f.first}`);
process.exitCode=fails.size?1:0;
