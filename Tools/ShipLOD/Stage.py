"""Stage the verified distant SCF2 fleet for Unity. Flight packages the GLBs separately."""
import argparse
import hashlib
import json
from pathlib import Path
import struct

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Art/ShipLOD'
DEST = ROOT / 'Unity/Assets/Resources/FleetLOD'


def stage(check=False):
    specs = json.loads((ART / 'metrics.json').read_text(encoding='utf-8'))['hulls']
    # Validate the whole set before touching imported assets; never rebuild the art here.
    payloads = {}
    for code in ('02', '05', '10', '24'):
        source = ART / 'Fleet' / (code + '.bytes')
        raw = source.read_bytes()
        if (raw[:8] != struct.pack('<4si', b'SCF2', int(code)) or
                hashlib.sha256(raw).hexdigest() != specs[code]['far']['scf2_sha256']):
            raise ValueError(f'Unexpected hull or stale ShipLOD proof: {source}')
        payloads[DEST / source.name] = raw

    for path, raw in payloads.items():
        if path.is_file() and path.read_bytes() == raw:
            continue
        if check:
            raise ValueError(f'Missing or outdated resource: {path}')
        path.parent.mkdir(parents=True, exist_ok=True)
        temp = path.with_suffix('.tmp')
        temp.write_bytes(raw)
        temp.replace(path)
        print('Staged', path.relative_to(ROOT))
    print(f'FleetLOD: {len(payloads)} hulls, {sum(map(len, payloads.values())):,} bytes')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='Verify existing resources without writing')
    stage(parser.parse_args().check)
