"""Inspect PE resources and .NET 6-format single-file bundles as data, never load them."""
import json
import zlib
from functools import lru_cache
from pathlib import PurePosixPath
from struct import unpack_from
from zipfile import ZipFile

from notice import ASP, CORE, HOST, ROOT, VERSION, metadata, pack, require, sha

SIGNATURE = bytes.fromhex('8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae')
ICON = ROOT / 'Art/Insignia/SolarCutthroats.ico'


def sections(data):
    pe, = unpack_from('<I', data, 60)
    require(data[:2] == b'MZ' and data[pe:pe + 4] == b'PE\0\0', 'Expected a PE file')
    start = pe + 24 + unpack_from('<H', data, pe + 20)[0]
    result = {}
    for i in range(unpack_from('<H', data, pe + 6)[0]):
        name, _, address, size, raw = unpack_from('<8sIIII', data, start + 40*i)
        result[name.rstrip(b'\0')] = (address, data[raw:raw + size])
    return result


def icon_frames(data):
    base, resources = sections(data)[b'.rsrc']

    def entries(offset):
        count = sum(unpack_from('<HH', resources, offset + 12))
        return [unpack_from('<II', resources, offset + 16 + 8*i) for i in range(count)]

    frames = []
    for kind, table in entries(0):
        if kind != 3:  # RT_ICON: compare actual images rather than just an icon group name.
            continue
        for _, langs in entries(table & 0x7fffffff):
            for _, leaf in entries(langs & 0x7fffffff):
                address, size = unpack_from('<II', resources, leaf)
                frames.append(resources[address - base:address - base + size])
    if frames:
        ico = ICON.read_bytes()
        count, = unpack_from('<H', ico, 4)
        expected = [unpack_from('<II', ico, 14 + i*16) for i in range(count)]
        require(sorted(frames) == sorted(ico[p:p+n] for n, p in expected),
                'Unknown Windows icon; review its source')
    return len(frames)


@lru_cache(maxsize=3)
def nuget(name):
    location = pack(name)
    source = location / f'{name.lower()}.{VERSION}.nupkg'
    notices, files = {}, {}
    with ZipFile(source) as z:
        for path in z.namelist():
            if path.endswith('.nuspec'):
                require(z.read(path) == (location / path).read_bytes(), 'NuSpec differs: ' + name)
            if path.lower().startswith(('license', 'third-party-notices')):
                raw = z.read(path)
                require(raw == (location / path).read_bytes(), 'Pack notice differs: ' + name)
                notices[path] = sha(raw)
            if path.startswith('runtimes/win-x64/') and path.endswith('.dll'):
                filename = PurePosixPath(path).name
                require(filename not in files, 'Ambiguous package member: ' + filename)
                files[filename] = sha(z.read(path))
        if name == HOST:
            stub = z.read('runtimes/win-x64/native/singlefilehost.exe')
            files['.text'] = sha(sections(stub)[b'.text'][1])
    require('THIRD-PARTY-NOTICES.TXT' in notices, 'Missing secondary notices: ' + name)
    return {**metadata(name), 'notices': notices}, files


def runtime_copies():
    require(nuget(HOST)[0]['notices'] == nuget(CORE)[0]['notices'], 'Host needs separate notices')
    return {f'Notices/{name}-{VERSION}/{path}': digest for name in (CORE, ASP)
            for path, digest in nuget(name)[0]['notices'].items()}


def inspect_exe(data):
    marker = data.find(SIGNATURE)
    require(marker >= 8 and data.count(SIGNATURE) == 1, 'Not a self-contained .NET bundle')
    header, = unpack_from('<Q', data, marker - 8)
    major, minor, count = unpack_from('<III', data, header)
    require((major, minor) == (6, 0), 'Review new single-file format')
    # SDK BinaryWriter strings here all have single-byte length prefixes.
    require(data[header + 12] < 128, 'Unexpected bundle id length')
    pos = header + 13 + data[header + 12]
    do, ds, co, cs, _ = unpack_from('<QQQQQ', data, pos)
    deps = json.loads(data[do:do + ds])
    opts = json.loads(data[co:co + cs])['runtimeOptions']
    actual = sorted((i['name'], i['version']) for i in opts['includedFrameworks'])
    expected = sorted((n.removesuffix('.Runtime.win-x64'), VERSION) for n in (ASP, CORE))
    require(actual == expected and opts['tfm'] == 'net8.0', 'Unreviewed embedded framework versions')
    target = deps['runtimeTarget']['name']
    require(target == '.NETCoreApp,Version=v8.0/win-x64', 'Review new target platform')
    libs = deps['targets'][target]
    application, = [k for k in libs if k.startswith('SolarCutthroats/')]
    packs = {'runtimepack.' + n: VERSION for n in (CORE, ASP)}
    require(libs[application]['dependencies'] == packs and set(libs) == set(deps['libraries']) ==
            {application, *(f'{k}/{v}' for k, v in packs.items())}, 'Unreviewed .deps.json dependency')
    require(sha(sections(data)[b'.text'][1]) == nuget(HOST)[1]['.text'], 'Unknown single-file host code')
    claimed, origins = {}, {}
    for name in (CORE, ASP):
        definition = libs[f'runtimepack.{name}/{VERSION}']
        origins[name] = {kind: len(entries) for kind, entries in definition.items()}
        for kind, entries in definition.items():
            require(kind in ('runtime', 'native'), 'Unreviewed framework asset category: ' + kind)
            for filename in entries:
                require(filename not in claimed, 'Ambiguous component: ' + filename)
                claimed[filename] = nuget(name)[1][filename]
    special = {'SolarCutthroats.dll', 'SolarCutthroats.deps.json', 'SolarCutthroats.runtimeconfig.json'}
    pos += 40
    found = set()
    for _ in range(count):
        offset, size, compressed, _, n = unpack_from('<QQQBB', data, pos)
        pos += 26
        require(0 < n < 128, 'Review long or empty .NET bundle filename')
        filename = data[pos:pos+n].decode('utf-8')
        pos += n
        require(filename not in found and offset + (compressed or size) <= header, 'Invalid bundle entry')
        found.add(filename)
        if filename in special:
            continue
        raw = data[offset:offset + (compressed or size)]
        if compressed:
            raw = zlib.decompress(raw, -15)
        require(len(raw) == size and sha(raw) == claimed.get(filename), 'Non-pack binary: ' + filename)
    require(found == special | set(claimed), 'Embedded files differ from declared frameworks')
    return {'application': application, 'target': target, 'sha256': sha(data), 'icon_frames': icon_frames(data),
            'singlefilehost_text_sha256': nuget(HOST)[1]['.text'], 'bundle_entries': count,
            'frameworks': dict(actual), 'matched_package_files': len(claimed), 'files_by_pack': origins}
