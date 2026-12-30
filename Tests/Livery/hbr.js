// Geometry-only bridge for inspecting actual HBR1 and managed Livery.Cut buffers.
// It intentionally uses WebGL / Flight lighting and is NOT an HDRP render.
import * as T from 'three';

async function body(name,yard) {
  const raw=await (await fetch(`hbr/${name}.bytes`)).arrayBuffer();
  const stream=new DataView(raw), model=new T.Group(), finishes=[];
  yard.models[name].traverse(o=>{if(o.isMesh)finishes.push(o.material);});
  if(stream.getUint32(0,true)!==0x31524248 || finishes.length!==stream.getUint32(4,true)) throw Error('Bad HBR1 '+name);
  let at=8;
  for(const finish of finishes) {
    const g=new T.BufferGeometry(), vertices=stream.getUint32(at+36,true), n=stream.getUint32(at+40,true);
    at+=44;
    // Each batch has its own index space. Copy only the interleaved geometry bytes.
    const interleaved=new T.InterleavedBuffer(new Float32Array(raw.slice(at,at+32*vertices)),8); at+=32*vertices;
    g.setAttribute('position',new T.InterleavedBufferAttribute(interleaved,3,0));
    g.setAttribute('normal',new T.InterleavedBufferAttribute(interleaved,3,3));
    g.setAttribute('uv',new T.InterleavedBufferAttribute(interleaved,2,6));
    g.setIndex(new T.BufferAttribute(new Uint16Array(raw,at,n),1)); at+=2*n;
    model.add(new T.Mesh(g,finish));
  }
  if(at!==raw.byteLength)throw Error('Unexpected HBR1 length');
  return model;
}

export async function preview(managed,app,poses) {
  const {r,scene,yard}=app, width=1280, height=720;
  r.shadowMap.enabled=false; r.setSize(width,height,false);
  const group=new T.Group(), models=await Promise.all(['Crew','Officer','Captain'].map(name=>body(name,yard)));
  group.position.y=1250; group.scale.x=-1; scene.add(group);
  const lens=new T.PerspectiveCamera(58,width/height,.14,12000);
  lens.position.set(0,1250+1.1+8.8,1.1-7); lens.lookAt(0,1251.1,1.1);
  const [map,emissiveMap]=managed.rows.map(raw=>{
    const t=new T.DataTexture(Uint8Array.from(raw),32,1);
    t.colorSpace=T.SRGBColorSpace; t.needsUpdate=true; return t;
  });
  const paint=new T.MeshStandardMaterial({map,emissiveMap,emissive:0xffffff,emissiveIntensity:1.45,metalness:.37,roughness:.41});
  const kits=managed.bodies.map((b,i)=>{
    const g=new T.BufferGeometry(); g.setAttribute('position',new T.Float32BufferAttribute(b.positions,3));
    g.setAttribute('uv',new T.Float32BufferAttribute(b.uv,2)); g.setIndex(b.indices); g.computeVertexNormals();
    const main=models[b.rank].clone(), extra=new T.Mesh(g,paint), [x,z]=poses[i];
    main.position.set(-x,0,z); group.add(main); main.add(extra); extra.scale.x=b.side;
    return extra;
  });
  function frame(show){
    kits.forEach(kit=>{kit.visible=show;}); r.info.reset(); r.render(scene,lens);
    return {image:r.domElement.toDataURL(),calls:r.info.render.calls,triangles:r.info.render.triangles};
  }
  const base=frame(false), fitted=frame(true);
  group.removeFromParent(); models.forEach(m=>m.children.forEach(c=>c.geometry.dispose()));
  kits.forEach(c=>c.geometry.dispose()); paint.dispose(); map.dispose(); emissiveMap.dispose();
  return {error:r.getContext().getError(),images:{'':fitted.image,'-plain':base.image},
    calls:fitted.calls,triangles:fitted.triangles,baseCalls:base.calls,baseTriangles:base.triangles};
}
