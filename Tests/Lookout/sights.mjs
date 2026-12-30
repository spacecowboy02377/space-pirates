// Decode only the saved JPEGs, after both clients leave. No game code or
// WebGL buffers: the existing, now-blank tab supplies the JPEG decoder.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {join} from 'node:path';

export async function compareSights(blank,folder) {
  assert.equal(blank.url(),'about:blank');
  const names=['mark-Beacon','board-Beacon','sidearm-Beacon','active-Rook','intercept-Rook','expired-Rook','control-Rook'];
  const shots=Object.fromEntries(names.map(name=>[name,readFileSync(join(folder,name+'.jpg')).toString('base64')]));
  return blank.evaluate(async shots=>{
    const canvas=new OffscreenCanvas(960,600),ctx=canvas.getContext('2d',{willReadFrequently:true});
    const labels={},impact={};
    for(const [name,encoded] of Object.entries(shots)) {
      const bytes=Uint8Array.from(atob(encoded),c=>c.charCodeAt(0));
      const image=await createImageBitmap(new Blob([bytes],{type:'image/jpeg'}));
      if(image.width!==960 || image.height!==600)throw Error('Unexpected viewport: '+name);
      ctx.drawImage(image,0,0);image.close();
      if(name.endsWith('-Beacon')) {
        // Foreground mask of the sight caption just above the reticle. A
        // changed font or sight layout needs a fresh visual check, not OCR.
        const rgba=ctx.getImageData(430,241,100,15).data;
        const mask=labels[name]=new Set();
        for(let i=0;i<rgba.length;i+=4)if(.299*rgba[i]+.587*rgba[i+1]+.114*rgba[i+2]>=96)mask.add(i);
      } else {
        // Same fixed battery. Keep the sails out of this crop. Transient
        // effects can land between frames, so colour counts are diagnostic.
        const rgba=ctx.getImageData(384,226,192,112).data;
        let cyan=0,amber=0;
        for(let i=0;i<rgba.length;i+=4) {
          const r=rgba[i],g=rgba[i+1],b=rgba[i+2];
          if(g>r+44 && b>r+40 && g>135 && b>130)cyan++;
          if(r>b+42 && g>b+22 && r>145 && g>125)amber++;
        }
        impact[name]={cyan,amber};
      }
    }
    const mark=labels['mark-Beacon'];
    function overlap(other) {
      const union=new Set([...mark,...other]).size;
      return union?Number(((mark.size+other.size-union)/union).toFixed(3)):0;
    }
    return {markPixels:mark.size,boardOverlap:overlap(labels['board-Beacon']),sidearmOverlap:overlap(labels['sidearm-Beacon']),impact};
  },shots);
}
