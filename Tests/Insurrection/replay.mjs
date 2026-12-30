// A file: companion to a verified proof directory. No server, diagnostics, or replayed game commands.
import {writeFileSync} from 'node:fs';
import {basename,dirname,join} from 'node:path';
import {crew,hp} from './verify.mjs';

const titles={
  '01-crew':'Four hands sign on', '02-declared':'Rook raises the flag', '02-hatch':'The hatch blocks a shot',
  '03-duel':'Two against two', '04-return-fire':'Fire on both decks', '04-sight':'Both cameras, Crew closed',
  '05-takeover':'Rook takes the helm', '05-medbay':'Gale in recovery', '06-recovered':'Gale returns as deckhand',
  '06-refused':'Gale cannot set a course', '07-underway':'Rook takes the ship out', '08-challenge':'Vale challenges Rook',
  '08-wounded':'The captain takes a hit', '08-intercept':'Vale selects the farther hand', '09-defence':'The crew fights back',
  '10-suppressed':'The mutiny ends', '11-watch':'Rook keeps command'
};
function prepare(run) {
  let previous=-1;
  const frames=Object.entries(run.frames).map(([name,f])=>{
    const rows=crew.map(who=>{
      const id=run.players[who].id,hand=f.server.guests.find(h=>h.id===id),v=f.hud[who];
      return {who,id,berth:v.berth,hp:hp(v),side:hand.rebel?'Rebel':'Crew',target:v.readiness||'',toast:v.toast||v.alarm||''};
    });
    const since=e=>e.ms>previous && e.ms<=f.ms;
    const events=[...run.inputs.filter(since),...run.hits.filter(since)].sort((a,b)=>a.ms-b.ms);
    previous=f.ms;
    return {name,title:titles[name],ms:f.ms,tick:f.server.frame,rows,events,photos:crew.filter(who=>f.photos[who])};
  });
  return {release:basename(dirname(run.exe)),ship:run.receipt.ship,started:run.started,frames};
}
export function writeReplay(run,folder) {
  const data=JSON.stringify(prepare(run)).replaceAll('<','\\u003c');
  writeFileSync(join(folder,'replay.html'),`<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src 'self' file:; script-src 'unsafe-inline'; style-src 'unsafe-inline'; base-uri 'none'">
<title>Insurrection · Flight replay</title>
<style>
:root{color-scheme:dark;--bg:#020715;--plate:#061222;--line:#284154;--white:#f6f1e4;--soft:#a9bbc8;--gold:#f4c98a;--cyan:#76ede4;--red:#ff927c}
*{box-sizing:border-box}body{margin:auto;max-width:1740px;padding:24px 3vw;background:var(--bg);color:var(--white);font:15px/1.45 'Segoe UI',sans-serif}
header,nav,.bar,#views,.status,li{display:flex;align-items:center;gap:12px}header,.bar{justify-content:space-between;flex-wrap:wrap}
header{border-bottom:1px solid var(--line);padding:0 0 16px}h1,h2{margin:0;font-weight:400}h1{font:32px Georgia,serif}
small,th,h2,time,.tag,#detail,#count,.status{font:13px/1.5 Consolas,monospace;color:var(--soft)}h2,small,.tag{letter-spacing:.09em;text-transform:uppercase;color:var(--gold)}
a{color:var(--cyan);text-underline-offset:4px}nav{padding:20px 0}button,select{font:inherit;color:var(--white);background:var(--plate);border:1px solid var(--line);border-radius:3px;min-height:44px;padding:0 15px;cursor:pointer}
select{min-width:0;max-width:420px;flex:1;font-size:17px}button[aria-pressed=true]{border-color:var(--cyan);color:var(--cyan);background:#0d2934}button:hover:not(:disabled),select:hover{border-color:var(--cyan)}
button:disabled{opacity:.4;cursor:default}:focus-visible{outline:2px solid var(--gold);outline-offset:3px}#count{margin-left:auto;text-align:right}
main{display:grid;grid-template-columns:minmax(0,1fr) minmax(357px,29%);gap:26px}main>*{min-width:0}#picture{display:block}img{display:block;width:100%;height:auto;aspect-ratio:1366/850;object-fit:contain;border:1px solid var(--line)}
.bar{margin-top:12px;gap:8px}#views{gap:6px;flex-wrap:wrap}#views button{padding:0 12px}#detail{padding-top:10px;overflow-wrap:anywhere}
table{border-collapse:collapse;width:100%;margin:8px 0 24px}th{text-align:left}td,th{padding:8px 3px;border-bottom:1px solid var(--line)}td:nth-child(2){text-transform:lowercase;color:var(--soft);font-size:14px}td:nth-child(2)::first-letter{text-transform:uppercase}
td:last-child,th:last-child{text-align:right;font-variant-numeric:tabular-nums}.hit{color:var(--cyan)}.rebel,.down{color:var(--red)}
ul{padding:0;margin:8px 0 0}li{border-bottom:1px solid #182d3d;padding:6px 0;gap:9px}li span{flex:1}time{min-width:58px}.status{margin-top:14px;flex-wrap:wrap;gap:6px 18px}
@media(max-width:960px){main{grid-template-columns:1fr}.status{gap:3px}#count{display:none}nav{gap:6px}nav button{padding:0 10px}body{padding:16px}select{font-size:15px;padding:0 5px}}
@media(max-width:470px){#views button{padding:0 9px}header{gap:4px}td,th{font-size:13px}td:nth-child(2){font-size:13px}#views{width:100%}nav button{min-width:44px}}
</style></head><body>
<header><div><small id="release"></small><h1>Insurrection</h1></div><div><a href="match.json">Raw match log</a><div id="start" class="status"></div></div></header>
<nav aria-label="Checkpoint"><button id="prev" aria-label="Previous checkpoint">←</button><select aria-label="Checkpoint"></select><button id="next" aria-label="Next checkpoint">→</button><span id="count"></span></nav>
<main><section aria-label="Player view"><a id="picture" target="_blank" rel="noopener"><img alt=""></a>
<div class="bar"><div id="views" role="group" aria-label="Player cameras"></div><span class="tag" id="camera"></span></div><div id="detail" aria-live="polite"></div></section>
<aside><h2>Ship’s company</h2><table><thead><tr><th>Hand</th><th>Berth</th><th>Side</th><th>HP</th></tr></thead><tbody></tbody></table>
<h2>Controls &amp; hits</h2><ul></ul><div class="status" id="clock"></div></aside></main>
<script>
'use strict';
const match=${data};
const $=s=>document.querySelector(s),choose=$('select'),steps=match.frames;
let index=0,player='Gale';
function add(to,tag,label,style=''){
  const node=document.createElement(tag);node.textContent=label;node.className=style;to.append(node);return node;
}
const stamp=ms=>(ms/1000).toFixed(2)+'s';
$('#release').textContent=match.release+'  /  '+match.ship;
$('#start').textContent=match.started.replace('T',' ').slice(0,19)+' UTC';
steps.forEach((f,i)=>add(choose,'option',String(i+1).padStart(2,'0')+' · '+f.title).value=f.name);
function camera(who){
  player=who;
  const f=steps[index],view=f.rows.find(r=>r.who===who);
  const path=f.name+'-'+who+'.png';
  $('#picture').href=path;$('img').src=path;$('img').alt=who+' — '+f.title+' (open full-size image)';
  for(const button of $('#views').children)button.setAttribute('aria-pressed',String(button.dataset.who===who));
  $('#camera').textContent='P'+view.id+' / '+view.who;
  $('#detail').textContent=[view.target,view.toast].filter(Boolean).join('   ·   ');
}
function show(i){
  if(i<0||i>=steps.length)return;
  index=i;const f=steps[i];choose.selectedIndex=i;
  $('#prev').disabled=i===0;$('#next').disabled=i===steps.length-1;
  $('#count').textContent='← / →   Checkpoint '+(i+1)+' of '+steps.length;
  $('#clock').textContent=stamp(f.ms)+'   /   Server frame '+f.tick+'   /   '+f.name;
  for(const target of ['#views','tbody','ul'])$(target).replaceChildren();
  for(const name of f.photos){
    const b=add($('#views'),'button',name);b.dataset.who=name;b.onclick=()=>camera(name);
  }
  for(const r of f.rows){
    const tr=add($('tbody'),'tr','');add(tr,'td','P'+r.id+' '+r.who);add(tr,'td',r.hp?r.berth:'Medbay');
    add(tr,'td',r.side,r.side==='Rebel'?'rebel':'');add(tr,'td',r.hp,r.hp?'':'down');
  }
  for(const e of f.events){
    const li=add($('ul'),'li','',e.target?'hit':'');add(li,'time',stamp(e.ms));
    add(li,'span',e.target?e.who+' → '+e.target+'   '+e.before+' → '+e.after+' HP':e.who+' · '+(e.input.length===1?e.input.toUpperCase():e.input));
  }
  camera(f.photos.includes(player)?player:f.photos[0]);
}
choose.onchange=()=>show(choose.selectedIndex);$('#prev').onclick=()=>show(index-1);$('#next').onclick=()=>show(index+1);
window.addEventListener('keydown',e=>{
  if(e.target===choose||e.altKey||e.ctrlKey||e.metaKey)return;
  if(e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();show(index+(e.key==='ArrowRight'?1:-1));}
});
show(0);
</script></body></html>`,{flag:'wx'});
}
