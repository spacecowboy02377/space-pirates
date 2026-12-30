"""Blender 5 command: blender -b --factory-startup --python-exit-code 1 -P proof.py -- Lineup Port Market.
All subjects are imported from the actual delivery GLBs. Studio floor, lighting and camera only are staged.
"""
import sys
from pathlib import Path
from math import radians
import bpy
from mathutils import Vector

ROOT=Path(__file__).resolve().parent
OUT=ROOT/'Renders'; OUT.mkdir(exist_ok=True)

def vec(p): return Vector((p[0],-p[2],p[1]))
def aim(o,at): o.rotation_euler=(vec(at)-o.location).to_track_quat('-Z','Y').to_euler()
def area(p,at,power,size,color):
    bpy.ops.object.light_add(type='AREA',location=vec(p))
    obj=bpy.context.object; obj.data.energy=power; obj.data.color=color; obj.data.shape='DISK'; obj.data.size=size; aim(obj,at)

def camera(p,target,lens=50,span=0):
    bpy.ops.object.camera_add(location=vec(p)); o=bpy.context.object
    aim(o,target); o.data.lens=lens; o.data.clip_start=.01; o.data.clip_end=1400
    if span: o.data.type='ORTHO'; o.data.ortho_scale=span
    bpy.context.scene.camera=o

def model(key,x=0,z=0,yaw=0):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.gltf(filepath=str(ROOT/'Web'/f'{key}.glb'))
    meshes=[o for o in bpy.context.selected_objects if o.type=='MESH']; assert len(meshes)==1
    o=meshes[0]; assert len(o.data.polygons)>1000 and len(o.data.uv_layers)
    print(key,len(o.data.polygons),'faces',len(o.data.materials),'materials',tuple(round(v,3) for v in o.dimensions))
    o.location=vec((x,0,z)); o.rotation_mode='XYZ'; o.rotation_euler.z=radians(yaw)

def setup(key):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=20; sc.cycles.use_denoising=True
    sc.cycles.max_bounces=4; sc.cycles.diffuse_bounces=2; sc.cycles.glossy_bounces=2
    prefs=bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type='OPTIX'; prefs.refresh_devices()
    if any(d.type=='OPTIX' for d in prefs.devices):
        for d in prefs.devices: d.use=(d.type=='OPTIX')
        sc.cycles.device='GPU'
    sc.world=bpy.data.worlds.new('Workbench'); sc.world.use_nodes=True
    w=sc.world.node_tree; bg=w.nodes.get('Background'); bg.inputs['Color'].default_value=(.31,.39,.64,1); bg.inputs['Strength'].default_value=.48
    ray=w.nodes.new('ShaderNodeLightPath'); mix=w.nodes.new('ShaderNodeMixShader'); sky=w.nodes.new('ShaderNodeBackground')
    sky.inputs['Color'].default_value=(.004,.01,.033,1)
    w.links.new(ray.outputs['Is Camera Ray'],mix.inputs[0]); w.links.new(bg.outputs[0],mix.inputs[1]); w.links.new(sky.outputs[0],mix.inputs[2]); w.links.new(mix.outputs[0],w.nodes.get('World Output').inputs[0])
    sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'
    sc.render.resolution_x=1920; sc.render.resolution_y=1080; sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG'; sc.render.filepath=str(OUT/(key+'.png'))
    return sc

def actors(key,sc):
    bpy.ops.mesh.primitive_plane_add(size=170,location=(0,0,-.001)); ground=bpy.context.object
    m=bpy.data.materials.new('Photography sweep');m.use_nodes=True
    bsdf=m.node_tree.nodes.get('Principled BSDF'); bsdf.inputs['Base Color'].default_value=(.016,.027,.057,1); bsdf.inputs['Roughness'].default_value=.39; bsdf.inputs['Metallic'].default_value=.38; ground.data.materials.append(m)
    if key=='Lineup':
        model('Officer',-1.43,0,-19); model('Captain',-.04,.11,-8); model('Crew',1.36,.0,-21)
        sc.render.resolution_y=958
        camera((0,1.81,8.6),(.024,.92,0),span=4.56)
    elif key=='Stern':
        model('Officer',-1.43,0,157); model('Captain',-.04,.11,172); model('Crew',1.36,.0,150)
        sc.render.resolution_y=958
        camera((0,1.81,8.6),(-.18,.92,0),span=4.56)
    else:
        model(key); sc.render.resolution_x=1350; sc.render.resolution_y=1600
        camera((1.52,2.22,3.93),(.152,.94,0),60)
    area((-2,3.6,3.9),(0,1,0),420,3.2,(1,.81,.65)); area((2.8,2.1,1.6),(0,.99,0),180,2.7,(.41,.75,1))
    area((-2.2,2.6,-1.6),(0,1,0),460,2.1,(.12,.62,1)); area((2.5,2.7,-1.9),(.3,1,0),440,1.7,(1,.12,.35))
    area((0,5,0),(0,1,0),145,2.2,(1,.87,.76))

def anchorage(key,sc):
    model('Port')
    sc.render.resolution_y=1420
    if key=='Port': camera((47,61,153),(0,2.66,0),48)
    elif key=='Approach': camera((0,9.1,157),(0,3.21,0),48)
    elif key=='Keel': camera((-95,-68,121),(0,1,0),48)
    else: camera((29,154,40),(0,0,0),38)
    area((-67,85,47),(0,3,0),328000,50,(1,.78,.48))
    area((52,65,-58),(0,0,0),401000,47,(.24,.56,1))
    area((22,38,94),(0,0,0),105000,47,(.59,.75,1))
    area((61,-8,8),(0,0,0),91000,29,(1,.16,.31))
    area((-26,-50,25),(0,0,0),80500,31,(.12,.67,1))

def market(key,sc):
    model('Market'); sc.cycles.samples=32
    if key=='Market': camera((0,2.18,-8.63),(0,2.02,5.87),21.8)
    elif key=='Atrium': camera((5.82,6.06,-8.16),(-.82,1.24,3.31),19)
    elif key=='Lock': camera((.43,2.27,4.64),(0,1.99,-9.6),23)
    else:
        x={'Shipwright':-7,'Outfitters':0,'Brokerage':7}[key]
        camera((x+.657,1.965,-.37),(x,2.641,5.99),21.9); sc.render.resolution_y=1460
    area((0,8,-1),(0,0,1),800,10,(.63,.74,1))
    area((-8,4.83,-3.89),(-4,1,1),680,6,(.16,.48,1)); area((7,5,-4),(3,0,2),520,6,(1,.28,.12))
    for x,c in [(-7,(.06,.79,1)),(0,(1,.049,.29)),(7,(1,.46,.058))]:
        area((x,3.58,2.2),(x,1.45,5.95),155,3.9,(.94,.82,.71))
        area((x,2.89,5.24),(x,1.23,6.12),42,1.25,c)
        area((x,2.48,5.01),(x,0,3.32),117,2.19,c)
        area((x,6.22,4.36),(x,2.8,5.37),144,2.46,c)

def render(key):
    sc=setup(key)
    if key in ('Captain','Officer','Crew','Lineup','Stern'): actors(key,sc)
    elif key in ('Port','Approach','Keel','Top'): anchorage(key,sc)
    elif key in ('Market','Atrium','Lock','Shipwright','Outfitters','Brokerage'): market(key,sc)
    else: raise ValueError(key)
    bpy.ops.render.render(write_still=True)

for shot in sys.argv[sys.argv.index('--')+1:]: render(shot)
