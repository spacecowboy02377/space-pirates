// Inject into the existing HDR resolve. tex.a holds this frame's linear eye depth
// in metres, not filtered history. Keep contact out of reprojection and bloom.
export const deckShade=`
float crevice(ivec2 p,ivec2 d,float z){
 vec2 dz=z-vec2(texelFetch(tex,p+d,0).a,texelFetch(tex,p-d,0).a);
 // Opposed slopes cancel on a flat deck. Reject a depth break on either side.
 float bend=smoothstep(.038,.122,dz.x+dz.y);
 // A single recessed pixel between two planks flickers with projection jitter:
 // require at least one side to support the receiver instead of shading the slit.
 float support=1.-smoothstep(.03,.09,min(dz.x,dz.y));
 return bend*support*(1.-smoothstep(.22,.39,max(abs(dz.x),abs(dz.y))));
}
float deckLight(vec4 surface){
 float z=surface.a,peak=max(surface.r,max(surface.g,surface.b));
 // Preserve lamps and saturated glass, including dim fringes below bloom.
 float base=min(surface.r,min(surface.g,surface.b));
 if(z>=25.||z<=0.||peak>=.70||base<=.04*peak)return 1.;
 // Approximate 6 and 15 cm radii at the 56-degree walking FOV; integer taps
 // cannot interpolate a foreground silhouette into the depth of the sky.
 float r=clamp(.14/(z*px.y),2.5,14.);
 vec2 edge=min(vUv,1.-vUv)/px;
 if(min(edge.x,edge.y)<r+.5)return 1.;
 ivec2 p=ivec2(gl_FragCoord.xy);
 // Looking down the plank run, even an oblique pair may see the bottom of a
 // subpixel seam as a corner. Reject it before the wider taps see both boards.
 float lip=z-max(texelFetch(tex,p+ivec2(1,0),0).a,texelFetch(tex,p-ivec2(1,0),0).a);
 if(lip>.03)return 1.;
 ivec2 a=ivec2(round(r*vec2(.38,.22))),b=ivec2(round(r*vec2(.5,.866)));
 float inner=crevice(p,a,z)+crevice(p,ivec2(-a.x,a.y),z)+crevice(p,ivec2(0,round(.44*r)),z);
 float outer=crevice(p,b,z)+crevice(p,ivec2(-b.x,b.y),z)+crevice(p,ivec2(round(r),0),z);
 float gain=smoothstep(.04,.17,base/peak)*(1.-smoothstep(.40,.70,peak));
 return 1.-min(.18,.078*inner+.045*outer)*(1.-smoothstep(16.,25.,z))*gain;
}`;
