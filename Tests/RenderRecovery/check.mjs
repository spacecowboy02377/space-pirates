// Validate the recording independently, not just the fact that Chrome fired a restored event.
import {readFileSync} from 'node:fs';
import {pathToFileURL} from 'node:url';

export function check(r) {
  const failures=[];
  const expect=(v,m)=>{if(!v) failures.push(m);};
  expect(r.finished && !r.fatal, 'completed recording');
  expect(/SwiftShader/i.test(r.renderer), 'software WebGL');
  expect(r.unchanged && (/^Stage-[A-Za-z0-9_-]{1,30}$/.test(r.kind) ? r.bundle===r.served : r.kind==='Stage-J + probe-refresh.diff' && r.served===r.candidate && r.served!==r.bundle && r.patch),'verified staged input');
  expect(r.pages===1 && r.sockets===1 && r.starts===1 && r.drops===0 && !r.backwards,'one continuous voyage');
  expect(!r.errors.length && !r.blocked.length && !r.messages.some(m=>/GL_INVALID|GL_OUT_OF_MEMORY|WebGL: (?:INVALID_|OUT_OF_MEMORY)/.test(m)),'no console/page/network failures');
  expect(r.released && r.privateRemoved,'host stopped and disposable data removed');
  const {before,cycles=[]}=r;
  expect(cycles.length===2,'two cycles');
  if(!before)return [...failures,'missing baseline'];
  const base=before.frames.at(-1);
  const surfaces=['sail','hull','stone','crystal'];
  function validate(s,tag) {
    const {frames,hud,wire}=s;
    expect(hud.game && hud.hud && hud.visible && hud.muted && hud.code===before.hud.code && hud.radar>500 && hud.scope>10,tag+' HUD, radar & target');
    expect(wire.id===before.wire.id && wire.ship===before.wire.ship && wire.lock===before.wire.lock && !wire.paused && !wire.online,tag+' same crew, ship & ore');
    expect(frames.length>=2,tag+' successive frames');
    for(const [i,f] of frames.entries()) {
      const label=tag+' frame '+(i+1), {taa,glow,present}=f;
      expect(!f.lost && !f.errors.length && f.rgb?.range>50 && f.rgb?.nonzero>.25,label+' real colour framebuffer, no GL errors');
      for (const key of surfaces) {
        const m=f[key];
        expect(m?.draws>0 && m?.map?.w>1,label+' '+key+' mapped draw');
        for(const slot of key==='sail'||key==='hull'?['map','normalMap','roughnessMap']:['map']) {
          const t=m?.[slot], b=base[key]?.[slot];
          expect(t?.sha256 && t.sha256===b?.sha256 && t.range>0 && (tag==='before'||t.id!==b.id),label+' '+key+'.'+slot+' texels');
        }
        const env=m?.envMap, ref=base[key]?.envMap;
        expect(env?.w>1 && env?.range>0 && env?.sha256 && env.sha256===ref?.sha256 && (tag==='before'||env.id!==ref.id),label+' '+key+' environment probe');
      }
      expect(f.stone?.map?.id===f.stone?.bumpMap?.id && f.crystal?.map?.id===f.crystal?.emissiveMap?.id,label+' lode relief & emission');
      expect(taa?.current?.id===f.hull?.target && taa?.zbuffer?.id===f.hull?.depth && taa?.velocity?.w===r.viewport.width && taa?.current?.range>0 && taa?.out?.range>0,label+' HDR + depth + velocity → temporal');
      expect(glow?.tex?.id===taa?.out?.id && glow?.out?.w===Math.floor(r.viewport.width/4) && glow?.out?.range>0 && present?.halo?.id===glow?.out?.id && present?.tex?.id===taa?.out?.id && present?.screen,label+' temporal → glow → screen');
      if(i)expect(taa?.history?.id===frames[i-1].taa?.out?.id && taa?.history?.id!==taa?.out?.id && taa?.history?.sha256===frames[i-1].taa?.out?.sha256,label+' refreshed history');
      if(r.optics)expect(taa?.hold===1 && taa.shutter>0,label+' active temporal blend & shutter');
    }
    // A held simulation tick has no moving geometry; the pass correctly clears it.
    // Require at least one real moving draw and nonzero vectors in every pair.
    if(r.optics)expect(frames.some(f=>f.motion?.draws>0 && f.motion.target===f.taa?.velocity?.id && f.taa?.velocity?.motion>0),tag+' live velocity buffer');
  }
  validate(before,'before');
  let prev=before.wire.frame;
  for(const [i,c] of cycles.entries()) {
    const tag='cycle '+(i+1);
    expect(c.lost?.trusted && c.lost?.prevented && c.lost?.lost && c.restored?.trusted && !c.restored?.lost,tag+' browser loss and restore');
    expect(c.during?.isLost && c.during.hud.hud && c.lossFrame>=prev && c.during.wire.frame>c.lossFrame && c.after?.wire.frame>c.during.wire.frame,tag+' advancing world during and after loss');
    if(c.after){validate(c.after,tag);prev=c.after.wire.frame;}else expect(false,tag+' restored sample');
    expect(c.panel?.name==='Repairs' && c.panel?.closed,tag+' key opens / click closes Repairs');
  }
  expect(r.throttle?.move && r.throttle?.neutral && r.throttle?.wire.throttle>0 && /\b[1-9]\d*% sail/.test(r.throttle?.hud.readiness) && r.throttle?.braked, 'helm down/up, authoritative throttle, HUD and brake');
  return failures;
}
if(process.argv[1] && import.meta.url===pathToFileURL(process.argv[1]).href){
  const r=JSON.parse(readFileSync(process.argv[2],'utf8')),failures=check(r);
  console.log(JSON.stringify({kind:r.kind,failures},null,2));process.exitCode=failures.length?1:0;
}
