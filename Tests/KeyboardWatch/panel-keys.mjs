// Browser-only proof, installed *after* the stock site has loaded. No game API, fake input,
// socket messages or synthetic clicks. Return an undo function for the assisted fleet probe.
export function installKeys(){
  const byId=id=>document.getElementById(id);
  const menu=byId('menu'), loading=byId('loading'), tray=byId('tray'), list=byId('choices');
  const css=document.createElement('style');
  css.textContent=`
    #menu button:focus-visible,#loading button:focus-visible,#tray button:focus-visible {
      outline:2px solid #fff;outline-offset:-3px;
    }
    #tray::after {content:'Shift+Tab: rows · Enter: select · PgUp/Dn';display:block;flex:none;
      padding-top:.5em;color:var(--cyan);font:400 .76em/1.25 Plex,monospace;letter-spacing:0}
  `;
  document.head.append(css);
  const modal=new MutationObserver(()=>{
    menu.inert=!loading.hidden;
    if(!loading.hidden)loading.querySelector('button').focus();
    else if(!menu.hidden&&byId('launch').getClientRects().length){menu.tabIndex=-1;menu.focus();}
  });
  for(const el of [menu,loading])modal.observe(el,{attributes:true,attributeFilter:['hidden']});
  function onKey(e){
    if(e.altKey||e.ctrlKey||e.metaKey)return;
    const key=e.code,activate=key==='Enter'||key==='Space';
    if(!loading.hidden){
      if(key==='Tab'||(activate&&e.repeat))e.preventDefault();
      return;
    }
    if(!tray.getClientRects().length||tray.closest('[inert]'))return;
    const inside=tray.contains(document.activeElement);
    if(inside&&activate){
      // Preserve native button activation; do not also fire a weapon or plot a course.
      e.stopImmediatePropagation();if(e.repeat)e.preventDefault();return;
    }
    if(['Home','End','PageDown','PageUp'].includes(key)){
      e.preventDefault();e.stopImmediatePropagation();
      if(inside)byId('sky').focus();
      const jump=Math.max(1,list.clientHeight-32);
      list.scrollTop=({Home:0,End:list.scrollHeight,PageDown:list.scrollTop+jump,PageUp:list.scrollTop-jump})[key];
      return;
    }
    if(key==='Tab'&&(inside||e.shiftKey)||inside&&(key==='ArrowUp'||key==='ArrowDown')){
      e.preventDefault();e.stopImmediatePropagation();
      const rows=[...list.querySelectorAll('button:enabled'),tray.querySelector('.cap button')];
      const i=rows.indexOf(document.activeElement),step=e.shiftKey||key==='ArrowUp'?-1:1;
      rows[i<0?0:(i+step+rows.length)%rows.length].focus();
    }
  }
  window.addEventListener('keydown',onKey,true);
  return ()=>{window.removeEventListener('keydown',onKey,true);modal.disconnect();css.remove();menu.inert=false;menu.removeAttribute('tabindex');};
}
