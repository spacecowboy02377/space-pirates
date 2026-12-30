"""Verify editable source reopens with all of its sail maps packed, root names and face counts intact."""
import sys, bpy, numpy as np
from pathlib import Path
root=Path(__file__).resolve().parent
sys.path.insert(0,root.as_posix())
from forge import NAMES,PARTS,DEST
from exchange import parse_fleet
for d in NAMES:
    tag='%02d'%d
    bpy.ops.wm.open_mainfile(filepath=(root/'Source'/(tag+'.blend')).as_posix(),load_ui=False,use_scripts=False)
    s=bpy.context.scene
    parts=parse_fleet((DEST/(tag+'.bytes')).read_bytes())[1]
    expected={name:(group,len(p),len(f)) for group,name,i,p,n,uv,t,f in parts}
    actual={o.name:(o.parent.name,len(o.data.vertices),len(o.data.polygons)) for o in s.objects if o.type=='MESH'}
    assert actual==expected,(d,actual.keys()^expected.keys())
    for group,name,i,p,n,uv,t,f in parts:
        ob=s.objects[name]
        co=np.empty(p.size,'f'); ob.data.vertices.foreach_get('co',co)
        local=co.reshape(-1,3); world=np.asarray(ob.matrix_world)
        coords=local@world[:3,:3].T+world[:3,3]
        assert np.allclose(coords,p[:,[0,2,1]]*[-1,-1,1],atol=1e-4),name
    assert {o.name for o in s.objects if o.type=='EMPTY'}==set(PARTS)
    maps={node.image for m in bpy.data.materials if m.node_tree for node in m.node_tree.nodes if node.type=='TEX_IMAGE'}
    assert maps and all(im.packed_file and im.size[0]>512 for im in maps)
    assert len([o for o in s.objects if o.type=='CAMERA'])==5
    print(tag,len(actual),'renderers,',len(maps),'packed images, five cameras. OK')
