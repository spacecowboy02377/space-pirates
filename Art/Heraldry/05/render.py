"""python -B render.py [--draft | --compact | --mount-only]

Offline, two-thread CPU Cycles proof. --mount-only stops after BVH checks;
--compact publishes a small proof at the draft sample budget.

The plate contains only unmodified imports of Shipyard/Web/05.glb and 05.glb,
with orthographic cameras; the same illumination is used for all four views.
"""
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
SHIP = HERE.parents[1] / 'Shipyard/Web/05.glb'
LOCAL = HERE / '05.glb'
VIEWS = [
    # name, pixels, aim in glTF metres, eye vector in glTF, longest span in m
    ('crest', (740,1240), (0,1.70,21.28), (0,-.022,1.), 6.45),
    ('scroll', (816,1240), (0,2.65,22.29), (1,.064,.30), 9.35),
    ('chase', (852,590), (0,2.03,21.42), (-.56,.102,1.), 2.40),
    ('ship', (852,632), (0,10.78,.10), (1.,.168,.46), 50.0),
]


def confirm_mount(hull, trim):
    # Exact triangle/triangle contact on the post-import mesh. A gem may
    # touch a setting rather than the billet, but every shell must be seated.
    from mathutils.bvhtree import BVHTree
    import numpy as np

    def split(meshes):
        tris=[]
        for ob in meshes:
            p = np.empty(len(ob.data.vertices)*3,dtype='f')
            f = np.empty(len(ob.data.polygons)*3,dtype='i')
            ob.data.vertices.foreach_get('co',p)
            ob.data.polygons.foreach_get('vertices',f)
            mx = np.array(ob.matrix_world)
            xyz = p.reshape(-1,3)@mx[:3,:3].T + mx[:3,3]
            tris.append(xyz[f.reshape(-1,3)])
        p,ix = np.unique(np.vstack(tris).reshape(-1,3),axis=0,return_inverse=True)
        return p, ix.reshape(-1,3)

    def tree(p,f):
        return BVHTree.FromPolygons(p.tolist(),f.tolist(),all_triangles=True)

    p,f = split(trim)
    labels = np.arange(len(p))
    while True:
        old=labels.copy()
        np.minimum.at(labels,f.ravel(),np.repeat(labels[f].min(1),3))
        labels=labels[labels]
        if np.array_equal(old,labels):
            break
    solids = [f[labels[f[:,0]]==i] for i in np.unique(labels)]
    parts = [tree(p,solid) for solid in solids]
    for i,(part,solid) in enumerate(zip(parts,solids)):
        overlaps = [(a,b) for a,b in part.overlap(part) if a<b and not set(solid[a]).intersection(solid[b])]
        assert not overlaps, (i, 'folded relief', overlaps[:4])
    hull_iron = tree(*split([hull['Bow_iron']]))
    attached = {i for i,a in enumerate(parts) if hull_iron.overlap(a)}
    direct = len(attached)
    while True:
        extra = {i for i,a in enumerate(parts) if i not in attached and any(a.overlap(parts[j]) for j in attached)}
        if not extra:
            break
        attached |= extra
    assert len(attached)==len(parts), f'Unseated relief: {set(range(len(parts)))-attached}'
    print('MOUNT:',len(parts),'solid components;',direct,'key directly into Bow_iron.',flush=True)
    envelope = tree(p,f)
    contacts=[]
    for name,ob in hull.items():
        host=tree(*split([ob]))
        if envelope.overlap(host):
            contacts.append(name)
            if name!='Bow_iron':
                for i,a in enumerate(parts):
                    hits=[x for x,y in a.overlap(host)]
                    if hits:
                        pts=p[solids[i][hits]].reshape(-1,3)
                        print('contact:',name,i,pts.min(0).round(3),pts.max(0).round(3),flush=True)
    assert set(contacts) <= {'Bow_iron','Bow_inset','Bow_brass'}, contacts
    print('HULL CONTACTS:',contacts,flush=True)


def cycles(out,draft,mount_only):
    import bpy
    from mathutils import Vector
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.temporary_directory = str(out)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.render.threads_mode = 'FIXED'
    scene.render.threads = 2
    scene.cycles.samples = 4 if draft else 15
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 2
    scene.cycles.use_denoising = True
    scene.cycles.denoiser = 'OPENIMAGEDENOISE'
    scene.cycles.denoising_use_gpu = False
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.resolution_percentage = 48 if draft else 100
    scene.render.use_persistent_data = True
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - High Contrast'
    scene.view_settings.exposure = -.60
    for file in (SHIP, LOCAL):
        bpy.ops.import_scene.gltf(filepath=str(file),import_pack_images=True,merge_vertices=False,
                                   import_shading='NORMALS',import_select_created_objects=False)
        if file == SHIP:
            hull = {o.name:o for o in scene.objects if o.type=='MESH'}
    trim = [o for o in scene.objects if o.type=='MESH' and o.name not in hull]
    assert len(hull)==43 and len(trim)==5
    assert all(o.name.startswith('Bow_') and o.parent.name=='SilkKnife_Heraldry' for o in trim)
    bpy.context.view_layer.update()
    confirm_mount(hull,trim)
    if mount_only:
        return
    scene.world = bpy.data.worlds.new('Indigo')
    back = scene.world.node_tree.nodes['Background']
    back.inputs['Color'].default_value = (.32,.39,.56,1.)
    back.inputs['Strength'].default_value = .54

    def xyz(a):
        return Vector((a[0],-a[2],a[1]))

    def softbox(name, pos, rgb, watts, size, span, target=(0,3,19)):
        light = bpy.data.lights.new(name,'AREA')
        light.energy=watts; light.color=rgb; light.shape='RECTANGLE'
        light.size=size; light.size_y=span
        ob=bpy.data.objects.new(name,light)
        scene.collection.objects.link(ob)
        ob.location=xyz(pos)
        ob.rotation_euler=(xyz(target)-ob.location).to_track_quat('-Z','Y').to_euler()

    softbox('Silk key',(-8,11,29),(1,.83,.66),1750,7,12)
    softbox('Upper return',(9,13,23),(1,.84,.68),1580,9,4)
    softbox('Cold edge',(5,5,12),(.42,.76,1),1650,8,3)
    softbox('Blue bounce',(6,-7,28),(.42,.55,1),980,14,8)
    softbox('Blade line',(9,1.3,24.6),(1,.91,.8),1020,3.5,11,(0,1,21))
    softbox('Hone',(-8,1.25,25.2),(.95,.96,1),475,3,9,(0,1,21))
    softbox('Sail key',(23,39,-11),(1,.77,.72),38900,32,18,(0,7,-2))
    softbox('Distant rim',(-27,24,-4),(.49,.78,1),43700,23,18,(0,6,-3))
    softbox('Keel bounce',(17,-14,-3),(.5,.59,1),5250,24,9,(0,2,2))
    cam = bpy.data.cameras.new('Ortho')
    cam.type='ORTHO'
    cam.clip_end=400
    ob=bpy.data.objects.new('Ortho',cam)
    scene.collection.objects.link(ob)
    scene.camera=ob
    for view,(w,h),center,direction,size in VIEWS:
        axis=xyz(direction).normalized()
        cam.ortho_scale = size
        ob.location=xyz(center)+axis*95
        ob.rotation_euler=(-axis).to_track_quat('-Z','Y').to_euler()
        scene.render.resolution_x=w
        scene.render.resolution_y=h
        scene.render.filepath=str(out / (view+'.png'))
        bpy.ops.render.render(write_still=True)


def compose(out,draft):
    from PIL import Image, ImageDraw, ImageFont
    import numpy as np
    base=Image.new('RGB',(2520,1460),'#080e19')
    pen=ImageDraw.Draw(base)
    def label(x,y,line,size,color='#bbccdb',face='consola.ttf',anchor='la'):
        pen.text((x,y),line,font=ImageFont.truetype('C:/Windows/Fonts/'+face,size),fill=color,anchor=anchor)
    label(40,29,'05',66,'#e1af73','GARA.TTF')
    label(156,29,'Silk Knife',66,'#f6ebd8','GARA.TTF')
    label(482,58,'THE SWALLOW  /  GILT KRIS',24,'#90c7d4')
    label(2480,57,'SOLAR CUTTHROATS     /     PROW RELIEF     +     WEB 05',23,'#b0bbc6',anchor='ra')
    pen.line((40,118,2480,118),fill='#364357',width=2)
    for (view,(w,h),*_),(x,y,caption) in zip(VIEWS,[
        (40,141,'A    /    BOW'),(796,141,'B    /    OUTER SCROLL'),
        (1628,141,'C    /    SWALLOW GUARD'),(1628,749,'D    /    FIT')]):
        fg=Image.open(out/(view+'.png')).convert('RGBA')
        if view=='ship':
            box=fg.getbbox()
            print('Hull frame:',fg.size,box)
            assert box[0]>0 and box[1]>0 and box[2]<fg.width and box[3]<fg.height
        if draft:
            fg=fg.resize((w,h),Image.Resampling.LANCZOS)
        yy,xx=np.ogrid[:h,:w]
        shade=np.exp(-((xx/w-.45)**2*2.7+(yy/h-.36)**2*2.1))
        rgb=[dark+(lit-dark)*shade for dark,lit in zip((8,15,25),(35,55,76))]
        bg=Image.fromarray(np.dstack(rgb).astype('uint8'))
        bg.paste(fg,(0,0),fg)
        base.paste(bg,(x,y))
        pen.rectangle((x,y,x+len(caption)*11+32,y+40),fill='#0a1321')
        label(x+12,y+10,caption,18,'#b6d6df')
    label(40,1407,'BLACKENED BRONZE     /     ANTIQUE GOLD     /     POLISHED GILT     /     ROSE + CYAN SILK',20,'#abbaCA')
    label(2480,1407,'TRUE SCALE    /    CPU CYCLES    /    UNMODIFIED HULL',20,'#abbaCA',anchor='ra')
    if draft:
        base=base.resize((1512,876),Image.Resampling.LANCZOS)
    base.save(HERE/('draft.png' if '--draft' in sys.argv else 'proof.png'))


if __name__=='__main__':
    if 'bpy' in sys.modules:
        args=sys.argv[sys.argv.index('--')+1:]
        cycles(Path(args[0]),'--draft' in args or '--compact' in args,'--mount-only' in args)
    else:
        blender=os.environ.get('BLENDER','C:/Program Files/Blender Foundation/Blender 5.2/blender.exe')
        with tempfile.TemporaryDirectory(dir=HERE,prefix='.cycles-') as tmp:
            env=dict(os.environ,TEMP=tmp,TMP=tmp,TMPDIR=tmp,OMP_NUM_THREADS='2',
                     OPENBLAS_NUM_THREADS='1',PYTHONDONTWRITEBYTECODE='1')
            args=[blender,'-b','--factory-startup','--offline-mode','--disable-autoexec','-t','2',
                  '--python-exit-code','1','--python',str(Path(__file__).resolve()),'--',tmp,*sys.argv[1:]]
            subprocess.run(args,cwd=HERE,env=env,check=True)
            if '--mount-only' not in sys.argv:
                compose(Path(tmp),'--draft' in sys.argv or '--compact' in sys.argv)
