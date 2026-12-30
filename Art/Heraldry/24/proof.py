"""python -B proof.py [--draft] — headless Blender Cycles CPU + Pillow.
Imports both files as-is. No staged copy, per-part transform or hull edit.
"""
from pathlib import Path
import os
import sys

HERE = Path(__file__).resolve().parent


def render(output, draft):
    import bpy
    import numpy as np
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.temporary_directory = str(output)
    bpy.context.preferences.addons['cycles'].preferences.compute_device_type = 'NONE'
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.render.compositor_device = 'CPU'
    scene.cycles.device = 'CPU'
    scene.cycles.denoiser = 'OPENIMAGEDENOISE'
    scene.cycles.denoising_use_gpu = False
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 5
    scene.cycles.diffuse_bounces = 2
    scene.cycles.samples = 5 if draft else 30
    scene.cycles.seed = 24
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = -.78
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.resolution_percentage = 50 if draft else 100
    print('CPU proof:', scene.cycles.device, scene.cycles.denoiser, 'GPU denoise:',
          scene.cycles.denoising_use_gpu, flush=True)
    for asset in (HERE.parents[1]/'Shipyard/Web/24.glb', HERE/'24.glb'):
        bpy.ops.import_scene.gltf(filepath=str(asset), import_shading='NORMALS',
                                  merge_vertices=False, import_select_created_objects=False)
    bpy.context.view_layer.update()
    meshes = [o for o in scene.objects if o.type == 'MESH']
    detail = [o for o in meshes if o.name.startswith('Stern_Hour_')]
    assert len(meshes) == 45 + len(detail) and len(detail) == 5
    assert all(o.parent.name == 'Stern_BorrowedHour' for o in detail)
    # Check that each small inlay is embedded in another layer, not hovering in
    # space. Merge the shared positions, then connect intersecting solids by BVH.
    coords, faces = [], []
    for obj in detail:
        start = len(coords)
        coords.extend(tuple(obj.matrix_world @ v.co) for v in obj.data.vertices)
        faces.extend([start+i for i in f.vertices] for f in obj.data.polygons)
    points, inverse = np.unique(coords, axis=0, return_inverse=True)
    tris = inverse.reshape(-1)[faces]
    bvh = BVHTree.FromPolygons(points.tolist(), tris.tolist(), all_triangles=True)
    parent = list(range(len(points)))

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for i, j, k in tris:
        parent[root(j)] = root(i)
        parent[root(k)] = root(i)
    for a, b in bvh.overlap(bvh):
        parent[root(tris[a, 0])] = root(tris[b, 0])
    groups = {}
    for i, p in enumerate(points):
        groups.setdefault(root(i), []).append(p)
    groups = sorted(groups.values(), key=len, reverse=True)
    print('Physical groups:', len(groups), 'detached:', [np.mean(g, 0).round(4).tolist() for g in groups[1:]], flush=True)
    assert len(groups) == 1, 'unsupported elements'
    contacts = []
    stern_points, stern_faces = [], []
    for obj in meshes:
        if obj in detail:
            continue
        # Transform all original batches to world space, including the recessed banks.
        world = [obj.matrix_world @ v.co for v in obj.data.vertices]
        polygons = [list(f.vertices) for f in obj.data.polygons]
        tree = BVHTree.FromPolygons(world, polygons, all_triangles=True)
        if tree.overlap(bvh):
            contacts.append(obj.name)
        if obj.name.startswith('Stern_'):
            offset = len(stern_points)
            stern_faces.extend([[offset+i for i in f] for f in polygons])
            stern_points.extend(world)
    print('Hull contacts:', contacts, flush=True)
    assert set(contacts) == {'Stern_brass'}

    # A projected point is in the original silhouette if a ray through it,
    # in either direction, crosses the unaltered Stern mesh. Include profile,
    # plan, straight aft and grazing quarter views, not just the beauty camera.
    hull = BVHTree.FromPolygons(stern_points, stern_faces, all_triangles=True)
    samples = [Vector(p) for p in points]
    views = [Vector((0, 0, 1))]
    for yaw in np.arange(-90, 90, 15):
        for pitch in (-60, -25, 0, 25, 60):
            a, b = np.radians([yaw, pitch])
            views.append(Vector((np.sin(a)*np.cos(b), np.cos(a)*np.cos(b), np.sin(b))))
    misses = 0
    for axis in views:
        misses += sum(hull.ray_cast(p, -axis)[0] is None and hull.ray_cast(p, axis)[0] is None
                      for p in samples)
    print('Silhouette:', len(samples), 'points x', len(views), 'axes;', misses, 'outside', flush=True)
    assert misses == 0

    scene.world = bpy.data.worlds.new('Blue hour')
    sky = scene.world.node_tree.nodes['Background']
    sky.inputs['Color'].default_value = (.27, .35, .58, 1.)
    sky.inputs['Strength'].default_value = .71

    def key(name, pos, width, height, tint, watts):
        light = bpy.data.lights.new(name, 'AREA')
        light.shape = 'RECTANGLE'
        light.size, light.size_y = width, height
        light.color, light.energy = tint, watts
        obj = bpy.data.objects.new(name, light)
        scene.collection.objects.link(obj)
        obj.location = pos
        obj.rotation_euler = (Vector((0, 20.8, 5.85))-obj.location).to_track_quat('-Z', 'Y').to_euler()

    key('Warm clerestory', (10, 33, 19), 10, 7, (1, .80, .61), 5950)
    key('Port reflection', (-12, 26, 11), 5, 12, (.50, .73, 1), 3650)
    key('Softbox', (-8, 38, 3), 9, 6, (.94, .84, 1), 1550)
    key('Keel return', (6, 17, -14), 20, 6, (.27, .46, 1), 5200)
    key('Sun', (16, -4, 29), 20, 20, (1, .83, .64), 23800)
    key('Rim', (-20, 1, 17), 18, 10, (.52, .74, 1), 20200)

    camera = bpy.data.cameras.new('Proof')
    camera.type, camera.clip_end = 'ORTHO', 150
    cam = bpy.data.objects.new('Proof', camera)
    scene.collection.objects.link(cam)
    scene.camera = cam
    for label, direction, focus, scale, width in [
        ('detail', (.17, 1, .052), (0, 20.80, 5.963), 1.975, 940),
        ('fit', (.191, 1, .114), (.18, 20.80, 4.58), 19.70, 1140),
    ]:
        axis = Vector(direction).normalized()
        cam.location = Vector(focus) + axis*65
        cam.rotation_euler = (-axis).to_track_quat('-Z', 'Y').to_euler()
        camera.ortho_scale = scale
        scene.render.resolution_x, scene.render.resolution_y = width, 1070
        scene.render.filepath = str(output/(label+'.png'))
        bpy.ops.render.render(write_still=True)


def board(output, draft):
    from PIL import Image, ImageDraw, ImageFont
    import numpy as np
    from test_fit import load, ASSET

    a, b = (Image.open(output/(k+'.png')).convert('RGBA') for k in ('detail', 'fit'))
    _, parts = load(ASSET)
    n = sum(len(f) for p, normals, f in parts.values())
    w, h = a.width+b.width+96, a.height+184
    result = Image.new('RGB', (w, h), '#0c0f19')
    pen = ImageDraw.Draw(result)
    gold, cream, grey = '#dcb679', '#fcf2df', '#b9c0d5'

    def font(name, size):
        return ImageFont.truetype('C:/Windows/Fonts/'+name+'.ttf', size)

    x, y = 36, 104
    pen.text((x, 28), '24   /   Secondhand Ghost', font=font('georgia', 42), fill=cream)
    pen.text((w-x, 57), 'THE BORROWED HOUR', anchor='rm', font=font('consola', 22), fill=gold)
    for view, left in ((a, x), (b, x+a.width+24)):
        v, u = np.mgrid[-1:1:complex(view.height), -1:1:complex(view.width)]
        halo = np.exp(-1.5*((u+.05)**2+(v+.28)**2))
        blue = np.array([11, 17, 30]) + halo[:, :, None]*[32, 36, 54]
        result.paste(Image.fromarray(blue.astype('uint8')), (left, y))
        result.paste(view, (left, y), view)
        pen.rectangle((left-1, y-1, left+view.width, y+view.height), outline='#4d4451')
    pen.text((x, h-44), 'STERN  /  CENTRAL LANCET', font=font('consola', 19), fill=gold, anchor='lm')
    pen.text((w-x, h-44), f'GHOST-v3   +   {n:,} TRI   /   {len(parts)} PBR   /   CPU',
             font=font('consola', 18), fill=grey, anchor='rm')
    result.save(HERE/('draft.png' if draft else 'composite.png'))


def main():
    import subprocess
    import tempfile
    blender = os.environ.get('BLENDER', 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe')
    draft = '--draft' in sys.argv
    with tempfile.TemporaryDirectory(dir=HERE) as folder:
        run = [blender, '-b', '--factory-startup', '--disable-autoexec', '-t', '4',
               '--python-exit-code', '1', '--python', str(Path(__file__).resolve()), '--', folder]
        if draft:
            run.append('--draft')
        subprocess.run(run, check=True, cwd=HERE, env={**os.environ, 'TMP': folder, 'TEMP': folder,
                       'TMPDIR': folder, 'PYTHONDONTWRITEBYTECODE': '1'})
        board(Path(folder), draft)


if __name__ == '__main__':
    if '--' in sys.argv:
        render(Path(sys.argv[sys.argv.index('--')+1]), '--draft' in sys.argv)
    else:
        main()
