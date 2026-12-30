"""Open each saved Blender file in a cold session and inspect its actual animated scene."""
from math import cos, sin
from mathutils import Matrix, Vector
from pathlib import Path
import json
import struct
import sys

import bpy

ART = Path(__file__).resolve().parents[2] / 'Art'
KEYS = ['02','05','10','24']
BASIS = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))


def check(key, control):
    path = ART / ('Shipyard/Source' if control else 'FittedFleet/Studio') / (key + '.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
    scene = bpy.context.scene
    raw = (ART / 'FittedFleet/Near' / (key + '.glb')).read_bytes()
    doc = json.loads(raw[20:20+struct.unpack_from('<I',raw,12)[0]])
    expected = {}
    roots = []
    for i in doc['scenes'][doc.get('scene', 0)]['nodes']:
        root = doc['nodes'][i]
        roots.append(scene.objects[root['name']])
        for j in root['children']:
            obj = doc['nodes'][j]
            prim, = doc['meshes'][obj['mesh']]['primitives']
            expected[obj['name']] = (root['name'], doc['accessors'][prim['indices']]['count']//3)
    meshes = [o for o in scene.objects if o.type == 'MESH']
    assert {o.name:(o.parent.name,len(o.data.polygons)) for o in meshes} == expected, 'not the fully assembled ship'
    assert scene.camera.name == 'beauty' and scene.frame_current == 0
    assert (scene.frame_start,scene.frame_end,scene.render.fps,scene.render.fps_base) == (0,330,30,1)
    assert not bpy.data.libraries and not scene.render.filepath.startswith(('C:', 'D:'))
    assert not bpy.data.texts or all(not t.use_module for t in bpy.data.texts)
    assert {'beauty','stern','bow','deck','profile','casting','split'} <= {o.name for o in scene.objects if o.type == 'CAMERA'}
    second = {'02':'dial','05':'scroll','10':'crown','24':'transom'}[key]
    assert scene.objects.get(second) and scene.objects[second].type == 'CAMERA'
    env, = [n for n in scene.world.node_tree.nodes if n.type == 'TEX_ENVIRONMENT']
    assert env.image.packed_file and tuple(env.image.size) == (1024, 512)
    assert bytes(env.image.packed_file.data) == (ART / 'FittedFleet/Light/Rig.hdr').read_bytes()
    chunk = memoryview(raw)[28+struct.unpack_from('<I',raw,12)[0]:]
    for im in bpy.data.images:
        if im.type == 'IMAGE':
            assert im.packed_file and im.filepath.startswith('//'), (im.name, im.filepath)
            assert im.packed_files[0].filepath.startswith('//'), im.name
    for image in doc['images']:
        view = doc['bufferViews'][image['bufferView']]
        offset = view.get('byteOffset',0)
        original = chunk[offset:offset+view['byteLength']]
        im = bpy.data.images[image['name']]
        assert bytes(im.packed_file.data) == original, im.name
        assert (im.colorspace_settings.name == 'Non-Color') == im.name.endswith(('_normal','_orm','_constantMetal'))
    textures = set()
    for ob in meshes:
        assert ob.data.uv_layers.active and len(ob.material_slots) == 1
        material = ob.active_material
        nodes = material.node_tree.nodes
        bsdf, = [n for n in nodes if n.type == 'BSDF_PRINCIPLED']
        for slot in ('Base Color','Metallic','Roughness','Normal'):
            assert bsdf.inputs[slot].is_linked, (ob.name, slot)
        for node in nodes:
            if node.type != 'TEX_IMAGE':
                continue
            pic = node.image
            assert pic.packed_file and pic.packed_file.size > 0 and pic.size[0] >= 1
            textures.add(pic.name)
    assert len(textures) >= len(doc['images'])-1, textures
    positions = 0
    for frame in range(331):
        scene.frame_set(frame)
        t = frame/30.
        for k, obj in enumerate(roots):
            up = 2.3 if k >= 5 else -1
            v = Vector((1.7*sin(7*k), up, (3,0,-2,0,-3,3,-2)[k]))
            xyz = BASIS @ (v * t)
            rotation = BASIS @ Matrix.Rotation(.012*t*(k+1), 3, 'X') @ Matrix.Rotation(.19*t*cos(k), 3, 'Z') @ BASIS.transposed()
            assert (obj.matrix_world.translation-xyz).length < 1e-5, (frame, obj.name, obj.matrix_world.translation, xyz)
            error = obj.matrix_world.to_3x3() - rotation
            assert max(abs(c) for v in error for c in v) < 3e-5, (frame, obj.name, error)
            positions += 1
        if frame in (0, 66, 211, 330):
            for ob in meshes:
                assert max(abs(c) for v in ob.matrix_world - ob.parent.matrix_world for c in v) < 1e-5
    print('COLD PASS', key, len(meshes), 'meshes', sum(x[1] for x in expected.values()), 'triangles',
          len(textures), 'linked images', positions, 'poses', flush=True)


args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
for code in [k for k in args if k in KEYS] or KEYS:
    check(code, '--base' in args)
