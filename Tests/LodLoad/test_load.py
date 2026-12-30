"""Offline contracts. Run from the project: python -B -m unittest discover -s Tests/LodLoad -v"""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Art/ShipLOD'
RESOURCES = ROOT / 'Unity/Assets/Resources'
HULLS = json.loads((ART / 'metrics.json').read_text(encoding='utf-8'))['hulls']


class FleetTest(unittest.TestCase):
    def test_resources(self):
        self.assertEqual(set(HULLS), {'02', '05', '10', '24'})
        for code, spec in HULLS.items():
            with self.subTest(code=code):
                staged = RESOURCES / 'FleetLOD' / (code + '.bytes')
                self.assertTrue(staged.is_file(), f'Not staged: {staged}')
                self.assertEqual(staged.read_bytes(), (ART / 'Fleet' / staged.name).read_bytes())
                for tier, folder in [('near', 'Fleet'), ('far', 'FleetLOD')]:
                    raw = (RESOURCES / folder / staged.name).read_bytes()
                    self.assertEqual(hashlib.sha256(raw).hexdigest(), spec[tier]['scf2_sha256'])

    def test_managed_loader(self):
        # Use Shipyard's original entry point and doubles without writing to its directory.
        sdk = subprocess.check_output(['dotnet', '--list-sdks'], text=True).splitlines()[-1]
        version, home = sdk.rstrip(']').split(' [')
        csc = Path(home) / version / 'Roslyn/bincore/csc.dll'
        framework = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319'
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp:
            env = dict(os.environ, TMP=tmp, TEMP=tmp, TMPDIR=tmp, DOTNET_CLI_TELEMETRY_OPTOUT='1')
            def run(main, *extra_sources):
                exe = Path(tmp) / (main + '.exe')
                subprocess.run(['dotnet', csc, '-nologo', '-noconfig', '-nostdlib', '-langversion:9',
                                *['-r:' + str(framework / (name + '.dll')) for name in ('mscorlib', 'System', 'System.Core')],
                                '-main:' + main, '-out:' + str(exe), ROOT / 'Art/Shipyard/Tests/LoaderContract.cs',
                                ROOT / 'Unity/Assets/Scripts/Art/FleetMesh.cs', *extra_sources],
                               cwd=tmp, env=env, check=True)
                return subprocess.check_output([exe], cwd=ROOT, env=env, text=True).splitlines()

            self.assertEqual(len(run('Solar.LoaderContract')), len(HULLS))
            rows = run('LodLoad', Path(__file__).with_name('Contract.cs'))
            actual = {code: list(map(int, counts)) for code, *counts in (line.split() for line in rows)}
            expected = {code: [spec['far'][key] for key in ('draws', 'triangles', 'vertices')]
                        for code, spec in HULLS.items()}
            self.assertEqual(actual, expected)
