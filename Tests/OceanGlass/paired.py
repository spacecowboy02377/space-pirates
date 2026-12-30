"""Pair the shader adapter with the validated material; leave all templates and fallbacks intact."""
from fixture import ROOT, TEST, UNITY, archive
from recipe import flight, change


def pair():
    path='Unity/Assets/Scripts/Client/OrbitalStage.cs'
    with archive('Unity',UNITY) as f:
        before=f.read(path).decode('utf8').replace('\r\n','\n')
    anchor='            UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);\n'
    extra='''            // Stock rock never crossed the SSR cutoff. Don't start tracing rays for the new ocean.
            var shader=key=="Earth" && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11 ? Resources.Load<Shader>("OceanGlass") : null;
            Material glass=null;
            if(shader && shader.isSupported){
                var candidate=kit.Keep(new Material(shader));
                if(candidate.FindPass("GBuffer")>=0 && candidate.FindPass("DepthOnly")>=0 &&
                   candidate.FindPass("MotionVectors")>=0 && candidate.FindPass("ShadowCaster")>=0){
                    mat.SetFloat("_ReceivesSSR",0);glass=candidate;
                }
            }
'''
    assert before.count(anchor)==1
    shader=(TEST/'OceanGlass.shader').read_text(encoding='utf8')
    after=before.replace(anchor,extra+anchor+'            if(glass){glass.CopyPropertiesFromMaterial(mat);mat=glass;}\n')
    return flight()+change(path,before,after)+change('Unity/Assets/Resources/OceanGlass.shader','',shader)


if __name__=='__main__':
    (TEST/'OceanGlass.diff').write_text(pair(),encoding='utf8',newline='\n')
    path='Playtest/src/orrery.js'
    before=(ROOT/path).read_text(encoding='utf8')
    anchor=' #include <colorspace_fragment>\n';assert before.count(anchor)==1
    trim=''' #ifdef TONE_MAPPING
 // Direct canvas adds already encoded colours. Limit daylight excess only over the globe.
 // At the Earth tangent, dot(Nhaze,V) = sqrt(1 - (965/992)^2) = .23172.
 gl_FragColor.rgb*=1.-vec3(.49,.52,.655)*smoothstep(0.,.30,l)*smoothstep(.232,.28,d);
 #endif
'''
    (TEST/'LeanRim.diff').write_text(change(path,before,before.replace(anchor,anchor+trim)),encoding='utf8',newline='\n')
