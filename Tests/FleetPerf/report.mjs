import {stats} from './metrics.mjs';

export const labels=['Lean','High','Cinema'];
const fmt=(n,p=2)=>Number.isFinite(n)?n.toFixed(p):'—';
const int=n=>fmt(n,0);
const signed=n=>n==null?'—':(n>0?'+':'')+fmt(n);

export function summarize(frames) {
  const by=k=>frames.map(f=>f[k]).filter(v=>v!==null);
  const out={};
  for(const k of ['frameMs','rafMs','submitMs','drawMs','snapshotMs','gpuMs','calls','triangles','lines','points',
    'shots','holes','jsBytes','textures','geometries','programs']) {
    const values=by(k);
    out[k]=values.length?stats(values):null;
  }
  out.fps=1000/out.frameMs.mean;
  out.over33=frames.filter(f=>f.frameMs>1000/30).length;
  out.over50=frames.filter(f=>f.frameMs>50).length;
  out.over100=frames.filter(f=>f.frameMs>100).length;
  return out;
}

export function fields(row) {
  const {timing:t,live}=row;
  return {p50:t.frameMs.p50,p95:t.frameMs.p95,p99:t.frameMs.p99,frameMean:t.frameMs.mean,
    submitP95:t.submitMs.p95,gpuP95:t.gpuMs?.p95??null,calls:t.calls.p50,triangles:t.triangles.p50,
    heapMiB:live.heapMiB,backingMiB:live.backingMiB,geometries:live.geometries,textures:live.textures,programs:live.programs};
}

export function markdown(result) {
  const {plan:p,rows,lifecycle,comparison:c}=result;
  const lines=[`# FleetPerf · ${result.run}`, '',
    `**${result.errors.length?'ERROR':result.warnings.length||c?.valid===false?'INVALID / review warnings':c?.regressions.length?'REGRESSION ALERT':c?'No threshold alerts':'Reference only — not an LOD comparison'}**`, '',
    `Flight Test, Chromium ${result.browser} · ${result.gpu} · ${result.time}`, '',
    `Input: \`${result.source??result.stage}\` · stage assets: \`${result.stage}\` · detail check: ${result.expect}.`, '',
    `Flight JS SHA-256: \`${result.bundleSHA}\`  `,
    `Offline .NET packet tape SHA-256: \`${result.tapeSHA}\``, '',
    `Single page, ${p.width}×${p.height} CSS px, DPR ${result.environment.dpr}. 12 undocked crews × 12 berths, four designs. ${p.rounds} windows × ${p.frames} measured draws per case; ${p.warm} warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.`, '',
    '## Frame pacing and work', '',
    'All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.', '',
    '| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|'];
  for(const {key,timing:t} of rows) {
    const f=t.frameMs;
    lines.push(`| [${key}](${key}.json) | ${f.n} | ${fmt(t.fps)} | ${fmt(f.mean)} | ${fmt(f.p50)} | ${fmt(f.p95)} | ${fmt(f.p99)} | ${fmt(f.max)} | ${t.over33} / ${t.over50} / ${t.over100} | ${fmt(t.submitMs.p95)} | ${fmt(t.gpuMs?.p95)} (${t.gpuMs?.n??0}) | ${int(t.calls.p50)} | ${int(t.triangles.p50)} | ${t.shots.min}–${t.shots.max} |`);
  }
  lines.push('', '## Field proof and retained memory', '',
    'PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.', '',
    '| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|');
  for (const row of rows) {
    const a=row.audits.at(-1),q=a.count,s=row.live;
    lines.push(`| [${row.key}](${row.key}.png) | ${a.buffer.join('×')} | ${a.shadowMap?.join('×')??'Off'} | ${q.visible} / ${q.loaded} | ${q.full} / ${q.lod} | ${q.near} / ${q.far} | ${fmt(s.heapMiB)} | ${fmt(s.backingMiB)} | ${s.geometries} / ${s.textures} / ${s.programs} |`);
  }
  lines.push('','## Loss, relaunch and teardown','',
    'Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.', '',
    '| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |',
    '|---|---:|---:|---:|---:|---:|---:|');
  for(const l of lifecycle) for(const [i,cycle] of l.cycles.entries()) {
    const a=cycle.after,b=cycle.empty;
    lines.push(`| ${labels[l.level]} | ${i+1} | ${cycle.replaced} | ${cycle.respawn.visible} | ${fmt(a.heapMiB)} → ${fmt(b.heapMiB)} | ${fmt(a.backingMiB)} → ${fmt(b.backingMiB)} | ${b.geometries} / ${b.textures} / ${b.programs} |`);
  }
  if(c) {
    lines.push('','## Before / after', '', `Reference: \`${result.before}\`. Signed change = candidate minus reference. Positive work/time/memory deltas cost more. ${c.valid?'':'**Invalid capture: do not interpret performance.**'}`,'',
      '| Case | Metric | Before | After | Change | % |','|---|---|---:|---:|---:|---:|');
    for(const [name,delta] of Object.entries(c.delta)) for(const [key,d] of Object.entries(delta)) if(d)
      lines.push(`| ${name} | ${key} | ${fmt(d.before)} | ${fmt(d.after)} | ${signed(d.change)} | ${signed(d.percent)} |`);
  }
  const issues=[...result.errors,...result.warnings,...(c?.regressions??[])];
  if(issues.length) lines.push('','## Alerts','',...issues.map(s=>`- ${s}`));
  lines.push('','See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.','');
  return lines.join('\n');
}
