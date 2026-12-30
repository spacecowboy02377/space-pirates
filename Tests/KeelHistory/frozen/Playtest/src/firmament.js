import * as T from 'three';
// The source disk is sub-degree. Its integrated irradiance drives our shadow-casting
// directional light, so take it out of the convolution, not out of the visible sky.
const rad=Math.PI/180,longitude=58.5*rad,latitude=18.5*rad;
export const sunward=new T.Vector3(.41,.84,-.37).normalize();
const disk=new T.Vector3(Math.cos(longitude)*Math.cos(latitude),Math.sin(latitude),Math.sin(longitude)*Math.cos(latitude));
const toSky=new T.Quaternion().setFromUnitVectors(sunward,disk);
const attitude=new T.Matrix3().setFromMatrix4(new T.Matrix4().makeRotationFromQuaternion(toSky));
export function illuminate(renderer,source){
 const {width:w,height:h,data:a}=source.image;
 const w2=w>>1,h2=h>>1,probe=new Uint16Array(w2*h2*4),one=T.DataUtils.toHalfFloat(1),cap=T.DataUtils.toHalfFloat(8);
 // 2:1 box filter in scene-linear radiance. A 512 cube face covers the angular
 // bandwidth of these weathered finishes. Avoid retaining a second full 4K probe.
 const lut=new Float32Array(cap+1);for(let i=0;i<lut.length;i++)lut[i]=T.DataUtils.fromHalfFloat(i);
 for(let j=0,q=0;j<h;j+=2){
  let r=j*w*4;
  for(let x=0;x<w;x+=2,r+=8,q+=4){
   for(let c=0;c<3;c++){
    const b=r+c,p=b+4*w;
    const mean=(lut[Math.min(cap,a[b])]+lut[Math.min(cap,a[b+4])]+lut[Math.min(cap,a[p])]+lut[Math.min(cap,a[p+4])])*.25;
    probe[q+c]=T.DataUtils.toHalfFloat(mean);
   }
   probe[q+3]=one;
  }
 }
 const tex=new T.DataTexture(probe,w2,h2,T.RGBAFormat,T.HalfFloatType);tex.flipY=source.flipY;tex.mapping=T.EquirectangularReflectionMapping;
 tex.minFilter=tex.magFilter=T.LinearFilter;tex.wrapS=T.RepeatWrapping;tex.needsUpdate=true;
 const gen=new T.PMREMGenerator(renderer);const result=gen.fromEquirectangular(tex);tex.dispose();gen.dispose();return result;
}
export function firmament(scene,source,probe){
 scene.environment=probe.texture;scene.environmentIntensity=2.35;
 const spin=new T.Euler().setFromQuaternion(toSky);
 scene.environmentRotation.set(-spin.x,-spin.y,-spin.z);
 source.wrapS=T.RepeatWrapping;source.needsUpdate=true;
 // Sample the original angular texture, not a blurred roughness mip. Only the
 // photographic background gets the shadow lift; object lighting stays linear.
 const dome=new T.Mesh(new T.SphereGeometry(1,40,28),new T.ShaderMaterial({
  side:T.BackSide,depthWrite:false,uniforms:{atlas:{value:source},attitude:{value:attitude}},
  vertexShader:`varying vec3 ray;
   void main(){ray=position;vec4 clip=projectionMatrix*vec4(mat3(viewMatrix)*position,1.);gl_Position=clip.xyww;}`,
  fragmentShader:`uniform sampler2D atlas;uniform mat3 attitude;varying vec3 ray;
   void main(){vec3 d=normalize(attitude*ray);
    vec2 uv=vec2(.5+atan(d.z,d.x)*.159154943,.5+asin(clamp(d.y,-1.,1.))*.318309886);
    vec3 hdr=texture2D(atlas,uv).rgb;
    vec3 haze=min(hdr,vec3(.016,.025,.038));
    vec3 color=haze*vec3(3.55,3.8,4.1)+(hdr-haze)*.92;
    gl_FragColor=vec4(color,1.);
    #include <tonemapping_fragment>
    #include <colorspace_fragment>
   }`
 }));
 dome.name='Solar curtain / deep field';dome.frustumCulled=false;dome.renderOrder=1000;scene.add(dome);
}
