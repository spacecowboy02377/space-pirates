"""Copy only approved studies. Existing locks are immutable until explicitly reviewed."""
from pathlib import Path
import json, shutil, hashlib, sys
from PIL import Image
root=Path(__file__).resolve().parents[1]; home=Path.home()/'Documents/Space Pirates/Solar Cutthroats'; base=home/'Ion-Refit'; target=root/'Art/Locked'; target.mkdir(parents=True,exist_ok=True)
selection={'02_keelwing':'Keelwing','05_silk_knife':'Silk Knife','10_shearwater':'Shearwater','24_secondhand_ghost':'Secondhand Ghost'}
manifest={}
for slug,name in selection.items():
    code=slug[:2]; ghost=code=='24';rev='Ghost-v3' if ghost else 'Broadside-v2'; dest=target/slug;dest.mkdir(exist_ok=True)
    files={'Concept':home/'gallery'/(slug+'.jpg')}
    if ghost:
        files.update({f.stem[3:]:f for f in (base/rev).glob('24_*.jpg')})
    else:
        files.update({v:(base/rev if v in ('plate','profile') else base/'Flight-Plates')/(slug+'_'+v+'.jpg') for v in ('plate','profile','front','stern','top')})
    manifest[code]={'name':name,'source':rev,'files':{}}
    for label,path in files.items():
        fn=dest/(label+'.jpg'); data=path.read_bytes();h=hashlib.sha256(data).hexdigest()
        if fn.exists() and fn.read_bytes()!=data:sys.exit(f'Conflict {fn}')
        if not fn.exists():shutil.copyfile(path,fn)
        with Image.open(fn) as im:im.verify()
        assert hashlib.sha256(fn.read_bytes()).hexdigest()==h
        manifest[code]['files'][fn.relative_to(target).as_posix()]=h
    thumb=root/'Unity/Assets/Resources/Cards'/(code+'.jpg');thumb.parent.mkdir(parents=True,exist_ok=True)
    Image.open(files['Concept']).resize((850,850),Image.Resampling.LANCZOS).save(thumb,quality=93)
assert len(manifest)==4
(target/'approved.json').write_text(json.dumps(manifest,indent=2))
print({k:(v['source'],len(v['files'])) for k,v in manifest.items()})
