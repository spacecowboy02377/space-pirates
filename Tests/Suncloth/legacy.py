"""Replay current near/far probes against the immutable 04.4 kit. Never modify a release."""
import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'FarTears'))
import capture as c


def main(label):
    if not __debug__ or not re.fullmatch(r'[A-Za-z0-9_-]+', label):
        raise ValueError('Provide a fresh simple evidence name; assertions must be enabled')
    root = c.ROOT
    release = root/'Evidence/Release044'
    kit = release/'Source/Build 04.4'
    hull = release/'Staging/Flight/Builds/Playtest/Flight/hull'
    out = c.EVIDENCE/label
    # freeze() reads relative to the alternative root. The evidence destination stays absolute.
    c.ROOT = kit
    c.RES = kit/'Unity/Assets/Resources'
    try:
        c.freeze(out)
    finally:
        c.ROOT = root
    c.capture(out, (hull, hull/'lod'))
    test = json.loads((out/'hits.json').read_bytes())
    print('04.4 unmodified:', len(test['tape']), c.digest(out/'hits.json'), flush=True)

    # Diagnostic copy only: give diagonals their historical extra reach again.
    negative = c.EVIDENCE/(label+'Square')
    c.ROOT = kit
    try:
        c.freeze(negative)
    finally:
        c.ROOT = root
    file = negative/'source'/c.SCRIPTS/'Simulation/Guns.cs'
    text = file.read_text(encoding='utf-8-sig')
    change = 'if(square>1){float magnitude=Sqrt(square);ax/=magnitude;ay/=magnitude;}'
    assert text.count(change)==1
    file.write_text(text.replace(change, 'ax=Clamp(ax,-1,1);ay=Clamp(ay,-1,1);'), encoding='utf-8')
    c.managed(negative)
    past = json.loads((c.BASELINE/'hits.json').read_bytes())
    patched = json.loads((negative/'hits.json').read_bytes())
    for r in patched['tape']:
        assert r['order'].pop('at') is None
    assert patched == past, 'Square input does not explain archived hits'
    print('Square-trim control and null Order.at fully account for the old tape.', flush=True)


if __name__ == '__main__':
    main(sys.argv[1])
