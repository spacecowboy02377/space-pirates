// Runs inside the real Flight page. The only DOM state changed is the tray's
// scroll position, restored synchronously before the next frame.
export function inspect() {
  const el = id => document.getElementById(id);
  const shown = e => e?.getClientRects().length && getComputedStyle(e).visibility === 'visible';
  const label = e => e?.id || e?.dataset.key || e?.dataset.ui || e?.localName;
  const box = r => [r.left,r.top,r.right,r.bottom].map(Math.round);
  const rect = e => box(e.getBoundingClientRect());
  const css = e => getComputedStyle(e);
  const font = e => +parseFloat(css(e).fontSize).toFixed(2);
  const read = e => e?.innerText.trim().replace(/\s+/g,' ');
  const pause = shown(el('pause')), lost = shown(el('loss'));
  const root = el(pause ? 'pause' : 'hud');
  const choices = el('choices');
  const visible = selector => Array.from(root.querySelectorAll(selector)).filter(shown);
  const result = {width:innerWidth,height:innerHeight,modal:pause?'pause':lost?'loss':'',
    panel:shown(el('sheet')) ? read(el('sheet')) : '',buttons:[], flags:[], text:{}, surfaces:{}};
  const flag = (what,id,more) => result.flags.push({what,id,...more});
  const outside = ([x,y,r,b]) => x<0 || y<0 || r>innerWidth || b>innerHeight;
  const hit = (button, fraction=.5) => {
    const r=button.getBoundingClientRect();
    return document.elementFromPoint(r.x+r.width*fraction,r.y+r.height/2)?.closest('button');
  };
  if (pause) {
    // A modal owns all clicks including HUD locations outside its own card.
    for (const b of el('hud').querySelectorAll('button:enabled')) {
      if (shown(b) && hit(b)===b) flag('pause-click-through',label(b));
    }
  }
  for (const name of ['vessel','lock','tray','loss','activity','meter','navigation','compass','dockbar','vitals','log']) {
    if (!pause && shown(el(name))) result.surfaces[name]=rect(el(name));
  }
  const ids = pause ? ['pauseTitle','pauseTip','leave'] : ['ownName','berth','target','detail','alarm','toast','guide','meterText',
    'readiness','radarcap','radio','primary','secondary','sector','pilot','sheet'];
  const labels = Object.fromEntries(ids.map(id=>[id,el(id)]));
  if (!pause) Object.assign(labels, {
    air:document.querySelector('#gauges .scale:nth-child(2) span'), suit:document.querySelector('#suit span'),
    health:document.querySelector('#health span'), close:document.querySelector('#tray .cap button'),
    key:document.querySelector('#primary kbd'), log:document.querySelector('#log div'),
    lossTitle:document.querySelector('#loss h2'), relaunch:document.querySelector('#loss button')
  });
  for (const [name,e] of Object.entries(labels)) {
    if (!shown(e) || !read(e)) continue;
    const range = document.createRange();
    range.selectNodeContents(e);
    // For buttons with a differently coloured keycap, sample the actual label only.
    if (e.lastChild?.nodeType===Node.TEXT_NODE && e.lastChild.textContent.trim()) range.selectNodeContents(e.lastChild);
    const bounds = box(range.getBoundingClientRect());
    const rgb = css(e).color.match(/[\d.]+/g).slice(0,3).map(Number);
    result.text[name] = {label:read(e),px:font(e),bounds,rgb};
    if (outside(bounds)) flag('text-offscreen',name,{bounds});
  }
  // Verify each real button hit, not just that a selector is present. A scrollable
  // row below the fold is valid if it fits and can be hit after scrolling.
  const initial = choices.scrollTop;
  const clip = choices.getBoundingClientRect();
  for (const b of visible('button:enabled')) {
    const id = label(b), row = choices.contains(b);
    const r = b.getBoundingClientRect();
    const scroll = row && (r.top < clip.top-.5 || r.bottom > clip.bottom+.5);
    if (scroll) choices.scrollTop = initial + r.top - clip.top + (r.height - clip.height)/2;
    const bounds = rect(b);
    const [left,top,right,bottom] = bounds;
    const entry = {id,px:font(b),width:Math.round(r.width),height:Math.round(r.height)};
    if (scroll) entry.scrolled=true;
    if (row) entry.sub=font(b.lastElementChild);
    result.buttons.push(entry);
    const blocked = hit(b)!==b;
    if (outside(bounds)) flag('button-offscreen',id,{bounds});
    else if (row && (top<clip.top-1 || bottom>clip.bottom+1 || left<clip.left-1 || right>clip.right+1)) flag('row-clipped',id,{bounds});
    else if (blocked) flag('center-blocked',id,{bounds,by:label(hit(b))});
    else if (hit(b,.1)!==b || hit(b,.9)!==b) flag('edge-blocked',id,{bounds});
    if (b.scrollWidth>b.clientWidth+1 || b.scrollHeight>b.clientHeight+1) flag('label-overflow',id,{label:read(b),bounds});
    if (row && b.children.length>=2) {
      const a=b.children[0].getBoundingClientRect(), z=b.children[1].getBoundingClientRect();
      if (a.right>z.left+1 && a.top<z.bottom && z.top<a.bottom) flag('row-text-overlap',id,{label:read(b)});
    }
    if (scroll) choices.scrollTop = initial;
  }
  return result;
}
