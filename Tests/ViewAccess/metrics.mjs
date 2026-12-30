// Read-only HUD checks shared by the local Flight QA runner.
function luminance(rgb) {
  const [r,g,b] = rgb.map(v => v / 255).map(v => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
  return 0.2126*r + 0.7152*g + 0.0722*b;
}

export function contrast(foreground, background) {
  const a = luminance(foreground), b = luminance(background);
  return (Math.max(a,b) + 0.05) / (Math.min(a,b) + 0.05);
}

export function covered([l,t,r,b], [x,y,z,w]) {
  const width = Math.min(r,z) - Math.max(l,x), height = Math.min(b,w) - Math.max(t,y);
  return width > 0 && height > 0 ? [width,height] : null;
}

export function occlusions({surfaces, text}) {
  const result = [];
  function check(id, by) {
    const source = text[id]?.bounds ?? surfaces[id], mask = surfaces[by];
    if (!source || !mask) return;
    const pixels = covered(source,mask);
    if (pixels) result.push({what:'overlap',id,by,pixels});
  }
  for (const id of ['meter','meterText','guide','alarm','toast','readiness','detail','pilot','secondary','sector']) check(id,'tray');
  for (const id of ['alarm','toast']) for (const by of ['vessel','lock','loss']) check(id,by);
  for (const id of ['meter','meterText','guide','tray']) check(id,'loss');
  check('log','vessel');
  return result;
}

// Estimate, not a WCAG certification: median background one row above/below
// each text range from the real framebuffer. Never replace the game's CSS.
export function screenContrast(text, {width,height,data}) {
  const samples = {};
  for (const [id,{bounds:[l,t,r,b],rgb}] of Object.entries(text)) {
    const colors=[];
    for (const y of [t-1,b]) {
      if (y<0 || y>=height) continue;
      for (let x=Math.max(0,l); x<Math.min(r,width); ++x) {
        const i=(y*width+x)*4;
        colors.push([data[i],data[i+1],data[i+2]]);
      }
    }
    if (!colors.length) continue;
    const background=colors.sort((a,b)=>luminance(a)-luminance(b))[Math.floor(colors.length/2)];
    samples[id]={background,ratio:+contrast(rgb,background).toFixed(2)};
  }
  return samples;
}
