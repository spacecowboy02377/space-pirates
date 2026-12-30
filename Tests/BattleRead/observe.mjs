// Instrument only our disposable Chromium context, not the served site or its clock.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {writeFileSync} from 'node:fs';
import {resolve} from 'node:path';

assert(process.argv.includes('http://127.0.0.1:39494/'));

function observe(){
 const id=k=>document.getElementById(k), norm=t=>t.replace(/\s+/g,' ').trim();
 const rows=window.battleFrames=[];
 let latest, current;
 // Use the exact data received by Flight. No extra connection or control input.
 const WebSocket=window.WebSocket;
 window.WebSocket=class extends WebSocket{
  constructor(...args){
   super(...args);
   if(this.url!=='ws://127.0.0.1:39494/flight')return;
   this.addEventListener('message',e=>{
    if(typeof e.data!=='string')return;
    const {world:w,ui:u,id:me}=JSON.parse(e.data);
    latest=null;
    if(!u||!w)return;
    const h=w.people.find(p=>p.id===me), home=w.ships.find(p=>p.id===h?.ship);
    if(!home||u.recovering)return;
    const foe=w.people.find(p=>p.id===u.foe);
    latest={design:home.design,tick:w.frame,foe:u.foe,enemy:foe?Math.ceil(foe.hp):null,
     self:Math.ceil(h.hp),duel:norm(u.duel||''),clock:u.readiness,action:u.primary};
   });
  }
 };
 const proto=CanvasRenderingContext2D.prototype,clear=proto.clearRect,fill=proto.fillText;
 // scopePaint is run once per presented game draw, after any DOM repaint.
 proto.clearRect=function(...args){
  if(this.canvas.id==='scope'){
   current=null;
   if(latest&&!this.canvas.hidden&&!id('game').hidden&&id('pause').hidden){
    const clock=norm(id('readiness').textContent),hp=/([0-9]+) HP/.exec(id('health').textContent);
    current={...latest,time:performance.now(),bar:hp?Number(hp[1]):null,display:clock,
     button:id('primary').dataset.label,marker:''};
    rows.push(current);
   }
  }
  return clear.apply(this,args);
 };
 proto.fillText=function(text,...args){
  if(current&&this.canvas.id==='scope'&&String(text).startsWith('› '))current.marker=norm(text.slice(2));
  return fill.call(this,text,...args);
 };
}

const start=chromium.launch.bind(chromium);
chromium.launch=async options=>{
 const browser=await start(options), create=browser.newPage.bind(browser), end=browser.close.bind(browser);
 let page;
 browser.newPage=async args=>{
  assert(!page);page=await create(args);await page.addInitScript(observe);return page;
 };
 browser.close=async (...args)=>{
  try{
   if(page&&!page.isClosed())writeFileSync(resolve('frames.json'),JSON.stringify(await page.evaluate(()=>window.battleFrames)));
  }finally{await end(...args);}
 };
 return browser;
};
