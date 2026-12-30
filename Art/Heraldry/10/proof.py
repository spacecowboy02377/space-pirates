"""Re-import both GLBs without transforms; render the four checks on CPU only."""
from pathlib import Path
import os
import sys

HERE = Path(__file__).resolve().parent
SHIP = HERE.parents[1] / 'Shipyard/Web/10.glb'
VIEWS = [
    # View direction (object to viewer), target and horizontal field, in GLB space.
    ('cheek', (1,.10,.27), (2.55,3.33,18.50), 9.24, '01   /   SUNBIRD     ·     PORT CHEEK'),
    ('crown', (-.12,.11,-1), (0,9.70,-20.67), 8.00, '02   /   WINGED TRIDENT     ·     AFT CROWN'),
    ('root', (-1,.39,.83), (-1.72,3.21,20.06), 13.00, '03   /   THREE CUTTER ROOTS     ·     STARBOARD'),
    ('rig', (1,.33,.40), None, None, '04   /   AS FITTED     ·     FULL OUTLINE'),
]


def cycles():
    import bpy
    import numpy as np
    from mathutils import Vector
    out = Path(sys.argv[sys.argv.index('--')+1])
    draft = '--draft' in sys.argv
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.temporary_directory = str(out)
    for path in [SHIP, HERE/'10.glb']:
        bpy.ops.import_scene.gltf(filepath=str(path),import_shading='NORMALS',merge_vertices=False,
                                  import_pack_images=True,import_select_created_objects=False)
    scene = bpy.context.scene
    xyz=[]; counts=[0,0]
    for ob in scene.objects:
        if ob.type!='MESH': continue
        pos = np.empty(len(ob.data.vertices)*3,'f')
        ob.data.vertices.foreach_get('co',pos)
        xyz.append(pos.reshape(-1,3))
        counts[int('_Firewake_' in ob.name)] += len(ob.data.polygons)
    assert counts[0]==157740 and 0 < counts[1] < 5500,counts
    xyz = np.vstack(xyz)
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.render.threads_mode = 'FIXED'; scene.render.threads = 2
    scene.render.use_persistent_data = True
    scene.cycles.samples = 3 if draft else 12
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 1
    scene.cycles.use_denoising = True
    scene.cycles.denoiser = 'OPENIMAGEDENOISE'
    scene.cycles.denoising_use_gpu = False
    scene.world = bpy.data.worlds.new('Cool dome')
    scene.world.use_nodes=True
    sky = scene.world.node_tree.nodes.get('Background')
    sky.inputs['Color'].default_value=(.32,.425,.64,1)
    sky.inputs['Strength'].default_value=.67
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.view_settings.exposure=-.65
    scene.render.film_transparent=True
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGBA'
    print('CPU PROOF:',counts, 'triangles; Cycles',scene.cycles.device,scene.render.threads,'threads',flush=True)

    def glb(v): return Vector((v[0],-v[2],v[1]))
    def light(name,source,target,width,height,color,watts):
        data=bpy.data.lights.new(name,'AREA')
        data.shape='RECTANGLE'; data.size=width; data.size_y=height
        data.energy=watts; data.color=color
        ob = bpy.data.objects.new(name,data); scene.collection.objects.link(ob)
        ob.location=glb(source); ob.rotation_euler=(glb(target)-ob.location).to_track_quat('-Z','Y').to_euler()
    light('Sun', (23,35,24),(1,5,9),26,12,(1,.84,.68),26600)
    light('High rim',(-25,22,3),(0,4,6),25,12,(.42,.72,1),29500)
    light('Larboard',(-17,8,31),(-1,2,20),12,8,(1,.72,.47),6480)
    light('Stern',(-11,21,-36),(0,9,-19),14,7,(1,.81,.64),9390)
    light('Fill',(21,8,-22),(0,6,-10),17,9,(.70,.78,1),11700)
    light('Keel',(3,-16,7),(0,1,6),20,8,(.51,.66,1),3480)
    data = bpy.data.cameras.new('Orthographic review')
    data.type='ORTHO'; data.clip_start=.1; data.clip_end=220
    camera = bpy.data.objects.new('Main',data); scene.collection.objects.link(camera); scene.camera=camera
    w,h = (640,360) if draft else (1120,630)
    scene.render.resolution_x=w;scene.render.resolution_y=h;scene.render.resolution_percentage=100
    for name,direction,target,width,_ in VIEWS:
        eye=glb(direction).normalized()
        rot=(-eye).to_track_quat('-Z','Y')
        camera.rotation_euler=rot.to_euler()
        if target is None:
            basis=np.asarray(rot.to_matrix())
            q=xyz@basis
            focus=Vector(basis@((q.min(0)+q.max(0))*.5))
            size=np.ptp(q,axis=0)
            width=1.085*max(size[0],size[1]*w/h)
        else:
            focus=glb(target)
        camera.location=focus+eye*85
        data.ortho_scale=float(width)
        scene.render.filepath=str(out/(name+'.png'))
        bpy.ops.render.render(write_still=True)


def plate(folder, draft, renderer='CYCLES CPU'):
    import numpy as np
    from PIL import Image, ImageDraw, ImageFont
    import fit
    _,kit=fit.load(fit.KIT)
    triangles=sum(len(t[2]) for t in kit.values())
    w,h = (640,360) if draft else (1120,630)
    pad, bar, label = (12,66,28) if draft else (20,106,46)
    bg=(10,17,25); brass=(243,183,110); fog=(208,221,225)
    canvas=Image.new('RGB',(2*w+3*pad, bar+2*(h+label)+2*pad),bg)
    ink=ImageDraw.Draw(canvas)
    def font(name,size):
        return ImageFont.truetype('C:/Windows/Fonts/'+name+'.ttf',int(size*(.62 if draft else 1)))
    title=font('georgia',50); mono=font('consola',22)
    ink.text((pad,bar//2),'10    /    Shearwater',fill=(255,235,197),font=title,anchor='lm')
    ink.text((canvas.width-pad,bar//2),f'FIREWAKE     /     {triangles:,} TRI     /     5 FINISHES     /     {renderer}',font=mono,fill=brass,anchor='rm')
    v,u=np.mgrid[-1:1:complex(h),-1:1:complex(w)]
    glow=np.clip(1-.6*u*u-.43*v*v,0,1)
    sky=Image.fromarray((np.array([12,23,36])[None,None,:]+glow[:,:,None]*[16,26,33]).astype('uint8'))
    for i,(name,_,_,_,text) in enumerate(VIEWS):
        x=pad+(w+pad)*(i%2); y=bar+(h+label+pad)*(i//2)
        view=Image.open(folder/(name+'.png')).convert('RGBA')
        assert view.size==(w,h) and view.getbbox()
        canvas.paste(sky,(x,y)); canvas.paste(view,(x,y),view)
        ink.text((x,y+h+label//2),text,fill=fog,font=mono,anchor='lm')
        ink.line([(x,y),(x+w-1,y)],fill=(75,94,102),width=1)
    canvas.save(HERE/('draft.png' if draft else 'proof.png'))
    print('Proof:',canvas.size)


def render(draft=False):
    import shutil
    import subprocess
    from tempfile import TemporaryDirectory
    exe = os.environ.get('BLENDER') or shutil.which('blender') or 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
    with TemporaryDirectory(dir=HERE) as work:
        cmd = [exe,'--background','--factory-startup','--disable-autoexec','--offline-mode','-t','2',
               '--python-exit-code','1','-P',str(Path(__file__).resolve()),'--',work]
        if draft: cmd.append('--draft')
        env=dict(os.environ,TMP=work,TEMP=work,TMPDIR=work,OPENBLAS_NUM_THREADS='1',OMP_NUM_THREADS='2',
                 CUDA_VISIBLE_DEVICES='-1',PYTHONDONTWRITEBYTECODE='1')
        result=subprocess.run(cmd,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        text=result.stdout.decode('utf-8',errors='replace')
        if result.returncode:
            raise RuntimeError(text[-4000:])
        print('\n'.join(line for line in text.splitlines() if 'CPU PROOF:' in line or 'Saved:' in line))
        plate(Path(work),draft)


if __name__=='__main__':
    if 'bpy' in sys.modules:
        cycles()
    else:
        render('--draft' in sys.argv)
