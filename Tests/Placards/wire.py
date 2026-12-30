"""Use production HUD and Placards as-is, with the NativeLayout CPU camera/surface."""
import re


def wire(name, source):
    if name=='OrbitalStage.cs':
        # Exactly the two production camera methods, without a Unity runtime.
        methods=re.findall(r'^        (?:static void DuelFrame|void FrameCamera)\(.*?^        }',source,re.M|re.S)
        assert len(methods)==2
        return ('using UnityEngine;using static UnityEngine.Mathf;using static Solar.StageKit;\n'
                'namespace Solar {public sealed partial class OrbitalStage {\n'+'\n'.join(methods)+'\n}}')
    if name=='GlobePose.cs':
        return source[:source.index('static Quaternion Axis')]+source[source.index('const float EyeRadius='):]
    if name=='Surface.cs':
        # The placard recorder doesn't exercise keyboard metadata or native window sizing.
        return (source.replace('Text,Key,Font', 'Text,Key="",Font')
                .replace('static int width,height;', 'static int width=0,height=0;'))
    return source
