"""Exercise the real CLI on a private project copy. No game executables are run or copied."""
import hashlib
import json
import os
from contextlib import contextmanager
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / 'Tools'))
import package

IDS = ('02', '05', '10', '24')
DOCS = {'README.md', 'Docs/Field-guide.md', 'Docs/Architecture.md', 'Docs/Stations.html',
        'Docs/Shipyard.html', 'Docs/Damage-control.html', 'Docs/Private-match.html', 'Docs/First-voyage.html', 'Docs/Notices.txt', 'Docs/Fire-control.html', 'Docs/Handbook.html'}
CREDITS = {'Art/Observatory/' + name for name in
           ('README.md', 'inputs.json', 'citations.json', 'verified.json', 'Proof.png')}
RUNTIME = ('Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.AspNetCore.App.Runtime.win-x64')
UNITY = {'Tools/Build-Unity.cmd', 'Tools/Rendering/README.md', 'Unity/Packages/manifest.json',
         'Unity/ProjectSettings/ProjectVersion.txt', 'Unity/Assets/Scripts/Art/FleetMesh.cs',
         'Unity/Assets/Scripts/Art/Heraldry.cs', 'Unity/Assets/Resources/OrbitalHaze.shader'}
UNITY.update(f'Unity/Assets/Resources/{kind}/{key}.bytes'
             for kind in ('Fleet', 'FleetLOD', 'Heraldry') for key in IDS)
UNITY.update({'Unity/Assets/Editor/Insignia/StandaloneIcon.cs',
              'Unity/Assets/Editor/Insignia/framed-256.png'})


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)


@contextmanager
def replace(path, data):
    original = path.read_bytes()
    try:
        if data is None:
            path.unlink()
        else:
            path.write_bytes(data)
        yield
    finally:
        path.write_bytes(original)


class Distribution(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory(dir=HERE, prefix='archive QA ')
        cls.addClassCleanup(temp.cleanup)
        cls.root = Path(temp.name)
        cls.app = cls.root / 'unpublished input'
        cls.site = cls.app / 'Flight'
        cls.output = cls.root / 'isolated output'
        cls.manifest = cls.app / 'flight-build.json'
        cls.script = cls.root / 'Tools/package.py'
        for name in DOCS | CREDITS | UNITY | {'PLAY.cmd', 'Tools/Preflight/CHECK.cmd', 'Tools/Harbour/HOST.cmd',
                                              'Tools/package.py', 'Art/ShipLOD/metrics.json'}:
            write(cls.root / name, (ROOT / name).read_bytes())
        shutil.copytree(ROOT / 'Art/Locked', cls.root / 'Art/Locked')
        # Genuine near/far exports; non-ship resources and the inert EXE are test fixtures.
        records = {}
        for name in package.expected():
            path = cls.site / name
            if name in {f'hull/{key}.glb' for key in IDS}:
                write(path, (ROOT / 'Art/Shipyard/Web' / path.name).read_bytes())
            elif name.startswith('hull/lod/'):
                write(path, (ROOT / 'Art/ShipLOD/Web' / path.name).read_bytes())
            else:
                write(path, ('fixture: ' + name).encode())
            records[name] = package.sha(path)
        write(cls.manifest, json.dumps(records).encode())
        write(cls.app / 'SolarCutthroats.exe', b'inert fixture, not a player')
        # Point test restore metadata exclusively at private, synthetic notice files.
        cache = cls.root / 'notice-fixtures'
        packages = [{'name': name, 'version': '[8.0.0, 8.0.0]'} for name in RUNTIME]
        spec = {'packageFolders': {str(cache): {}},
                'project': {'frameworks': {'net8.0': {'downloadDependencies': packages}}}}
        write(cls.root / 'Playtest/Host/obj/project.assets.json', json.dumps(spec).encode())
        for name in RUNTIME:
            for file in ('THIRD-PARTY-NOTICES.TXT', 'LICENSE.TXT'):
                write(cache / name.lower() / '8.0.0' / file, b'fixture only')
        for name in ('Saves/Captain-24.json', 'obj/restore.json', 'Flight/private.txt',
                     'Flight/.env', 'bin/output.dll', 'SolarCutthroats.pdb'):
            write(cls.app / name, b'not for publication')

    def cli(self, edition, *args, ok=True):
        result = subprocess.run([sys.executable, '-B', self.script, edition, *args], cwd=self.root,
                                capture_output=True, text=True, timeout=90)
        self.assertEqual(result.returncode == 0, ok, result.stdout + result.stderr)
        return result.stdout + result.stderr

    def verify_zip(self, path, payload):
        with ZipFile(path) as z:
            self.assertEqual(z.namelist(), sorted(payload) + ['SHA256SUMS.txt'])
            self.assertEqual({i.date_time for i in z.infolist()}, {(2000, 1, 1, 0, 0, 0)})
            rows = z.read('SHA256SUMS.txt').decode().splitlines()
            self.assertEqual(rows, [hashlib.sha256(z.read(name)).hexdigest() + '  ' + name
                                    for name in sorted(payload)])
            for doc in DOCS:
                self.assertEqual(z.read(doc), (ROOT / doc).read_bytes())

    def test_staged_flight_layout_integrity_and_rebuild(self):
        args = ('--flight-dir', self.app, '--output', self.output)
        self.cli('Flight', *args)
        target = self.output / 'SolarCutthroats-Flight.zip'
        payload = DOCS | CREDITS | {'CHECK.cmd', 'PLAY.cmd', 'HOST.cmd', 'Builds/Playtest/SolarCutthroats.exe'}
        payload.update('Builds/Playtest/Flight/' + name for name in package.expected())
        payload.update(f'Notices/{name}-8.0.0/{file}' for name in RUNTIME
                       for file in ('THIRD-PARTY-NOTICES.TXT', 'LICENSE.TXT'))
        self.verify_zip(target, payload)
        first = package.sha(target)
        with ZipFile(target) as z:
            self.assertEqual(z.read('CHECK.cmd'), (ROOT / 'Tools/Preflight/CHECK.cmd').read_bytes())
            self.assertEqual(z.read('HOST.cmd'), (ROOT / 'Tools/Harbour/HOST.cmd').read_bytes())
            if os.name == 'nt':
                folder = self.root / 'fresh extraction'
                z.extractall(folder)
                cmd = Path(os.environ['SystemRoot']) / 'System32/cmd.exe'
                run = subprocess.run([cmd, '/d', '/c', r'.\CHECK.cmd', '/here'], cwd=folder,
                                     capture_output=True, text=True, timeout=30)
                self.assertIn(run.returncode, (0, 4), run.stdout + run.stderr)
                self.assertIn('75 Flight files', run.stdout)
                self.assertIn(f'SHA-256: {len(payload)} files match', run.stdout)
        (self.site / 'flight.js').touch()
        self.cli('Flight', *args)
        self.assertEqual(package.sha(target), first)
        self.assertFalse((self.root / 'Builds').exists())

    def test_staged_input_requires_separate_output_argument(self):
        log = self.cli('Flight', '--flight-dir', self.app, ok=False)
        self.assertIn('--output', log)
        self.assertFalse((self.root / 'Builds').exists())

    def test_wrong_restore_metadata_fails_with_republish_instructions(self):
        path = self.root / 'Playtest/Host/obj/project.assets.json'
        spec = json.loads(path.read_bytes())
        spec['project']['frameworks']['net8.0']['downloadDependencies'] = []
        output = self.root / 'wrong restore'
        with replace(path, json.dumps(spec).encode()):
            log = self.cli('Flight', '--flight-dir', self.app, '--output', output, ok=False)
            self.assertIn('self-contained', log)
            self.assertIn('win-x64', log)
            self.assertNotIn('StopIteration', log)
            self.assertFalse(output.exists())

    def test_unity_includes_resources_and_excludes_local_data_and_build_outputs(self):
        for name in ('UserSettings/current.json', 'Library/metadata.txt', 'Assets/obj/build.cs',
                     'Assets/Scripts/BIN/Release/extra.dll', 'Assets/Resources/Saves/Captain-02.json',
                     'Assets/Resources/PlayerData/state.bytes', 'Assets/Captain-05.json',
                     'Assets/keys/secret.txt', 'Assets/.env', 'Assets/obj.meta',
                     'Assets/Resources/credentials.json.meta', 'ProjectSettings/credentials.json',
                     'ProjectSettings/.cache/cache.asset', 'Packages/auth.json'):
            write(self.root / 'Unity' / name, b'not for publication')
        self.cli('Unity', '--output', self.output)
        target = self.output / 'SolarCutthroats-Unity.zip'
        self.verify_zip(target, DOCS | CREDITS | UNITY)
        first = package.sha(target)
        self.cli('Unity', '--output', self.output)
        self.assertEqual(package.sha(target), first)

    def test_both_rejects_incomplete_unity_before_publishing_either_edition(self):
        output = self.root / 'must not publish'
        for part in ('Fleet', 'FleetLOD', 'Heraldry'):
            path = self.root / f'Unity/Assets/Resources/{part}/10.bytes'
            with self.subTest(part=part), replace(path, None):
                log = self.cli('both', '--flight-dir', self.app, '--output', output, ok=False)
                self.assertIn(part + '/10.bytes', log)
                self.assertFalse(output.exists())

    def test_unity_requires_review_of_unknown_types(self):
        path = self.root / 'Unity/Assets/Resources/unreviewed.dll'
        write(path, b'not approved')
        self.addCleanup(path.unlink)
        log = self.cli('Unity', '--output', self.root / 'unreviewed', ok=False)
        self.assertIn('Review before inclusion', log)

    def test_empty_companions_are_rejected_before_publishing(self):
        output = self.root / 'empty input'
        for path in (self.app / 'SolarCutthroats.exe', self.root / 'Tools/Preflight/CHECK.cmd',
                     self.root / 'Tools/Harbour/HOST.cmd', *(self.root / f for f in sorted(DOCS))):
            with self.subTest(path=path), replace(path, b''):
                log = self.cli('Flight', '--flight-dir', self.app, '--output', output, ok=False)
                self.assertIn(path.name, log)
                self.assertFalse(output.exists())

    def test_locked_sources_and_reference_hashes_are_not_optional(self):
        locked = self.root / 'Art/Locked'
        manifest = locked / 'approved.json'
        records = json.loads(manifest.read_bytes())
        ghost = records['24']
        ghost['source'] = 'Broadside-v2'
        output = self.root / 'unapproved'
        with replace(manifest, json.dumps(records).encode()):
            log = self.cli('Unity', '--output', output, ok=False)
            self.assertIn('24', log)
        reference = locked / next(iter(ghost['files']))
        with replace(reference, b'changed concept'):
            log = self.cli('Flight', '--flight-dir', self.app, '--output', output, ok=False)
            self.assertIn(reference.name, log)
        self.assertFalse(output.exists())

    def test_wrong_near_or_distant_mesh_fails_even_with_new_build_manifest(self):
        output = self.root / 'wrong ship'
        for name in ('hull/02.glb', 'hull/lod/24.glb'):
            with self.subTest(name=name), replace(self.site / name, b'wrong ship'):
                digests = json.loads(self.manifest.read_bytes())
                digests[name] = package.sha(self.site / name)
                with replace(self.manifest, json.dumps(digests).encode()):
                    log = self.cli('Flight', '--flight-dir', self.app, '--output', output, ok=False)
                    self.assertIn(name, log)
        for group in ('Fleet', 'FleetLOD', 'Heraldry'):
            name = f'Unity/Assets/Resources/{group}/05.bytes'
            swapped = (self.root / name).with_name('02.bytes').read_bytes()
            with self.subTest(group=group), replace(self.root / name, swapped):
                log = self.cli('Unity', '--output', output, ok=False)
                self.assertIn(name, log)
        self.assertFalse(output.exists())
