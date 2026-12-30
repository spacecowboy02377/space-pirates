"""Prove 04.1 is an art-only release directly from the four signed-off ZIPs.

Restore just the six encoded assets in the unminified output; compare actual
minified bundle bytes through an independent rebuild with the 04 art. Verify
every ZIP member first.
"""
import argparse
import base64
import hashlib
import json
from pathlib import Path
import shutil
import sys
import subprocess
import tempfile
import zlib
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
MILESTONES = ROOT/'Builds/Milestones'
sys.path.insert(0, str(ROOT/'Tests/SourceKit'))
from check import inspect

JS = 'Builds/Playtest/Flight/flight.js'
ORIGINAL = '89fb2768ffe4514a4b2ce13cf5aca7aa572be3fb6298fdad3fa7d9a62763ecd8'
CHANGED = {'Unity/Assets/Resources/'+family+'/'+code+suffix
           for family,suffix in (('Heraldry','.bytes'),('HullPortraits','.png'))
           for code in ('02','10','24')}


def diff(src, dst):
    if src.keys()!=dst.keys():
        raise ValueError('Changed inventory: '+str(sorted(src.keys() ^ dst.keys())))
    return {name for name in src if src[name]!=dst[name]}


def literal(name, raw):
    if name.endswith('.bytes'):
        if raw[:4]!=b'HCR1':
            raise ValueError('Bad crest: '+name)
        return base64.b64encode(zlib.compress(raw,9,wbits=-15))
    if not raw.startswith(b'\x89PNG\r\n\x1a\n'):
        raise ValueError('Bad broadside: '+name)
    return b'data:image/png;base64,'+base64.b64encode(raw)


def restore(bundle, prior, current, names):
    for name in sorted(names):
        old = literal(name,prior.read(name))
        new = literal(name,current.read(name))
        if old==new or bundle.count(new)!=1 or old in bundle:
            raise ValueError('Unexpected embedding: '+name)
        bundle = bundle.replace(new,old)
    return bundle


def reviewed(work):
    # After another release the workspace is no longer the 04.1 source of record.
    # Keep the toolchain local but use only the frozen kit's application modules.
    kit = MILESTONES/'Solar-Cutthroats-04-1-developer.zip'
    with kit.open('rb') as stream:
        if hashlib.file_digest(stream,'sha256').hexdigest()!='8c9fb6347506eaa351ff40b9405c1370a7bf3708bfce8cc36d9dc144981da3a2':
            raise ValueError('Wrong 04.1 developer archive')
    records = inspect(kit)
    tree = work/'reviewed'
    with ZipFile(kit) as z:
        for name in records:
            if (name.startswith(('Playtest/src/','Unity/Assets/Resources/HullPortraits/')) or
                    name in {'Playtest/package.json','Tools/Heraldry/catalog.mjs','Art/Anchors/fleet.json'}):
                z.extract(name,tree)
    modules = 'Playtest/node_modules/three'
    shutil.copytree(ROOT/modules,tree/modules)
    return tree


def graph(work,flight,unity,before,prior,live):
    # Get only the old embedded assets from the frozen archives; no old code
    # is run or used as an input to the rebuild.
    with ZipFile(MILESTONES/'Solar-Cutthroats-04-developer.zip') as source, ZipFile(prior) as a:
        source.extract('Playtest/src/crests.js',work)
        for code in ('02','05','10','24'):
            a.extract('Unity/Assets/Resources/HullPortraits/'+code+'.png',work)
    for key,file in (('prior',before),('current',flight)):
        with ZipFile(file) as z:
            for name in ('flight.js','pcm.js'):
                (work/(key+'-'+name)).write_bytes(z.read('Builds/Playtest/Flight/'+name))
    report = json.loads(subprocess.check_output(['node', Path(__file__).with_name('graph.mjs'),work,
                                                 ROOT if live else reviewed(work)],cwd=ROOT))
    with ZipFile(prior) as a, ZipFile(unity) as b:
        current = (work/'current-full-flight.js').read_bytes()
        rollback = restore(current,a,b,CHANGED)
    if rollback!=(work/'prior-full-flight.js').read_bytes():
        raise ValueError('Unminified JS changed outside the six encoded assets')
    if (work/'current-full-pcm.js').read_bytes()!=(work/'prior-full-pcm.js').read_bytes():
        raise ValueError('PCM code changed')
    print('Exact release and rollback builds:',report['modules'],'modules, same graph,',
          len(report['dependencies']),'unchanged external source files')
    print('Art inputs:',', '.join(report['art']))
    print('Third-party files:',', '.join(report['dependencies']))
    report['original_unminified'] = hashlib.sha256(rollback).hexdigest()
    report['current_unminified'] = hashlib.sha256(current).hexdigest()
    return report


def check(flight, unity, before, prior, save=False, live=False):
    old = inspect(before)
    new = inspect(flight)
    if old[JS]!=ORIGINAL or diff(old,new)!={JS}:
        raise ValueError('Wrong baseline or non-art player delta')
    changes = diff(inspect(prior),inspect(unity))
    if changes!=CHANGED:
        raise ValueError('Unexpected Unity changes: '+str(sorted(changes ^ CHANGED)))
    with tempfile.TemporaryDirectory(dir=ROOT/'Evidence/Fairlead') as scratch:
        print('Rebuilding from', 'live workspace' if live else 'frozen 04.1 kit')
        report = graph(Path(scratch),flight,unity,before,prior,live)
    if save:
        report.update(original_sha256=old[JS],current_sha256=new[JS],changes=sorted(changes))
        with (ROOT/'Evidence/Fairlead/graph.json').open('x',encoding='utf-8',newline='\n') as out:
            json.dump(report,out,indent=2,sort_keys=True)
            out.write('\n')
    print('PASS: all payloads checked. Only three crests and three broadside PNGs changed.')
    print('Restored reviewed 04 bundle:',ORIGINAL)
    print('04.1 flight.js:',new[JS])


if __name__=='__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--flight',type=Path,default=MILESTONES/'Flight-04-1.zip')
    cli.add_argument('--unity',type=Path,default=MILESTONES/'Unity-04-1-source.zip')
    cli.add_argument('--save',action='store_true')
    cli.add_argument('--live',action='store_true',help='use the workspace instead of the 04.1 source archive')
    args = cli.parse_args()
    check(args.flight,args.unity,MILESTONES/'Flight-04.zip',MILESTONES/'Unity-04-source.zip',args.save,args.live or args.save)
