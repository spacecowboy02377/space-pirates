"""Rebuild with `python -B build.py`; verify alone with `python -B build.py --check`."""
import argparse
import json
import platform
import numpy as np
from PIL import Image, __version__ as pillow_version
import checks
from common import HERE, OUT, KEYS, digest


def verify():
    from planets import original
    if not __debug__:
        raise RuntimeError('Run without -O; assertions are required for texture QA.')
    png = ['Earth', 'Night', 'Clouds', 'Moon'] + [k+suffix for k in KEYS for suffix in ('', '_N', '_M')]
    paths = [OUT/(k+'.png') for k in png] + [OUT/'Sky.hdr']
    assert len(paths) == len(set(paths)) == 23 and all(p.is_file() for p in paths)
    assert set(p.name for p in paths) == {p.name for p in OUT.iterdir() if p.suffix.lower() in ('.png','.hdr')}
    results = {'planets':checks.planets(), 'sky':checks.sky(), 'surfaces':checks.surfaces()}
    sources = json.loads((HERE/'inputs.json').read_text(encoding='utf8'))
    for src in sources.values():
        origin = HERE/'sources'/src['file']
        assert digest(origin) == src['sha256'], origin
        with original(origin) as image:
            assert list(image.size) == src['size'], (origin, image.size)
    with Image.open(HERE/'Proof.png') as img:
        assert img.size == (2480,3480) and img.mode == 'RGB'
        img.verify()
    results['files'] = {p.name: {'bytes': p.stat().st_size, 'sha256':digest(p)} for p in paths}
    results['proof_sha256'] = digest(HERE/'Proof.png')
    results['toolchain'] = {'python': platform.python_version(),'pillow':pillow_version,'numpy':np.__version__}
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check',action='store_true',help='Read-only QA; compare file hashes to the completed build.')
    parser.add_argument('--proof-only',action='store_true',help='Regenerate the sheet and audit already-generated assets.')
    args = parser.parse_args()
    report = HERE/'verified.json'
    if not args.check:
        import proof
        if not args.proof_only:
            import planets, orbit, materials
            for task in (planets,orbit,materials):
                task.build()
        proof.build()
    result = verify()
    if args.check:
        expected = json.loads(report.read_text(encoding='utf8'))
        for k in ('files','proof_sha256'):
            assert result[k] == expected[k], f'Hash mismatch: {k}'
    else:
        report.write_text(json.dumps(result,indent=2,allow_nan=False)+'\n',encoding='utf8')
    print('PASS:',len(result['files']),'assets;',sum(f['bytes'] for f in result['files'].values()),'bytes')
    print('Solar disk:',result['sky'])
    print('Max U/V seam vs interior:',max(max(r) for v in result['surfaces'].values() for r in v['UV_jump_over_interior'].values()))
    print('PASS: source SHA-256, proof, geographic registration, channels, normals, wrap, sky energy.')


if __name__ == '__main__':
    main()
