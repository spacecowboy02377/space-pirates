"""Blender 5.2, background mode. Actual GLB round trip, packed .blend and camera proofs."""
import sys,json
from pathlib import Path
import bpy,numpy as np
from mathutils import Vector
HERE=Path(__file__).resolve().parent
sys.path.insert(0,HERE.as_posix())
from forge import PARTS,NAMES,DEST
from exchange import parse_fleet

OUTPUT=HERE/'Renders'; SRC=HERE/'Source'
for folder in [OUTPUT,SRC]: folder.mkdir(exist_ok=True)

def light(group,name,p,size,col,power,target=(0,0,5),aspect=1.):
    lamp=bpy.data.lights.new(name,'AREA'); lamp.shape='RECTANGLE'; lamp.size=size; lamp.size_y=size*aspect
    lamp.color=col; lamp.energy=power; o=bpy.data.objects.new(name,lamp); group.objects.link(o)
    o.location=p; o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()

def load(d):
    name='%02d'%d
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.preferences.filepaths.temporary_directory=HERE.as_posix()
    bpy.ops.import_scene.gltf(filepath=(HERE/'Web'/(name+'.glb')).as_posix(),import_pack_images=True,merge_vertices=False,import_shading='NORMALS',import_select_created_objects=False)
    s=bpy.context.scene; s.name=NAMES[d]
    objs=[ob for ob in s.objects if ob.type=='MESH']
    assert set(ob.name for ob in s.objects if ob.type=='EMPTY' and ob.parent is None)==set(PARTS)
    _,parts=parse_fleet((DEST/(name+'.bytes')).read_bytes())
    gt={n:(g,len(f)) for g,n,mi,p,normal,uv,t,f in parts}
    assert len(gt)==len(objs)
    for ob in objs:
        assert (ob.parent.name,len(ob.data.polygons))==gt[ob.name],ob.name
        assert ob.data.uv_layers.active and ob.active_material
        assert all(abs(v)<1.e-5 for v in ob.location)
    for im in bpy.data.images:
        if im.type=='IMAGE' and im.has_data and not im.packed_file: im.pack()
    bpy.context.view_layer.update()
    cloud=[]
    for ob in objs:
        pts=np.empty(len(ob.data.vertices)*3,'f'); ob.data.vertices.foreach_get('co',pts)
        mx=np.asarray(ob.matrix_world); cloud.append(pts.reshape(-1,3)@mx[:3,:3].T+mx[:3,3])
    xyz=np.vstack(cloud); print('IMPORT OK',d,len(objs),len(xyz),xyz.min(axis=0),xyz.max(axis=0),flush=True)
    lights=bpy.data.collections.new('Studio - lights and cameras'); s.collection.children.link(lights)
    s.world=bpy.data.worlds.new('Deepwater'); s.world.use_nodes=True
    bg=s.world.node_tree.nodes.get('Background'); bg.inputs['Color'].default_value=(.224,.309,.51,1); bg.inputs['Strength'].default_value=.66
    light(lights,'Softbox / star', (25,-17,43),31,(1,.852,.676),42570,aspect=.58)
    light(lights,'Softbox / stern', (23,33,16),22,(.79,.68,1.),24890,aspect=.6)
    light(lights,'Rim / arctic', (-27,11,21),27,(.42,.76,1.),50500,aspect=.5)
    light(lights,'Bow wash',(-9,-36,12),19,(.98,.679,.451),23300)
    light(lights,'Keel bounce',(9,-7,-24),29,(.3,.52,.99),10410,aspect=.48)
    light(lights,'Gallery key',(-18,32,17),15,(1.,.707,.51),9200,aspect=.73)
    s.render.engine='CYCLES'; s.cycles.use_denoising=True; s.cycles.max_bounces=4; s.cycles.diffuse_bounces=2
    prefs=bpy.context.preferences.addons['cycles'].preferences
    try:
        prefs.compute_device_type='OPTIX'; prefs.refresh_devices()
        for dev in prefs.devices: dev.use=dev.type=='OPTIX'
        s.cycles.device='GPU' if any(x.use for x in prefs.devices) else 'CPU'
    except TypeError: s.cycles.device='CPU'
    s.render.image_settings.file_format='PNG'; s.render.image_settings.color_mode='RGBA'
    s.render.resolution_percentage=100; s.render.film_transparent=True; s.render.image_settings.color_depth='8'
    s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - High Contrast'; s.view_settings.exposure=-1.19
    cams={}
    def camera(key,direction,w,h,pad):
        cam=bpy.data.cameras.new(key); cam.type='ORTHO'; cam.clip_start=.2; cam.clip_end=400.
        o=bpy.data.objects.new(key,cam); lights.objects.link(o); axis=Vector(direction).normalized(); rot=(-axis).to_track_quat('-Z','Y'); o.rotation_euler=rot.to_euler()
        mat=np.asarray(rot.to_matrix()); view=xyz@mat; center=(view.min(axis=0)+view.max(axis=0))*.5; size=np.ptp(view,axis=0)
        o.location=Vector(mat@center)+axis*98
        cam.ortho_scale=float(max(size[0]/w,size[1]/h)*max(w,h)*pad); cams[key]=(o,w,h)
    camera('beauty',(1,-.442 if d in (2,24) else -.19,.21),1920,1320,1.115)
    camera('stern',(.178,1,.116),1024,1296,1.136)
    camera('bow',(.098,-1,.114),1024,1296,1.137)
    camera('deck',(0,.0001,1),1024,1440,1.119)
    camera('profile',(1,0,.01),1600,1100,1.08)
    def setcamera(key,draft=False):
        c,w,h=cams[key]; s.camera=c; s.render.resolution_x=w//2 if draft else w; s.render.resolution_y=h//2 if draft else h
        s.cycles.samples=5 if draft else 23 if key=='beauty' else 12
        s.render.filepath=(OUTPUT/(name+'_'+('draft' if draft else key)+'.png')).as_posix()
    setcamera('beauty')
    for screen in bpy.data.screens:
        for a in screen.areas:
            if a.type=='VIEW_3D':
                a.spaces.active.overlay.show_overlays=False; a.spaces.active.region_3d.view_perspective='CAMERA'; a.spaces.active.shading.color_type='TEXTURE'
    bpy.ops.wm.save_as_mainfile(filepath=(SRC/(name+'.blend')).as_posix(),compress=True,check_existing=False)
    return setcamera

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    designs=[int(x) for x in args if x.isdigit()] or list(NAMES)
    cameras=[x for x in args if not x.isdigit()] or ['beauty','stern','bow','deck','profile']
    for d in designs:
        setcamera=load(d)
        for key in cameras:
            setcamera('beauty' if key=='draft' else key,key=='draft'); bpy.ops.render.render(write_still=True)
