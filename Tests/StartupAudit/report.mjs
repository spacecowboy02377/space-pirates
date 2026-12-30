import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';

// Copy literal screenshot regions at 1:1. The captions are outside the captures.
export async function comparison(browser,out,results){
  const examples=[['bootstrap','Missing flight.js'],['webgl','WebGL off'],['texture-decode','Invalid PNG'],
    ['model-fetch','Hull 404'],['model-decode','Truncated GLB'],['audio-decode','Invalid WAV']];
  const rows=examples.map(([id,title])=>[title,...[false,true].map(proposal=>{
    const shot=results.find(r=>r.id===id&&r.proposal===proposal).screens[0];
    return 'data:image/png;base64,'+readFileSync(join(out,shot.path)).toString('base64');
  })]);
  const page=await browser.newPage({offline:true,serviceWorkers:'block'});
  try{
    await page.route('**/*',route=>route.abort());
    const png=await page.evaluate(async rows=>{
      const c=document.createElement('canvas');c.width=1000;c.height=66+rows.length*126;
      const g=c.getContext('2d');g.fillStyle='#081323';g.fillRect(0,0,c.width,c.height);
      g.font='600 17px Segoe UI, sans-serif';g.fillStyle='#f7d69e';g.fillText('Stage-J  /  original',146,35);
      g.fillStyle='#89e8dc';g.fillText('Proposed UI  /  not installed',570,35);
      g.font='600 15px Segoe UI, sans-serif';g.fillStyle='#e8eff4';
      for(const [i,[title,...images]] of rows.entries()){
        const y=54+126*i;g.fillText(title,17,y+61);
        for(const [j,src] of images.entries()){
          const image=new Image();image.src=src;await image.decode();
          g.drawImage(image,58,478,408,118,146+j*424,y,408,118);
        }
      }
      return c.toDataURL().split(',')[1];
    },rows);
    writeFileSync(join(out,'before-after.png'),Buffer.from(png,'base64'));
  }finally{await page.context().close();}
}

export function report(out,results){
  const shipped=results.filter(r=>!r.proposal);
  const pairs=shipped.map(r=>[r,results.find(p=>p.proposal&&r.id===p.id)]);
  for(const [r,p] of pairs){
    assert(r.passed&&p.passed);
    assert.deepEqual(r.faults,p.faults);
    assert.equal(r.initial.game,p.initial.game);
    assert.equal(r.retry?.game,p.retry?.game);
    assert.equal(r.reload?.game,p.reload?.game);
    assert.deepEqual(r.pageErrors,p.pageErrors);
  }
  const menu=pairs.filter(([r])=>!r.initial.game);
  const link=r=>'[`'+r.initial.note+'`]('+r.screens[0].path+')';
  const table=menu.map(([r,p])=>{
    const [path,mode]=Object.entries(r.faults)[0]??['WebGL 2','disabled'];
    const retry=r.id==='webgl'?'Blocked while disabled':r.reload?'Reload → Set sail':'Set sail';
    return `| ${path} · ${mode} | ${link(r)} | ${link(p)} | ${retry} |`;
  }).join('\n');
  writeFileSync(join(out,'report.md'),`# Stage-J • Flight browser startup

**From D:/space pirates:** \`node Tests/StartupAudit/audit.mjs\` • ${shipped.length} scenarios × original and [isolated UI proposal](../../Tests/StartupAudit/startup-ui.diff). Chrome ${shipped[0].chrome}, offline Playwright; intercepted HTTP and WebSocket only. [Screenshot comparison](before-after.png) · [Raw routes, errors, draws and hashes](audit.json)

**Recovery:** No failed launch sent a start command. Once visual assets were restored, [Set sail worked](screens/texture-decode-recovered.png). Audio needed a [page reload](screens/audio-decode-recovered.png): clicking again made **no second WAV request**. A missing script left Set sail enabled. The proposal disables it until connected and changes the messages, not the loaders. Corrupt HDR still caused a secondary uncaught “${shipped.find(r=>r.id==='sky-decode').pageErrors[0]}” in both versions; retry worked.

**Optional hulls:** [All available](screens/control.png) → [05 missing, 10 truncated, 24 aborted](screens/far-mixed.png) → [all four missing](screens/far-none.png). No warning on screen. The affected ships drew full models; healthy far models stayed in use. Lean view, local FleetPerf frame filtered to a flagship plus four distant ships. Verified unique GLB index counts and passing WebGL depth samples in the main framebuffer, not just the HUD.

Each message links to the 1280×720 screenshot. Proposed notes also fit at 1024×576 and 1920×1080. “Corrupt” is HTTP 200 with a truncated GLB or invalid bytes. The displayed origin is a reserved test fixture. No server, player, saves or build; the patch was projected onto Stage-J responses in memory only.

| Fault | Stage-J | Proposal | Verified recovery |
|---|---|---|---|
${table}
`);
}
