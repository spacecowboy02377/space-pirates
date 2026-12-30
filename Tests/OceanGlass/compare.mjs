// Drive the unmodified trial math from reflected Unity inputs and measure a float attachment.
export function probes(){
  const {T}=window.lib,{trial,r,check,require}=window.lab;
  const s={vertexShader:T.ShaderLib.standard.vertexShader,fragmentShader:T.ShaderLib.standard.fragmentShader,uniforms:{}};
  trial.onBeforeCompile(s,r);
  const first=s.fragmentShader.indexOf('float solar='),last=s.fragmentShader.indexOf('#include <lights_physical_fragment>',first);
  require(first>0&&last>first,'material contract not found');
  const math=s.fragmentShader.slice(first,last);
  const quad=new T.Scene(),camera=new T.OrthographicCamera(-1,1,1,-1,0,1),target=new T.WebGLRenderTarget(1,1,{type:T.FloatType});
  const uni={};for(const n of ['worldN','sunAxis','vViewPosition','inputRGB'])uni[n]={value:new T.Vector3()};
  uni.city={value:0};uni.baseRough={value:0};
  const m=new T.ShaderMaterial({uniforms:uni,vertexShader:'void main(){gl_Position=vec4(position.xy,0.,1.);}',
    fragmentShader:`uniform vec3 worldN,sunAxis,vViewPosition,inputRGB;uniform float city,baseRough;
    void main(){vec3 normal=worldN;vec4 diffuseColor=vec4(inputRGB,1.),emissiveColor=vec4(city);
    float roughnessFactor=baseRough;vec3 totalEmissiveRadiance=vec3(1.);
    ${math}\n gl_FragColor=vec4(roughnessFactor,totalEmissiveRadiance.r,water,1.);}`});
  const geometry=new T.PlaneGeometry(2,2);quad.add(new T.Mesh(geometry,m));
  const samples=[],water=[.0027,.020,.090],land=[.21,.12,.04];
  function add(name,cos,base,city=0,angle=0,rough=.64,spin=null){
    const x=Math.sqrt(1-cos*cos),key=[x,cos,0],eye=[-x*Math.cos(angle),Math.abs(cos),x*Math.sin(angle)],normal=[0,1,0];
    if(spin)for(const v of [normal,key,eye])new T.Vector3().fromArray(v).applyQuaternion(spin).toArray(v);
    const read=(u,v)=>u.value.set(-v[0],v[1],v[2]);read(uni.sunAxis,key);read(uni.worldN,normal);read(uni.vViewPosition,eye);
    uni.inputRGB.value.fromArray(base);uni.city.value=city;uni.baseRough.value=rough;
    r.setRenderTarget(target);r.render(quad,camera);const a=new Float32Array(4);r.readRenderTargetPixels(target,0,0,1,1,a);
    require(a[3]===1&&a.every(Number.isFinite),'invalid float response');
    samples.push({name,input:{key,eye,normal,base,city,rough},gl:[a[0],a[1]],water:a[2]});
  }
  add('wet-mirror',.6,water);add('dry-mirror',.6,land);add('city-mirror',.6,water,.42);add('ice',.75,[.77,.84,.92]);
  add('shelf',.6,[.0041,.08,.13]);add('mixed',.6,[.0038,.023,.054],.0005);
  add('cross',.6,water,0,.119);add('outside',.6,water,0,1.39);add('nadir',1,water);add('low-key',.34,water);
  for(const c of [-.96,-.26,-.23,-.08,0,.08,.17,.22,.29,.46,.79])add(`solar-${c}`,c,water,0,0,.704);
  // Aim real game-space and legacy panorama axes at the same oblique test cone.
  for(const [name,axis] of [['flight',[-.41,.84,-.37]],['fallback',[-.74051433,.31730467,-.59241563]]]){
    const spin=new T.Quaternion().setFromUnitVectors(new T.Vector3(.8,.6,0),new T.Vector3(...axis).normalize());
    for(const [id,offset] of [['center',0],['left',-.1],['right',.1]])add(`${name}-${id}`,.6,water,0,offset,.71,spin);
  }
  r.setRenderTarget(null);geometry.dispose();m.dispose();target.dispose();check();
  return samples;
}
