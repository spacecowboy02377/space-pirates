"""Offline provenance check. Uses shipped bytes; no imports of builders, players, or project code."""
import argparse
import base64
import hashlib
import html
import json
import os
import re
import sys
from pathlib import Path
from struct import error as StructError
from zipfile import BadZipFile, ZipFile

from managed import icon_frames, inspect_exe, nuget, runtime_copies
from notice import ASP, CORE, DOC, FONTS, HOST, NPM, OBS, ROOT, attributed, compose, read_json, require, sha

WEB = 'Builds/Playtest/Flight/'
EXE = 'Builds/Playtest/SolarCutthroats.exe'
RES = ROOT / 'Unity/Assets/Resources'
FLIGHT = ROOT / 'Builds/SolarCutthroats-Flight.zip'
UNITY = ROOT / 'Builds/SolarCutthroats-Unity.zip'
RECORD = ROOT / 'Evidence/Notices/audit.json'
GUIDES = {'Docs/' + s + '.html' for s in ('Stations', 'Shipyard', 'Damage-control', 'Private-match', 'First-voyage', 'Fire-control', 'Handbook')}
# A licence footer cannot establish that nothing else was bundled. Require another
# review for a different JS payload, even if it carries the same footer.
REVIEWED_JS = {
    'ab5369da5826cf4c51c9c21be9916837a6dc193cad8dac5ae08a3df46cc45271',  # 04.5: Release045/verify.py, local eclipse/gallery; same licensed modules and portraits
    'f93d9a4e93f66238b00508b0b5476158c327cbce2af53575ebbe3beab94c5245',
    '143f84820a97c8bbeda105c311e38d87316d3407a6b3aaf63ee638cf9a26d1f4',
    'e97805333f4182a3998280c300aee325c3d6737c4e5e269cf89fcd554c2b7d32',
    '95bdba2f372e8aaf4de01df183941e16569785f3f3adfc934339ed7d6c4cb1db',
    'f9c4b37bba2d4af072821d822884352d029683821b76065eca4d5a550915fcf1',
    'aa43b583cb218f619e2f30e7154ea8f6af54273bf721e641946a09d259539146',
    '20d040332d75c684997e4d921c113ab73553ff7abbb778b1e9b777f2f6292407',  # reviewed 04: Three, fflate, Earcut and four embedded portraits
    '89fb2768ffe4514a4b2ce13cf5aca7aa572be3fb6298fdad3fa7d9a62763ecd8',  # 04 recovery: same inputs + portraits, guarded sky and audio loads
    'e51dbec5526743191e0dd7066cb96589ba0436aa709e107c56f2fb523ac5e780',  # 04.1: Tests/Fairlead/release.py rebuilds both, only 6 art literals differ
    '052f99b442d51fa1d0a935cdf5206ff834f4724982bf08967fd7e1015e83fe50',  # 04.2: Tests/Release042/release.py reproduced both bundles + prior graph
    '546d5b66bef48883284ddc275224708ec12a335323965a22a05cca9f2c02dd03',  # 04.3: Tests/Release043/verify.py restored both previous bundles and every import edge
    'ad6852265739a97986d6b2f0da746fdc47e6236c3a3edd9f3c7c59e926adfe51',  # 04.4: Tests/Release044/verify.py; rival crew form and cabin lamps, unchanged dependencies
}


def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def verify_copies(expected, actual):
    for filename, wanted in expected.items():
        require(actual.get(filename) == wanted, 'Missing or altered copy: ' + filename)


def inventory(z):
    names = z.namelist()
    require(len(names) == len({n.casefold() for n in names}), 'Duplicate ZIP entry')
    declared = {}
    for row in z.read('SHA256SUMS.txt').decode('utf-8').splitlines():
        wanted, name = row.split('  ', 1)
        require(name not in declared and name != 'SHA256SUMS.txt', 'Duplicate checksum')
        declared[name] = wanted
    require(set(declared) | {'SHA256SUMS.txt'} == set(names), 'Checksum inventory differs')
    for name, wanted in declared.items():
        with z.open(name) as stream:
            require(hashlib.file_digest(stream, 'sha256').hexdigest() == wanted, 'Wrong SHA-256: ' + name)
    return declared


def observatory():
    sources = read_json(OBS / 'inputs.json')
    records = read_json(OBS / 'verified.json')
    require(digest(OBS / 'inputs.json') == '09f72644ee47b8b8c0b979a2ec287a4470e3f76e91776806b34314a59b5e99d7',
            'Recheck changed source credits and targets')
    require(digest(OBS / 'citations.json') == '055d0fcf6f6659901f8fabd6065f9560292e1cd0b61a7110181d731b80881873',
            'Review cited source records')
    for item in sources.values():
        require(digest(OBS / 'sources' / item['file']) == item['sha256'], 'Original differs: ' + item['file'])
    for name, record in records['files'].items():
        require(Path(name).name == name and digest(RES / 'Surface' / name) == record['sha256'],
                'Surface differs: ' + name)
    require(digest(OBS / 'Proof.png') == records['proof_sha256'], 'Observatory proof differs')
    targets = {item['target'] for item in sources.values()}
    require(targets == {k + '.png' for k in records['planets']}, 'Planet inventory differs')
    return {name: {'inputs': {item['file']: item['sha256'] for item in sources.values() if item['target'] == name},
                   'sha256': records['files'][name]['sha256']} for name in sorted(targets)}


def npm_sources():
    expected = {'three': '0.174.0', **{'@fontsource/' + n: v for n, (_, _, v) in FONTS.items()}}
    lock = read_json(ROOT / 'Playtest/package-lock.json')['packages']
    require(read_json(ROOT / 'Playtest/package.json')['dependencies'] == lock['']['dependencies'] == expected,
            'Review changed browser dependencies')
    packages, copies = {}, {}
    for name, version in expected.items():
        package = read_json(NPM / name / 'package.json')
        entry = lock['node_modules/' + name]
        require(package['name'] == name and entry['version'] == package['version'] == version
                and not entry.get('dev'), 'Package mismatch: ' + name)
        require(package['license'] == ('MIT' if name == 'three' else 'OFL-1.1'), 'Review terms: ' + name)
        key = name.split('/')[-1]
        license_file = NPM / name / 'LICENSE'
        copies['licenses/' + key + '.txt'] = digest(license_file)
        row = {'version': version, 'license': package['license'], 'repository': package['repository']['url'],
               'license_sha256': digest(license_file), 'source': entry['resolved']}
        if key in FONTS:
            original = NPM / name / 'files' / f'{key}-latin-{FONTS[key][1]}-normal.woff2'
            copies['fonts/' + key + '.woff2'] = digest(original)
            row.update(file=original.name, sha256=digest(original))
        packages[name] = row
    return packages, copies


def guide(data, copies):
    # The offline guide can embed fonts even in an archive without a Flight folder.
    page = data.decode('utf-8').replace('\r\n', '\n')
    require(not re.search(r'@import\b|<script\b[^>]*\bsrc=|(?:src|href)=["\']https?://', page, re.I),
            'Review externally linked guide material')
    fonts = {v: k for k, v in copies.items() if k.endswith('.woff2')}
    found = []
    for encoded in re.findall(r'data:font/woff2;base64,([A-Za-z0-9+/=]+)', page):
        key = fonts.get(sha(base64.b64decode(encoded, validate=True)))
        require(key is not None, 'Unidentified embedded font')
        name = Path(key).stem
        original = (NPM / '@fontsource' / name / 'LICENSE').read_text(encoding='utf-8')
        require(original in html.unescape(page), 'Missing embedded font licence: ' + name)
        found.append(name)
    require(page.lower().count('@font-face') == len(found), 'Review unknown font-face source')
    icons = re.findall(r'data:image/svg\+xml;base64,([A-Za-z0-9+/=]+)', page)
    for encoded in icons:
        require(sha(base64.b64decode(encoded, validate=True)) == digest(ROOT / 'Art/Insignia/framed.svg'),
                'Unknown embedded guide insignia')
    return {'sha256': sha(data), 'fonts': sorted(found), 'embedded_framed_svg': len(icons)}


def bundle(js):
    markers = (b'three.js r${"174"}', b'three/build/three.core.js:', b'three/build/three.module.js:',
               b'GLTFLoader:', b'RGBELoader:', b'BufferGeometryUtils', b'SPDX-License-Identifier: MIT')
    require(all(m in js for m in markers), 'Review changed renderer or missing credits')
    extra = []
    if b'fflate' in js or b'invalid block type' in js:
        require(b'fflate.module.js:' in js and b'version 0.8.2' in js, 'Review possible fflate code')
        require(digest(NPM / 'three/examples/jsm/libs/fflate.module.js') ==
                '209a4412eb48ce609edb4391992a792ffcc3983d30ee7e2b0b89a8c470f3cd8a', 'Review fflate source')
        extra.append('fflate 0.8.2')
    if any(x in js for x in (b'triangulateShape', b'.prevZ', b'.nextZ')):
        require(all(x in js for x in (b'triangulateShape', b'.prevZ', b'.nextZ', b'.triangulate(')),
                'Review possible triangulation code')
        require(digest(NPM / 'three/src/extras/Earcut.js') ==
                'a739e73fbcbe53ffc083e60252daee646fa5c3dc387a505a9e045554276ba16a', 'Review Earcut port source')
        extra.append('mapbox/earcut 2.2.4 port')
    return {'sha256': sha(js), 'renderer': 'three 0.174.0: core, module, GLTFLoader, RGBELoader, BufferGeometryUtils',
            'additional_components': extra, 'reviewed_digest': sha(js) in REVIEWED_JS}


def site(files, read, copies):
    verify_copies(copies, files)
    required = {'index.html', 'style.css', 'flight.js', 'pcm.js', 'mark.svg', *copies}
    for path, dest in (('Surface', 'surface'), ('Cards', 'cards'), ('Foley', 'fx')):
        for item in (RES / path).iterdir():
            if item == RES / 'Surface/SkyFlight.hdr':
                continue  # Unity-only reprojection. Flight consumes the original Sky.hdr.
            if item.suffix.lower() in ('.png', '.jpg', '.hdr', '.wav'):
                key = dest + '/' + item.name
                required.add(key)
                verify_copies({key: digest(item)}, files)
    for kind in ('Shipyard', 'Harbor', 'ShipLOD'):
        prefix = 'hull/lod/' if kind == 'ShipLOD' else 'hull/'
        if kind == 'ShipLOD' and not any(k.startswith(prefix) for k in files):
            continue
        for model in (ROOT / 'Art' / kind / 'Web').glob('*.glb'):
            required.add(prefix + model.name)
            verify_copies({prefix + model.name: digest(model)}, files)
    for name in ('cabin', 'deck', 'robot'):
        path = 'hull/' + name + '.json'
        required.add(path)
        require(all(isinstance(item, dict) and 'tag' in item and 'surface' in item for item in json.loads(read(path))),
                'Review fitout data in ' + path)
    require(set(files) == required, 'Review website contents: ' + str(sorted(set(files) ^ required)))
    icons = {digest(ROOT / p): p for p in ('Playtest/src/mark.svg', 'Art/Insignia/framed.svg')}
    require(files['mark.svg'] in icons, 'Unattributed icon')
    css = read('style.css')
    require(set(re.findall(rb'url\(([^)]+)\)', css)) == {k.encode() for k in copies if k.endswith('.woff2')},
            'Review CSS asset links')
    require(b'href="mark.svg"' in read('index.html'), 'Review icon link')
    js = bundle(read('flight.js'))
    return {'web_files': len(files), 'mark.svg': icons[files['mark.svg']], 'flight.js': js,
            'pcm.js': files['pcm.js'], 'known_js': js['reviewed_digest'] and files['pcm.js'] in REVIEWED_JS}


def references():
    return {f'Art/Observatory/{name}': digest(OBS / name)
            for name in ('inputs.json', 'README.md', 'citations.json', 'verified.json', 'Proof.png')}


def flight(path, copies):
    with ZipFile(path) as z:
        files = inventory(z)
        verify_copies({**references(), **runtime_copies()}, files)
        web = {k.removeprefix(WEB): v for k, v in files.items() if k.startswith(WEB)}
        allowed = {EXE, 'README.md', 'PLAY.cmd', 'CHECK.cmd', 'Docs/Notices.txt', 'Docs/Architecture.md',
                   'Docs/Field-guide.md', *GUIDES, *references(), *runtime_copies()}
        # Optional on prior releases. A different operator script needs review.
        if files.get('HOST.cmd') == '3178881359192243e23d822a21cd45787a9b5555bdbcfc39379ff8ad6c4cfd7c':
            allowed.add('HOST.cmd')
        unexpected = [k for k in files if not k.startswith(WEB) and k not in allowed]
        require(not unexpected, 'Review additional distribution files: ' + str(unexpected))
        record = site(web, lambda key: z.read(WEB + key), copies)
        record['guides'] = {k: guide(z.read(k), copies) for k in sorted(GUIDES.intersection(files))}
        record['host'] = inspect_exe(z.read(EXE))
        if 'Docs/Notices.txt' in files:
            verify_copies({'Docs/Notices.txt': digest(DOC)}, files)
        record.update(archive=path.name, sha256=digest(path), verified_payloads=len(files),
                      includes_new_document='Docs/Notices.txt' in files)
        if path == FLIGHT:
            manifest = read_json(ROOT / 'Builds/Playtest/flight-build.json')
            record['published_copy_matches'] = (web == manifest and digest(ROOT / EXE) == files[EXE]
                                                 and all(digest(ROOT / WEB / k) == v for k, v in web.items()))
        return record


def stage(name, copies):
    require(re.fullmatch(r'Stage-[a-zA-Z0-9_-]+', name), 'Expected Stage-<name>')
    folder = ROOT / 'Evidence/Builds' / name
    manifest = read_json(folder / 'flight-build.json')
    require(all(not Path(k).drive and not k.startswith('/') and '\\' not in k and '..' not in k.split('/') for k in manifest),
            'Expected relative web paths')
    record = site(manifest, lambda key: (folder / 'Flight' / key).read_bytes(), copies)
    verify_copies(manifest, {k: digest(folder / 'Flight' / k) for k in manifest})
    exe = folder / 'SolarCutthroats.exe'
    if exe.is_file():
        record['icon_frames'] = icon_frames(exe.read_bytes())
    record.update(directory=name, scope='Comparison only; not a release or a runtime-version source')
    return record


def historical_folder(copies):
    root = ROOT / 'Builds/Milestones/Flight-02'
    folder = root / WEB
    # Use the reviewed site paths only; no private runtime directories or saves.
    with ZipFile(ROOT / 'Builds/Milestones/Flight-03.zip') as z:
        names = [k.removeprefix(WEB) for k in z.namelist() if k.startswith(WEB)]
    require(all(Path(k).name == k.split('/')[-1] and '..' not in k.split('/') and not Path(k).anchor
                for k in names), 'Unexpected historical path')
    record = site({k: digest(folder / k) for k in names}, lambda k: (folder / k).read_bytes(), copies)
    record.update(host=inspect_exe((root / EXE).read_bytes()), scope='Loose Flight-02 snapshot; not a release ZIP',
                  missing_companions=[k for k in (*references(), *runtime_copies()) if not (root / k).is_file()])
    return record


def unity(path, copies):
    package_file = ROOT / 'Unity/Packages/manifest.json'
    project_file = ROOT / 'Unity/ProjectSettings/ProjectVersion.txt'
    version = project_file.read_text().split(':', 1)[1].strip()
    require(version == '2022.3.57f1' and digest(package_file) ==
            '350f768dc961d4322f241867057f63ce92c32aa8929e48476c2d4ef91e1231b0', 'Review Unity references')
    deps = read_json(package_file)['dependencies']
    builtin = Path(f'C:/Program Files/Unity {version}/Editor/Data/Resources/PackageManager/BuiltInPackages')
    upm = Path(os.environ['LOCALAPPDATA']) / 'Unity/cache/packages/packages.unity.com'
    origins = {}
    for package, wanted in deps.items():
        folder = builtin / package
        if not folder.is_dir():
            folder = upm / (package + '@' + wanted)
        item = {'version': wanted, 'origin': 'editor' if folder.parent == builtin else 'UPM cache'}
        if (folder / 'package.json').is_file():
            meta = read_json(folder / 'package.json')
            require((meta['name'], meta['version']) == (package, wanted), 'Wrong Unity package: ' + package)
            if (folder / 'LICENSE.md').is_file():
                item['license_md_sha256'] = digest(folder / 'LICENSE.md')
            if package.endswith('high-definition'):
                item['declares'] = meta['dependencies']
        else:
            item['origin'] = 'manifest only; local package not verified'
        origins[package] = item
    icons = list((ROOT / 'Unity/Assets/Editor/Insignia').glob('framed-*.png'))
    require(icons and all(digest(p) == digest(ROOT / 'Art/Insignia/png' / p.name) for p in icons), 'Unity icons differ')
    report = {'editor': version, 'references_only': origins, 'insignia_png_matches': len(icons),
              'scope': 'Source inputs only; no native player audit'}
    if path is not None:
        with ZipFile(path) as z:
            files = inventory(z)
            allowed = {'README.md', 'Tools/Build-Unity.cmd', 'Tools/Rendering/README.md', 'Docs/Architecture.md',
                       'Docs/Field-guide.md', *GUIDES, 'Docs/Notices.txt', *references()}
            report['guides'] = {k: guide(z.read(k), copies) for k in sorted(GUIDES.intersection(files))}
            expected = [project_file, package_file, *icons, *(RES / 'Surface').glob('*.png'), RES / 'Surface/Sky.hdr']
            if 'Unity/Assets/Resources/Surface/SkyFlight.hdr' in files:
                expected.append(RES / 'Surface/SkyFlight.hdr')
            expected.extend(p for p in (RES / 'HullPortraits').glob('*.png') if p.relative_to(ROOT).as_posix() in files)
            verify_copies({**references(), **{p.relative_to(ROOT).as_posix(): digest(p) for p in expected}}, files)
            for key in files:
                if key in allowed or key in ('Unity/ProjectSettings/ProjectVersion.txt', 'Unity/Packages/manifest.json'):
                    continue
                require(key.startswith('Unity/Assets/') and Path(key).suffix in
                        {'.cs', '.png', '.wav', '.shader', '.jpg', '.hdr', '.bytes', '.meta'}, 'Review Unity input: ' + key)
            if 'Docs/Notices.txt' in files:
                verify_copies({'Docs/Notices.txt': digest(DOC)}, files)
            report.update(archive=path.name, sha256=digest(path), verified_payloads=len(files),
                          includes_new_document='Docs/Notices.txt' in files)
    return report


def grant_holds(document, components):
    pinned = {'fflate 0.8.2': 'fflate-0.8.2', 'mapbox/earcut 2.2.4 port': 'earcut-2.2.4'}
    missing = []
    if attributed('aspnetcore-8.0.34') not in document:
        missing.append('Missing exact ASP.NET Core 8.0.34 primary licence.')
    for name in components:
        if name not in pinned or attributed(pinned[name]) not in document:
            missing.append('Need exact attributed terms for bundled ' + name + '.')
    return missing


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--flight', type=Path, default=FLIGHT, help='Flight release ZIP')
    parser.add_argument('--unity', type=Path, default=UNITY if UNITY.is_file() else None, help='Unity source ZIP')
    parser.add_argument('--stage', help='Optional local web comparison, e.g. Stage-K; never used as the release')
    parser.add_argument('--history', action='store_true', help='Also compare the archived Flight-03 ZIP and loose Flight-02')
    parser.add_argument('--report', action='store_true', help='Save Evidence/Notices/audit.json')
    parser.add_argument('--strict', action='store_true', help='Also exit 2 on unmet distribution prerequisites')
    args = parser.parse_args()
    require(DOC.read_bytes() == compose(), 'Notice differs from its attributed sources')
    packages, copies = npm_sources()
    planets = observatory()
    current = flight(args.flight, copies)
    problems = []
    if not current['includes_new_document']:
        problems.append('Flight ZIP lacks Docs/Notices.txt; include the reviewed document before release.')
    if current['includes_new_document']:
        # flight() requires the archive to contain precisely these bytes.
        problems.extend(grant_holds(DOC.read_bytes(), current['flight.js']['additional_components']))
    if not current['known_js']:
        problems.append('New JavaScript digest: re-review the complete bundled code and its licence sources.')

    unity_info = unity(args.unity, copies)
    if unity_info.get('includes_new_document') is False:
        problems.append('Unity source ZIP lacks Docs/Notices.txt.')
    evidence = {'document_sha256': digest(DOC), 'flight': current, 'release_holds': problems,
                'unity': unity_info, 'planet_maps': planets, 'npm': packages,
                'nuget': [nuget(n)[0] for n in (CORE, HOST, ASP)], 'confirmed_copies': {**copies, **runtime_copies()}}
    if args.stage:
        evidence['non_release_comparison'] = stage(args.stage, copies)
        evidence['local_guides_not_in_flight'] = {k: guide((ROOT / k).read_bytes(), copies)
            for k in sorted(GUIDES - current['guides'].keys()) if (ROOT / k).is_file()}
    if args.history:
        evidence['historical_zip'] = flight(ROOT / 'Builds/Milestones/Flight-03.zip', copies)
        evidence['historical_folder'] = historical_folder(copies)
    if args.report:
        RECORD.parent.mkdir(exist_ok=True, parents=True)
        RECORD.write_text(json.dumps(evidence, indent=2, sort_keys=True, ensure_ascii=False) + '\n', encoding='utf-8')
    print(f"Checked {current['archive']}: {current['verified_payloads']} payloads, {current['web_files']} site files, "
          f"{current['host']['matched_package_files']} runtime files + single-file host code; {len(planets)} maps.")
    if args.stage:
        print('Comparison only:', args.stage, evidence['non_release_comparison']['flight.js']['additional_components'])
    for message in problems:
        print('HOLD:', message)
    return 2 if args.strict and problems else 0


if __name__ == '__main__':
    try:
        sys.exit(main())
    except (ValueError, KeyError, OSError, BadZipFile, StructError) as error:
        sys.exit(f'Notices check failed: {error}')
