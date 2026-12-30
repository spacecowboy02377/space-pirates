"""Positive and negative controls on temporary copies; never change a release or the originals."""
import argparse
import base64
import json
import re
import shutil
import tempfile
from pathlib import Path

from check import audit

PROJECT = Path(__file__).resolve().parents[2]
EVIDENCE = PROJECT / 'Evidence/GuidePack'
CARDS = ('First-voyage.html', 'Shipyard.html', 'Stations.html', 'Damage-control.html',
         'Fire-control.html', 'Private-match.html', 'Handbook.html', 'Notices.txt', 'Field-guide.md')
SOURCES = ['README.md', 'Docs/Architecture.md', 'Art/Observatory/inputs.json',
           'Art/Observatory/citations.json', *('Docs/' + s for s in CARDS)]


def copy_docs(folder):
    root = folder / 'Captain #4' / '100% ready – Flight' / 'unzipped'
    for name in SOURCES:
        path = root / name
        path.parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(PROJECT / name, path)
    return root


def run(root, browser):
    clean = audit(root)
    assert not clean['errors'], clean['errors']
    rejected = {}
    live = None
    if browser:
        live = audit(root, browser=True)
        assert not live['errors'], live['errors']
        assert len(live['browser']['cards']) == 7
        assert live['browser']['outsideRequests'] == []
        assert live['browser']['cards']['Docs/First-voyage.html']['images'] == 31
        path = root / 'Docs/Private-match.html'
        old = path.read_bytes()
        path.write_bytes(old.replace(b'<section id="host"', b'<section style="display:none" id="host"'))
        # Keep the RIFF header and length but remove the first WebP's image chunks.
        yard = root / 'Docs/Shipyard.html'
        original_yard = yard.read_bytes()
        payload = re.search(rb'data:image/webp;base64,([A-Za-z0-9+/=]+)', original_yard)[1]
        frame = base64.b64decode(payload)
        corrupt = base64.b64encode(frame[:12] + bytes(len(frame) - 12))
        yard.write_bytes(original_yard.replace(payload, corrupt, 1))
        assert not audit(root)['errors'], 'hidden target and damaged image body should pass static checks'
        failures = audit(root, browser=True)['errors']
        rejected['hidden target in browser'] = next(e for e in failures if '#host' in e)
        rejected['undecodable WebP in browser'] = next(e for e in failures if 'Shipyard' in e and 'decode' in e)
        yard.write_bytes(original_yard)
        path.write_bytes(old)

    def bad(label, expected):
        errors = audit(root)['errors']
        match = next((e for e in errors if expected in e), None)
        assert match, (label, expected, errors)
        rejected[label] = match

    def edit(label, name, old, new, expected):
        path = root / name
        original = path.read_bytes()
        assert old.encode() in original, (name, old)
        path.write_bytes(original.replace(old.encode(), new.encode(), 1))
        bad(label, expected)
        path.write_bytes(original)

    edit('hidden entry route', 'README.md', '[First voyage](Docs/First-voyage.html)',
         '<!-- [First voyage](Docs/First-voyage.html) -->', 'start')
    edit('landing jumps to final step', 'README.md', '(Docs/First-voyage.html)',
         '(Docs/First-voyage.html#prize)', 'start')
    edit('inline image not navigation', 'README.md', '[notices](Docs/Notices.txt)',
         '![notices](Docs/Notices.txt)', 'unreachable')
    edit('broken text credit path', 'Docs/Notices.txt', 'Art/Observatory/citations.json',
         'Art/Observatory/Citations.json', 'case mismatch')
    # Move through a third name so case-only renames also work on Windows.
    card = root / 'Docs/Shipyard.html'
    moved = card.with_suffix('.omitted')
    moved2 = card.with_name('shipyard.html')
    card.rename(moved)
    bad('missing card', 'missing Docs/Shipyard.html')
    moved.rename(moved2)
    bad('physical case', 'case mismatch')
    moved2.rename(moved)
    moved.rename(card)
    stray = card.with_name('Shipyard (1).html')
    shutil.copyfile(card, stray)
    bad('extra HTML', 'unreviewed guide')
    stray.unlink()
    folder = root / 'Docs'
    other = root / 'manuals'
    folder.rename(other)
    other.rename(root / 'docs')
    bad('physical directory case', 'case mismatch')
    (root / 'docs').rename(other)
    other.rename(folder)
    edit('README directory case', 'README.md', '(Docs/Shipyard.html)', '(docs/Shipyard.html)', 'case mismatch')
    edit('missing README target', 'README.md', '(Docs/Shipyard.html)', '(Docs/Absent.html)', 'Absent.html')
    first = 'Docs/First-voyage.html'
    edit('relative case', first, 'href="Shipyard.html"', 'href="SHIPYARD.html"', 'case mismatch')
    edit('cross-card fragment', first, 'Stations.html#boarding', 'Stations.html#Boarding', '#Boarding')
    edit('bad local jump', 'Docs/Private-match.html', '<a href="#host"', '<a href="#missing"', '#missing')
    edit('duplicate ID', first, 'id="bank"', 'id="mine"', 'duplicate id')
    edit('dangling aria control', first, 'aria-controls="choose-A"', 'aria-controls="absent"', 'absent')
    edit('missing SVG use', 'Docs/Shipyard.html', 'href="#sector"', 'href="#absent"', 'absent')
    edit('missing paint', 'Docs/Stations.html', 'url(#ribs)', 'url(#removed)', 'removed')
    edit('wrong role shortcut', 'Docs/Private-match.html', 'Stations.html#crew', 'Stations.html#boarding', 'Stations.html#crew')
    edit('handbook lost recovery', 'Docs/Handbook.html', 'Private-match.html#recovery',
         'Private-match.html', 'Private-match.html#recovery')
    edit('no starter route', 'README.md', '(Docs/First-voyage.html)', '(Docs/Shipyard.html)', 'start')
    edit('orphan notices', 'README.md', '(Docs/Notices.txt)', '(Docs/Field-guide.md)', 'unreachable')
    edit('field text fragment', first, 'Field-guide.md"', 'Field-guide.md#lost"', '#lost')
    for url in ('/Docs/Stations.html', 'file:///D:/dev/f.html', '../../gone.html', '%2e%2e/%2E%2E/x',
                'https://example.invalid/', '//example.invalid/', r'D:\Docs\Stations.html', 'javascript:print()'):
        edit('unsafe ' + url, first, 'href="Shipyard.html"', f'href="{url}"', 'unsafe')
    doc = 'Docs/Private-match.html'
    additions = {
        'missing image': ('<img src="no-such-file.webp">', 'non-inline'),
        'remote image': ('<img src="https://example.invalid/img.png">', 'non-inline'),
        'alternate source': ('<source srcset="missing.webp 1x">', 'srcset'),
        'unloaded CSS': ('<style>@media print {h1{background:url(also-missing.png)}}</style>', 'non-inline'),
        'font import': ('<style>@import "https://example.invalid/font";</style>', 'CSS import'),
        'redirect': ('<meta http-equiv="refresh" content="0;url=foo">', 'refresh'),
        'base': ('<base href="file:///D:/">', 'base'),
        'DNS hint': ('<link rel="preconnect" href="//example.invalid/">', 'link'),
        'click ping': ('<a href="#top" ping="https://example.invalid">help</a>', 'ping'),
        'dynamic fetch': ('<script>fetch("./Flight/flight.js")</script>', 'network API'),
        'script dependency': ('<script src="extra.js"></script>', 'src'),
        'SVG external use': ('<svg><use xlink:href="other.svg#art"/></svg>', 'xlink:href'),
        'frame': ('<iframe srcdoc="hello"></iframe>', 'iframe'),
    }
    for label, (addition, issue) in additions.items():
        edit(label, doc, '</head>', addition + '</head>', issue)
    edit('CSP bypass', doc, "default-src 'none'", 'default-src https:', 'CSP')
    edit('wrong card title', doc, '<h1>Private match', '<h1>Shipyard', 'heading')
    edit('damaged WebP', first, 'webp;base64,UklGR', 'webp;base64,=====', 'invalid embedded')
    edit('damaged font', first, 'woff2;base64,d09GM', 'woff2;base64,AAAAA', 'invalid embedded')
    edit('missing live data', 'Docs/Fire-control.html', 'id="measurements"', 'id="missing"', 'measurements')
    edit('cut off card', doc, '</html>', '', 'incomplete')
    edit('swapped notices', 'Docs/Notices.txt', 'THIRD-PARTY NOTICES AND CREDITS', 'OTHER', 'notices')
    edit('swapped field guide', 'Docs/Field-guide.md', 'field guide', 'different guide', 'field guide')
    manifest = root / 'SHA256SUMS.txt'
    rows = [f'{digest}  {name}\n' for name, digest in clean['sha256'].items()]
    manifest.write_text(''.join(rows), encoding='utf-8')
    assert not audit(root)['errors']
    manifest.write_text(''.join(rows[:-1]), encoding='utf-8')
    bad('loose file outside manifest', 'SHA256SUMS.txt')
    manifest.unlink()
    assert audit(root) == clean
    print('PASS nested extraction +', len(rejected), 'negative controls')
    return {'scope': 'nested copies, not a release ZIP', 'unmodified': clean,
            'browser': live and live['browser'], 'rejected': rejected}


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--browser', action='store_true')
    cli.add_argument('--proof', action='store_true')
    args = cli.parse_args()
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=EVIDENCE, prefix='controls-') as folder:
        evidence = run(copy_docs(Path(folder)), args.browser)
    if args.proof:
        target = Path(tempfile.mkdtemp(dir=EVIDENCE, prefix='proof-')) / 'results.json'
        target.write_text(json.dumps(evidence, indent=2) + '\n', encoding='utf-8')
        print(target)
