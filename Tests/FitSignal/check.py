"""Compare the exact patch on cold private NativeLayout runs, or check an integrated HUD as-is."""
import argparse
import difflib
import re
from pathlib import Path
import shutil
import tempfile

from record import HERE, HUD, OUT, VERSIONS, digest, need, record, run, save, snapshot


def apply(src, out):
    patch = (HERE/'CanvasHud.patch').read_bytes()
    rel = HUD.as_posix()
    need(patch.startswith(f'--- a/{rel}\n+++ b/{rel}\n'.encode()) and patch.count(b'\n--- ')==0, 'unexpected patch target')
    with tempfile.TemporaryDirectory(prefix='apply-',dir=out) as t:
        tmp=Path(t)
        target=tmp/HUD
        target.parent.mkdir(parents=True)
        target.write_bytes(src[HUD])
        (tmp/'changes.diff').write_bytes(patch)
        run(tmp,[shutil.which('patch'),'--batch','--forward','--fuzz=0','--no-backup-if-mismatch','-p1','-i','changes.diff'])
        new=target.read_bytes()
    # Older releases predate Hands in Title. Permit only hunk start offsets,
    # never changed edits, lengths, contexts or line endings.
    actual=b''.join(difflib.diff_bytes(difflib.unified_diff,src[HUD].splitlines(True),new.splitlines(True),('a/'+rel).encode(),('b/'+rel).encode(),n=2))
    def sites(d):return re.sub(rb'(?m)^@@ -\d+,(\d+) \+\d+,(\d+) @@$', rb'@@ -_,\1 +_,\2 @@', d)
    need(sites(actual)==sites(patch), 'actual diff is not the submitted patch')
    return {**src,HUD:new}


def pair(version,out,integrated,only):
    dest=out/version
    dest.mkdir(parents=True,exist_ok=False)
    files=snapshot(version)
    trials={'integrated':files} if integrated else {'before':files,'after':apply(files,dest)}
    for side, data in trials.items():
        modes=[('',None),('-matrix',None)]
        if version=='current':modes.extend([('-segoe','Segoe UI'),('-arial','Arial')])
        for suffix, body in modes:
            matrix=bool(suffix)
            if only=='layout' and matrix or only=='matrix' and not matrix:continue
            name=side+suffix
            print(version,name,flush=True)
            fit=record(data,dest/name,version,matrix,body)
            if side=='before':
                risks=fit['wrapRisks']
                need(risks and all(len(r['views'])==10 for r in risks),'negative control did not reproduce across all sizes')
                if not matrix:
                    need([(r['advance'],r['width'],r['lineHeight'],r['height'],r['occurrences']) for r in risks]==
                         [(304,280,18,24,123),(311,293,17,28,135)], 'unexpected baseline risks')
            else:
                need(not fit['wrapRisks'], 'still risks: '+name)
    need(files==snapshot(version),'version changed during replay: '+version)
    save(dest/'inputs.json',{'version':version,'integrated':integrated,'hud':digest(files[HUD]),'trial':digest(data[HUD]),
                            'patch':None if integrated else digest((HERE/'CanvasHud.patch').read_bytes())})


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('name',help='new alphanumeric evidence label')
    p.add_argument('--version',choices=(*VERSIONS,'all'),default='current')
    p.add_argument('--as-is',action='store_true',help='require a passing shared source without reapplying a patch')
    p.add_argument('--only',choices=('layout','matrix'))
    a=p.parse_args()
    need(a.name.isalnum(),'use an alphanumeric evidence label')
    for version in VERSIONS if a.version=='all' else (a.version,):
        pair(version,OUT/a.name,a.as_is,a.only)
