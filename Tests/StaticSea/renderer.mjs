// Replace only the device in Ocean's constructor. The real camera, inputs, post settings,
// matrices, textures and light/shadow machinery still come from the application and Three.
export async function resolve(name,ctx,next){
  if(name==='three' && ctx.parentURL===new URL('../../Playtest/src/stage.js',import.meta.url).href){
    const {url}=await next(name,ctx);
    const source=`export * from ${JSON.stringify(url)};
      export class WebGLRenderer {
        shadowMap={};info={};extensions={has(){return false;}};
        setSize(){}
      }`;
    return {url:'data:text/javascript,'+encodeURIComponent(source),shortCircuit:true};
  }
  return next(name,ctx);
}
