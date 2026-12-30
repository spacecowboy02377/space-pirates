"""Assemble a bounded unified diff from read-only release-matched sources. No in-place edits."""
from difflib import unified_diff
from fixture import ROOT


def change(file, before, after):
    return ''.join(unified_diff(before.splitlines(keepends=True), after.splitlines(keepends=True),
                                'a/' + file if before else '/dev/null', 'b/' + file, n=3))


def flight():
    path='Playtest/src/orrery.js'
    before=(ROOT/path).read_text(encoding='utf8')
    start=before.index('    float solar=dot(normalize(worldN)')
    end=before.index('    #include <opaque_fragment>',start)
    fragment='''    float solar=dot(normalize(worldN),sunAxis);
    // Observatory's navy palette in linear RGB. Fade out mixed coast, city and ice taps.
    vec3 c=diffuseColor.rgb;
    float water=(1.-smoothstep(.0037,.00478,c.r))*smoothstep(.022,.044,c.b-c.g)
               *(1.-smoothstep(.067,.088,c.g))*(1.-smoothstep(0.,.001,emissiveColor.r));
    float day=smoothstep(0.,.30,solar);
    vec3 viewDir=normalize(vViewPosition);
    float facing=clamp(dot(viewDir,normal),0.,1.);
    // Restrict the narrow GGX finish to the solar reflection, not the blue fill.
    vec3 keyDir=mat3(viewMatrix)*sunAxis;
    float mirror=dot(reflect(-viewDir,normal),keyDir);
    // Cross-sun spread naturally becomes circular at normal incidence.
    float across=dot(viewDir,cross(keyDir,normal));
    float footprint=1./(1.+16.*max(0.,1.-mirror+7.*across*across));
    float seaLobe=footprint*smoothstep(.075,.42,facing)*smoothstep(.17,.51,solar);
    roughnessFactor=mix(roughnessFactor,mix(.77,.66-.25*seaLobe,water),day);
    totalEmissiveRadiance*=1.-smoothstep(-.26,.22,solar);`).replace('#include <opaque_fragment>',`
    float glancing=1.-facing;
    outgoingLight*=.77;
    outgoingLight+=vec3(.049,.215,.43)*glancing*glancing*(.2+smoothstep(-.2,.4,solar))*(1.-.55*day);
'''
    return change(path,before,before[:start]+fragment+before[end:])
