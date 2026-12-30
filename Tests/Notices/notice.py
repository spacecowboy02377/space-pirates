"""Compose only from local, attributed sources. No restore, build, web requests or players."""
import hashlib
import json
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / 'Docs/Notices.txt'
NPM = ROOT / 'Playtest/node_modules'
OBS = ROOT / 'Art/Observatory'
VERSION = '8.0.34'
CORE = 'Microsoft.NETCore.App.Runtime.win-x64'
ASP = 'Microsoft.AspNetCore.App.Runtime.win-x64'
HOST = 'Microsoft.NETCore.App.Host.win-x64'
FONTS = {'cinzel': ('Cinzel', 600, '6.0.0'),
         'barlow-condensed': ('Barlow Condensed', 600, '6.0.1'),
         'ibm-plex-mono': ('IBM Plex Mono', 400, '6.0.1')}
# Raw upstream grants for the exact package commit and bundled JS releases.
# Keep this offline and fail closed if a source is changed, even by line endings.
EXTERNAL = {
    'aspnetcore-8.0.34': (
        'ASP.NET Core runtime 8.0.34 (MIT)',
        'https://raw.githubusercontent.com/dotnet/aspnetcore/e74b08d77b0c6e9f5d3a99cc2a3807a495f48db3/LICENSE.txt',
        'cfc21f5e8bd655ae997eec916138b707b1d290b83272c02a95c9f821b8c87310'),
    'fflate-0.8.2': (
        'fflate 0.8.2 (MIT)',
        'https://raw.githubusercontent.com/101arrowz/fflate/v0.8.2/LICENSE',
        '805f6cb28bb8b6d3a0badd83c93bccd9671fa01a3b4b92b7042b0743325ac243'),
    'earcut-2.2.4': (
        'mapbox/earcut 2.2.4 port (ISC)',
        'https://raw.githubusercontent.com/mapbox/earcut/v2.2.4/LICENSE',
        'cd661c432ea8243974e6fde6fc433ebee3e96525ca8b66321b9d9971674ede60'),
}


def require(condition, explanation):
    if not condition:
        raise ValueError(explanation)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def attributed(name):
    _, _, expected = EXTERNAL[name]
    body = (Path(__file__).resolve().parent / 'licenses' / (name + '.txt')).read_bytes()
    require(sha(body) == expected, 'Review upstream licence: ' + name)
    return body


def read_json(path):
    return json.loads(path.read_bytes())


def pack(name):
    # The current restore can be framework-dependent. Use its package roots only;
    # version authority is the two embedded runtime manifests, checked in check.py.
    roots = read_json(ROOT / 'Playtest/Host/obj/project.assets.json')['packageFolders']
    for folder in roots:
        if folder.startswith(('\\\\', '//')):
            continue
        location = Path(folder) / name.lower() / VERSION
        if location.is_dir():
            return location
    raise ValueError('Local NuGet pack unavailable: ' + name + ' ' + VERSION)


def metadata(name):
    node = ET.parse(pack(name) / (name.lower() + '.nuspec')).find('{*}metadata')
    require(node.findtext('{*}id') == name and node.findtext('{*}version') == VERSION,
            'Unreviewed .NET pack: ' + name)
    license_node = node.find('{*}license')
    require(license_node.get('type') == 'expression' and license_node.text == 'MIT',
            'Review package terms: ' + name)
    return {'id': name, 'version': VERSION, 'copyright': node.findtext('{*}copyright'),
            'expression': license_node.text, 'repository': node.find('{*}repository').get('url'),
            'commit': node.find('{*}repository').get('commit')}


def compose():
    # The URLs and bracketed numbers come from the project's own source ledger.
    ledger = read_json(OBS / 'citations.json')['sources']
    refs = [s for s in ledger if s['id'] in (1, 2, 3, 4, 5, 6, 9)]
    require([s['id'] for s in refs] == [1, 2, 3, 4, 5, 6, 9], 'Review Observatory references')
    links = '\n'.join(f"[{s['id']}] {s['url']}" for s in refs)
    asp = metadata(ASP)
    require(asp['repository'] == 'https://github.com/dotnet/aspnetcore' and
            EXTERNAL['aspnetcore-8.0.34'][1] == 'https://raw.githubusercontent.com/dotnet/aspnetcore/' + asp['commit'] + '/LICENSE.txt',
            'Review ASP.NET Core package source revision')
    text = f'''SOLAR CUTTHROATS  /  THIRD-PARTY NOTICES AND CREDITS

PLANET IMAGERY  |  Flight and Unity source editions

Earth.png — Blue Marble: Next Generation, August 2004. Topography and
bathymetry by Reto Stöckli, NASA Earth Observatory / NASA Goddard Space
Flight Center. The two maps were reduced, combined and colour graded.[1][9]

Night.png — Black Marble 2016, NASA Earth Observatory. Suomi NPP VIIRS;
science by Miguel Román (NASA/GSFC), image processing by Joshua Stevens
(SSAI). The lights were graded and masked with the day coastline.[2][6]

Clouds.png — Blue Marble (2002), NASA GSFC / Reto Stöckli, enhancements
by Robert Simmon. Visible Earth 57747, adapted as cloud coverage.[3]

Moon.png — CGI Moon Kit #4720, NASA Scientific Visualization Studio.
Ernie Wright (USRA) and Noah Petro (NASA/GSFC); LRO/LROC WAC team
(Arizona State University) and the LOLA instrument team. The 2025 colour
map was combined with relief from the 16-samples-per-degree elevation grid.[4]

These are adaptations, not current observations. No NASA affiliation or
endorsement is implied.[5] File credits, source locations and checksums:
Art/Observatory/inputs.json. Reference numbers follow Art/Observatory/citations.json.

Sources:
{links}

UNITY SOURCE EDITION  |  External requirements

Unity 2022.3.57f1, HDRP 14.0.11, Burst 1.8.19, Mathematics 1.2.6 and the
built-in modules listed in Unity/Packages/manifest.json are supplied separately.
The project references those packages; it does not include the editor,
a Unity player or the package trees. The Unity application icon artwork
is the project's own vector design, The Last Tack.

FLIGHT  |  Windows x64

Flight opens the user's browser. No browser is distributed. The bundled
WebGL renderer uses three.js 0.174.0 (r174), including GLTFLoader,
RGBELoader and BufferGeometryUtils. The three Latin, normal-style WOFF2
files come from Fontsource. The individual licences for these fonts and
three.js are in Builds/Playtest/Flight/licenses/.

The self-contained executable includes the .NET single-file host, .NET
runtime and ASP.NET Core runtime, version {VERSION}. Keep both runtime packs'
third-party notices with the executable:

  Notices/{CORE}-{VERSION}/THIRD-PARTY-NOTICES.TXT
  Notices/{ASP}-{VERSION}/THIRD-PARTY-NOTICES.TXT

{ASP} {VERSION}
{asp['copyright']}
Licence expression in the package metadata: {asp['expression']}.
Source: {asp['repository']}/tree/{asp['commit']}

.NET runtime and single-file host  |  {VERSION}
{CORE}
{HOST}

'''.encode('utf-8')
    # Do not substitute another pack's grant for ASP.NET Core. Preserve the
    # original line endings, reserved names, author lines and exact legal text.
    text += (pack(CORE) / 'LICENSE.TXT').read_bytes()
    text += b'\nthree.js  |  0.174.0\n\n' + (NPM / 'three/LICENSE').read_bytes()
    for name, (label, url, _) in EXTERNAL.items():
        text += f'\n\n{label}\nSource: {url}\n\n'.encode() + attributed(name) + b'\n'
    text += b'\nFonts  |  SIL Open Font License 1.1\n'
    grants = set()
    for name, (family, weight, version) in FONTS.items():
        original = (NPM / '@fontsource' / name / 'LICENSE').read_bytes()
        preface, separator, body = original.partition(b'-----')
        require(separator and preface.startswith(b'Copyright') and b'SIL OPEN FONT LICENSE Version 1.1' in body,
                'Review font terms: ' + name)
        text += f'\n{family} {weight}  |  @fontsource/{name} {version}\n'.encode() + preface.splitlines()[0] + b'\n'
        grants.add(separator + body)
    require(len(grants) == 1, 'Font terms differ; do not combine')
    return text + b'\nThe following terms apply to all three fonts.\n\n' + grants.pop()


if __name__ == '__main__':
    if sys.argv[1:] == ['--write']:
        DOC.write_bytes(compose())
    elif sys.argv[1:]:
        raise SystemExit('usage: python -B Tests/Notices/notice.py [--write]')
    require(DOC.read_bytes() == compose(), 'Docs/Notices.txt differs from the attributed material')
    print('Docs/Notices.txt:', sha(DOC.read_bytes()))
