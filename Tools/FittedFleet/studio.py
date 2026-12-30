"""Offline Blender 5.2. Use --assemble explicitly to regenerate the derivative studios."""
import argparse
import json
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Art/FittedFleet'
STUDIOS = OUT / 'Studio'
PROOFS = ROOT / 'Evidence/FittedFleet'
# All positions and camera vectors in interchange space (+Y up, +Z bow).
DETAILS = json.loads(Path(__file__).with_name('views.json').read_bytes())
FITTINGS = {name for ship in DETAILS.values() for name in ship}
BASE = {'beauty': (2880,1980), 'stern': (1536,1944), 'bow': (1536,1944), 'deck': (1536,2160),
        'profile': (2400,1650), 'split': (2560,1760)}


def vector(raw):
    x,y,z = raw
    return Vector((x,-z,y))


def set_view(scene, label, draft=False):
    ob = scene.objects[label]
    scene.camera = ob
    scene.render.resolution_x = ob['Output width']
    scene.render.resolution_y = ob['Output height']
    scene.render.resolution_percentage = 30 if draft else 100
    scene.cycles.samples = 4 if draft else 32 if label in FITTINGS else 24
    scene.frame_set(210 if label == 'split' else 0)


def new_view(scene, label, direction, focus, scale, size):
    camera = bpy.data.cameras.new(label)
    camera.type = 'ORTHO'
    camera.clip_start, camera.clip_end = .12, 420.
    obj = bpy.data.objects.new(label, camera)
    scene.camera.users_collection[0].objects.link(obj)
    axis = vector(direction).normalized()
    rot = (-axis).to_track_quat('-Z','Y')
    obj.rotation_euler = rot.to_euler()
    if focus is None:
        scene.frame_set(210)
        xyz = []
        for mesh in scene.objects:
            if mesh.type != 'MESH':
                continue
            pts = np.empty(len(mesh.data.vertices) * 3, 'f')
            mesh.data.vertices.foreach_get('co', pts)
            world = np.asarray(mesh.matrix_world)
            xyz.append(pts.reshape(-1, 3) @ world[:3,:3].T + world[:3,3])
        matrix = np.asarray(rot.to_matrix())
        view = np.vstack(xyz) @ matrix
        target = Vector(matrix @ (.5 * (view.min(axis=0) + view.max(axis=0))))
        scale = 1.115 * max(size) * max(np.ptp(view, axis=0)[:2] / size)
    else:
        target = vector(focus)
    obj.location = target + axis * 140
    camera.ortho_scale = scale
    obj['Output width'], obj['Output height'] = size
    return obj


def lighting(scene):
    # Keep the original area lights. The dome contributes to reflections even under a transparent film.
    world = scene.world.node_tree
    tex = world.nodes.new('ShaderNodeTexEnvironment')
    tex.label = 'Orbit + studio cards  /  scene linear'
    tex.image = bpy.data.images.load(str(OUT / 'Light/Rig.hdr'))
    tex.image.name = 'Drydock • orbit and strip boxes'
    tex.image.pack()
    tex.image.filepath_raw = '//Light/Rig.hdr'
    tex.image.packed_files[0].filepath = tex.image.filepath_raw
    bg = next(n for n in world.nodes if n.type == 'BACKGROUND')
    tex.location = (bg.location.x-390, bg.location.y)
    world.links.new(tex.outputs['Color'], bg.inputs['Color'])
    bg.inputs['Strength'].default_value = .9
    scene.cycles.device = 'CPU'
    scene.cycles.use_denoising = True
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = .02
    scene.render.use_persistent_data = False
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.exposure = -.9


def assemble(code):
    original = ROOT / 'Art/Shipyard/Source' / (code+'.blend')
    bpy.ops.wm.open_mainfile(filepath=str(original), load_ui=False, use_scripts=False)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    # The original is never saved. Retain its lights, world, AgX settings and cameras only.
    for obj in list(scene.objects):
        if obj.type not in {'CAMERA', 'LIGHT'}:
            bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.orphans_purge(do_recursive=True)
    scene.frame_start, scene.frame_end = 0, 330
    scene.render.fps, scene.render.fps_base = 30, 1
    scene.frame_set(0)
    bpy.ops.import_scene.gltf(filepath=str(OUT/'Near'/(code+'.glb')), import_pack_images=True,
                              merge_vertices=False, import_shading='NORMALS', import_select_created_objects=False)
    scene.name = scene.name + '  /  Fitted'
    for image in bpy.data.images:
        if image.type == 'IMAGE':
            if not image.packed_file:
                image.pack()
            image.filepath_raw = f'//Textures/{code}/' + image.name.removesuffix('.png') + '.png'
            image.packed_files[0].filepath = image.filepath_raw
    for arm in scene.objects:
        if arm.type == 'EMPTY' and arm.parent is None:
            arm.empty_display_size = .54
            arm['Section'] = arm.name
            arm['Action'] = 'Local breakup • frame 0 intact / 330 end'
    lighting(scene)
    for name, dims in BASE.items():
        if name != 'split':
            scene.objects[name]['Output width'], scene.objects[name]['Output height'] = dims
    for label, shot in DETAILS[code].items():
        new_view(scene, label, shot['axis'], shot['target'], shot['scale'], shot['size'])
    new_view(scene, 'split', (1., .225, .34), None, None, BASE['split'])
    for name, frame in [('As fitted',0), ('Section release',60), ('Split study',210), ('End',330)]:
        scene.timeline_markers.new(name, frame=frame)
    set_view(scene, 'beauty')
    scene.render.filepath = '//Renders/' + code + '_beauty.png'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                space = area.spaces.active
                space.overlay.show_overlays = False
                space.region_3d.view_perspective = 'CAMERA'
                space.shading.color_type = 'TEXTURE'
    STUDIOS.mkdir(parents=True, exist_ok=True)
    path = STUDIOS / (code+'.blend')
    if path.resolve() == original.resolve():
        raise ValueError('Unsafe output path')
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True, check_existing=False, relative_remap=False)
    print('ASSEMBLED', path, len(bpy.data.images), 'images incl. studio, frame', scene.frame_current, flush=True)


def render(code, draft, views):
    bpy.ops.wm.open_mainfile(filepath=str(STUDIOS / (code+'.blend')), load_ui=False, use_scripts=False)
    scene = bpy.context.scene
    folder = PROOFS / 'Draft' if draft else OUT / 'Renders'
    folder.mkdir(parents=True, exist_ok=True)
    for label in views:
        if label in FITTINGS and label not in DETAILS[code]:
            continue
        set_view(scene, label, draft)
        scene.render.filepath = str(folder / f'{code}_{label}.png')
        bpy.ops.render.render(write_still=True)
        print('RENDERED', code, label, scene.frame_current, scene.render.filepath, flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--assemble', action='store_true')
    p.add_argument('--ships', nargs='+', choices=DETAILS, default=list(DETAILS))
    p.add_argument('--draft', action='store_true')
    p.add_argument('--render', nargs='+', choices=[*BASE, *sorted(FITTINGS)])
    args = p.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    if not args.assemble and not args.render:
        p.error('Choose --assemble and/or --render')
    for ship in args.ships:
        if args.assemble:
            assemble(ship)
        if args.render:
            render(ship, args.draft, args.render)
