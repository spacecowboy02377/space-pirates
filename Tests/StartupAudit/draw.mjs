import assert from 'node:assert/strict';
import {readdirSync,readFileSync} from 'node:fs';
import {join} from 'node:path';

// Build witness signatures from the frozen models, not a game flag or a count
// of successful requests. Distinctive indexed primitives are unique across all
// hulls, characters, port, market and LODs, including files deliberately denied.
export function signatures(site){
  const rows=[];
  for(const prefix of ['','lod/']){
    for(const name of readdirSync(join(site,'hull',prefix)).filter(s=>s.endsWith('.glb'))){
      const bytes=readFileSync(join(site,'hull',prefix,name));
      assert.equal(bytes.toString('ascii',0,4),'glTF');
      const doc=JSON.parse(bytes.toString('utf8',20,20+bytes.readUInt32LE(12)));
      for(const mesh of doc.meshes)for(const p of mesh.primitives){
        if(p.indices==null)continue;
        rows.push({model:prefix+name.slice(0,-4),mesh:mesh.name,count:doc.accessors[p.indices].count});
      }
    }
  }
  const unique=rows.filter(row=>rows.filter(x=>x.count===row.count).length===1);
  const selected=[];
  for(const code of ['02','05','10','24'])for(const key of [code,'lod/'+code]){
    const group=unique.filter(x=>x.model===key).sort((a,b)=>b.count-a.count).slice(0,4);
    assert.equal(group.length,4,key);
    selected.push(...group);
  }
  return Object.fromEntries(selected.map(row=>[row.count,row]));
}

export async function drawWitness(page,sigs){
  // Use the actual orbit and wheel controls to put the recorded fleet in view.
  await page.mouse.move(620,355);
  await page.mouse.down({button:'right'});
  await page.mouse.move(628,260);
  await page.mouse.up({button:'right'});
  await page.mouse.wheel(0,700);
  return page.evaluate(async sigs=>{
    const frame=()=>new Promise(requestAnimationFrame);
    const gl=document.querySelector('#sky').getContext('webgl2');
    const info=gl.getExtension('WEBGL_debug_renderer_info');
    const renderer=gl.getParameter(info?info.UNMASKED_RENDERER_WEBGL:gl.RENDERER);
    const t=performance.now();
    for(let i=0;i<6||performance.now()-t<425;i++)await frame();
    const real=gl.drawElements,queries=[];
    // Lean draws the player view into the default framebuffer. Exclude offscreen
    // passes, and wait for actual depth witnesses, not just draw submissions.
    gl.drawElements=function(mode,count,type,offset){
      if(mode!==gl.TRIANGLES||!sigs[count]||gl.getParameter(gl.DRAW_FRAMEBUFFER_BINDING)!==null)
        return real.apply(this,arguments);
      const q=gl.createQuery();
      gl.beginQuery(gl.ANY_SAMPLES_PASSED,q);
      try{return real.apply(this,arguments);}
      finally{gl.endQuery(gl.ANY_SAMPLES_PASSED);queries.push([sigs[count],q]);}
    };
    try{await frame();}finally{delete gl.drawElements;}
    gl.flush();
    for(let i=0;i<30&&queries.length&&!gl.getQueryParameter(queries.at(-1)[1],gl.QUERY_RESULT_AVAILABLE);i++)await frame();
    const draws=queries.map(([s,q])=>{
      const passed=gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE)?gl.getQueryParameter(q,gl.QUERY_RESULT):null;
      gl.deleteQuery(q);
      return {...s,passed};
    });
    return {draws,renderer,contextLost:gl.isContextLost(),glError:gl.getError()};
  },sigs);
}

export function verifyDraws({draws,glError,contextLost},faults){
  assert.equal(glError,0);assert(!contextLost);
  const expected=['02',...['02','05','10','24'].map(code=>faults[`hull/lod/${code}.glb`]?code:'lod/'+code)];
  assert.deepEqual([...new Set(draws.map(d=>d.model))].sort(),[...new Set(expected)].sort(),'Wrong model on screen');
  for(const key of new Set(expected)){
    const matches=draws.filter(d=>d.model===key);
    const copies=expected.filter(x=>x===key).length;
    assert.equal(matches.length,4*copies,`Missing indexed primitives for ${key}`);
    assert.equal(new Set(matches.map(d=>d.mesh)).size,4,`Incomplete mesh witnesses for ${key}`);
    if(copies>1)assert(matches.filter(d=>d.passed).length>4,`Missing second ${key} depth witness`);
    assert(matches.every(d=>d.passed!==null)&&matches.some(d=>d.passed),`No depth witness for ${key}`);
  }
}
