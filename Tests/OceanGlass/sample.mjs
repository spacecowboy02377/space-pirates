// Separate diagnostic passes after the actual A/B frames have been saved. Never used as beauty output.
export function regions(){
  const {T,sunward}=window.lib,{r,scene,camera,sys,check,last,w,h,lut,stock,trial,posts,half}=window.lab;
  const {a,b,lean}=last;
  const target=new T.WebGLRenderTarget(w,h,{type:T.HalfFloatType}),original=camera.projectionMatrix.clone();
  if(!lean){camera.projectionMatrix.elements[8]+=-.4375*2/w;camera.projectionMatrix.elements[9]+=.389*2/h;camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();}
  const probe=new T.Scene();probe.environment=scene.environment;probe.environmentRotation.copy(scene.environmentRotation);probe.environmentIntensity=scene.environmentIntensity;
  for(const obj of scene.children.filter(m=>m.isLight)){
    const l=obj.clone();l.castShadow=false;if(l.target){l.target.position.copy(obj.target.position);probe.add(l.target);}probe.add(l);
  }
  function sample(mesh,mat){const clone=new T.Mesh(mesh.geometry,mat);clone.position.copy(mesh.position);clone.scale.copy(mesh.scale);clone.quaternion.copy(mesh.quaternion);
    probe.add(clone);r.setRenderTarget(target);r.render(probe,camera);const data=half(target);probe.remove(clone);return data;}
  // Identical sphere, map filters and pixel centres. Three patches are used only to read intermediates.
  const materials=window.lab.debug??={};
  function read(name,shader,source=stock){
    if(!materials[name]){
      const m=materials[name]=source.clone();m.customProgramCacheKey=()=>`glass:debug:${name}`;
      m.onBeforeCompile=(s,renderer)=>{source.onBeforeCompile(s,renderer);s.fragmentShader=s.fragmentShader.replace('#include <opaque_fragment>',`gl_FragColor=vec4(${shader});`);};
    }
    return sample(sys.earth,materials[name]);
  }
  const color=read('color','diffuseColor.rgb,emissiveColor.r');
  const normal=read('geometry','solar,dot(normal,normalize(vViewPosition)),dot(mat3(viewMatrix)*sunAxis,reflect(-normalize(vViewPosition),normal)),1.');
  const light='vec3(.2126,.7152,.0722)';
  const sources=read('sources',`dot(totalDiffuse,${light})*.77,dot(totalSpecular,${light})*.77,dot(totalEmissiveRadiance,${light})*.77,dot(outgoingLight,${light})`);
  const surface=read('trial','outgoingLight,material.roughness',trial),before=sample(sys.earth,stock);
  const cloudMat=materials.cloud??=new T.MeshBasicMaterial({map:sys.clouds.material.map});
  // Basic opaque forces alpha to 1; read the sampled coverage into RGB before output instead.
  cloudMat.onBeforeCompile=s=>{s.fragmentShader=s.fragmentShader.replace('#include <opaque_fragment>','gl_FragColor=vec4(diffuseColor.aaa,1.);');};
  const clouds=sample(sys.clouds,cloudMat);
  r.setRenderTarget(null);target.dispose();camera.projectionMatrix.copy(original);camera.projectionMatrixInverse.copy(original).invert();check();
  const ybyte=(p,i)=>.2126*p[i]+.7152*p[i+1]+.0722*p[i+2];
  const yhdr=(p,i)=>.2126*lut[p[i]]+.7152*lut[p[i+1]]+.0722*lut[p[i+2]];
  const all={},mark=new Uint8Array(w*h*4);
  let n=0,wet=0,landCount=0,nightCount=0,nightLeaks=0,cityCount=0,landLeak=0,glint=0,waterGlint=0,coreDelta=0;
  for(let i=0;i<normal.length;i+=4){
    mark[i+3]=255;if(!normal[i+1]&&!normal[i]&&!normal[i+2])continue;n++;
    const sun=lut[normal[i]],eye=lut[normal[i+1]],align=lut[normal[i+2]],alpha=lut[clouds[i]],night=lut[color[i+3]];
    const red=lut[color[i]],green=lut[color[i+1]],blue=lut[color[i+2]];
    // Independently apply Observatory's night-coast rule with a gap for filtered texels.
    const sea=red<.00478&&green<.08866&&blue>.02624&&blue>green&&night<.002;
    const land=red>.00699||green>.10||blue<.025||night>.06;
    const dry=alpha<.08,day=sun>.26,hot=align>=.997&&day,band=align>.4&&align<.91&&eye>.28&&day;
    const va=ybyte(a.raw,i),vb=ybyte(b.raw,i),rise=vb-va,sa=yhdr(before,i),sb=yhdr(surface,i);
    const ra=lean?0:yhdr(a.scene,i),rb=lean?0:yhdr(b.scene,i);
    const rough=lut[surface[i+3]],alight=lut[sources[i]],spec=lut[sources[i+1]],emission=lut[sources[i+2]],veil=lut[sources[i+3]]-alight-spec-emission;
    wet+=sea;landCount+=land;nightCount+=sun<-.26;cityCount+=night>.06&&sun<-.26;
    if(sun<-.26&&Math.abs(sa-sb)>.0005)nightLeaks++;
    if(day&&rough<.55){glint++;waterGlint+=sea;landLeak+=land;}
    if(hot&&sea&&dry)coreDelta=Math.max(coreDelta,rise);
    mark[i]=land?156:sea?5:65;mark[i+1]=sea?94:land?68:65;mark[i+2]=sea?155:land?29:65;
    if(align>=.997&&day){mark[i]=255;mark[i+1]=sea?255:32;mark[i+2]=sea?186:96;}
    function add(key){
      let q=all[key];if(!q)q=all[key]={n:0,A:0,B:0,rise:0,surfaceA:0,surfaceB:0,sceneA:0,sceneB:0,cloud:0,rough:0,diffuse:0,spec:0,emission:0,veil:0,coat:0,clipA:0,clipB:0,brightA:0,brightB:0,peakA:0,peakB:0,blueA:0,blueB:0};
      q.n++;q.A+=va;q.B+=vb;q.rise+=rise;q.surfaceA+=sa;q.surfaceB+=sb;q.sceneA+=ra;q.sceneB+=rb;q.cloud+=alpha;q.rough+=rough;
      q.diffuse+=alight;q.spec+=spec;q.emission+=emission;q.veil+=veil;q.coat+=ra-sa;
      q.clipA+=Math.max(a.raw[i],a.raw[i+1],a.raw[i+2])===255;q.clipB+=Math.max(b.raw[i],b.raw[i+1],b.raw[i+2])===255;
      q.brightA+=va>=215;q.brightB+=vb>=215;q.peakA=Math.max(q.peakA,va);q.peakB=Math.max(q.peakB,vb);q.blueA+=a.raw[i+2];q.blueB+=b.raw[i+2];
    }
    add('globe');if(sea&&hot&&dry)add('core');if(land&&hot&&dry)add('landCore');if(sea&&hot&&alpha>.7)add('cloudCore');
    if(sea&&band&&dry)add('outer');if(day&&dry&&eye<.38&&eye>.17)add('limb');if(day&&dry&&land)add('land');if(day&&dry&&sea)add('sea');
    if(sun<-.26&&night>.06)add('cities');if(sun<-.26)add('night');if(day&&night>.06)add('noonCities');if(Math.abs(sun)<.12)add('dusk');
  }
  for(const q of Object.values(all))for(const k of Object.keys(q))if(k!=='n'&&!k.startsWith('peak'))q[k]/=q.n;
  return {regions:all,counts:{n,wet,landCount,nightCount,nightLeaks,cityCount,glint,waterGlint,landLeak,coreDelta},mask:window.lab.png(mark)};
}
