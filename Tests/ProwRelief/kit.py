"""Package only the actual authoring delta; verify on a private stock/developer yard."""
import difflib, json, subprocess, sys, zipfile
from bench import OUT, HERE, INPUT, NAME, fresh, sha, emit, HOOK, INSERT, YARD, LODS, invoke
from survey import BASE

MODULE='Art/Shipyard/prow_relief.py'
PATCH='Ghost-24.patch'


def assemble(verified):
    original=(INPUT/NAME).read_bytes();art=(verified/MODULE).read_bytes()
    assert original==(BASE/NAME).read_bytes() and not (BASE/MODULE).exists()
    assert art==(HERE/'prow_relief.py').read_bytes() and art.endswith(b'\n')
    snippet=(verified/'carving.diff').read_bytes()
    assert (verified/NAME).read_bytes()==original.replace(HOOK.encode(),(HOOK+'\n'+INSERT).encode())
    new=b''.join([b'diff --git a/'+MODULE.encode()+b' b/'+MODULE.encode()+b'\nnew file mode 100644\n',
                  ''.join(difflib.unified_diff([],art.decode().splitlines(True),fromfile='/dev/null',tofile='b/'+MODULE)).encode()])
    patch=('diff --git a/'+NAME+' b/'+NAME+'\n').encode()+snippet+new
    emit(HERE/PATCH,patch)
    return patch


def verify(verified,patch,folder):
    # Forward and reverse dry-run: neither command writes the index or source.
    for dst,args in [(INPUT,[]),(verified,['--reverse'])]:
        subprocess.run(['git','apply','--no-index','--check','--whitespace=error',*args,'-'],input=patch,cwd=dst,check=True)
    # Parse both inserted hunks out of the actual artifact into a NEW output,
    # never changing even a private copy of the original yard in place.
    lines=patch.split(b'diff --git ')[1:];assert len(lines)==2
    def additions(diff):return b''.join(line[1:] for line in diff.splitlines(keepends=True) if line.startswith(b'+') and not line.startswith(b'+++'))
    delta,art=map(additions,lines)
    base=(INPUT/NAME).read_bytes();slot=(HOOK+'\n').encode();assert base.count(slot)==1
    changed=base.replace(slot,slot+delta)
    assert changed==(verified/NAME).read_bytes() and art==(verified/MODULE).read_bytes()
    folder.mkdir()
    emit(folder/MODULE,art)
    for prefix,items in [('Art/Shipyard/',YARD),('Tools/ShipLOD/',LODS)]:
        for stem in items:
            key=prefix+stem+'.py';emit(folder/key,changed if key==NAME else (INPUT/key).read_bytes())
    for key in ('Art/Shipyard/build.py','Tools/ShipLOD/build.py'):invoke(folder,sys.executable,'-B',key,'24')
    record={'patch_sha256':sha(patch),'source_sha256':sha(art),'original_carving_sha256':sha(base),'patched_carving_sha256':sha(changed),'git_check_forward':True,'git_check_reverse':True,'installed':{}}
    for path,expected in json.loads((verified/'build.json').read_bytes()).items():
        built=(folder/path).read_bytes()
        assert built==(verified/path).read_bytes() and sha(built)==expected['sha256']
        record['installed'][path]=sha(built)
    emit(folder/'install.json',json.dumps(record,indent=2).encode());print(record)


def zip_kit():
    data={k:(HERE/k).read_bytes() for k in (PATCH,'INSTALL.md')}
    package=OUT/'Ghost-24-source.zip'
    with zipfile.ZipFile(package,'x',zipfile.ZIP_DEFLATED) as z:
        for k,payload in data.items():z.writestr(k,payload)
    with zipfile.ZipFile(package) as z:
        assert z.testzip() is None and {f:z.read(f) for f in z.namelist()}==data
    print(package,package.stat().st_size,sha(package.read_bytes()))
if __name__=='__main__':
    if sys.argv[1]=='--package':zip_kit()
    else:
        checked=fresh('tryD');file=HERE/PATCH;patch=file.read_bytes() if file.exists() else assemble(checked)
        verify(checked,patch,fresh(sys.argv[1]))
