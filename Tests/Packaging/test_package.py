"""Release packaging contracts. Operates on disposable data, never game saves."""
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / 'Tools'))
import package

FLEET = ('02', '05', '10', '24')
LOD = {f'hull/lod/{number}.glb' for number in FLEET}


class Release(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(dir=HERE, prefix='release test ')
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.app = self.root / 'Builds/Playtest'
        self.site = self.app / 'Flight'
        self.site.mkdir(parents=True)
        self.data = self.site / 'index.html'
        self.data.write_bytes(b'<title>Test fixture</title>')
        self.manifest = self.app / 'flight-build.json'
        self.manifest.write_text(json.dumps({'index.html': package.sha(self.data)}))

    def test_release_requires_all_original_and_all_four_distant_ships(self):
        required = package.expected()
        self.assertEqual({n for n in required if n.startswith('hull/lod/')}, LOD)
        self.assertEqual(len(required - LOD), 71)
        self.assertTrue({f'hull/{n}.glb' for n in FLEET} <= required)
        for missing in [LOD, {'hull/05.glb'}, *({n} for n in LOD)]:
            with self.subTest(missing=missing):
                self.manifest.write_text(json.dumps(dict.fromkeys(sorted(required - missing), '0' * 64)))
                with self.assertRaisesRegex(ValueError, 'Unexpected or missing resources'):
                    package.flight_assets(self.app)

    def test_corrupt_build_records_cannot_authorise_empty_or_ambiguous_assets(self):
        self.data.write_bytes(b'')
        digest = package.sha(self.data)
        self.manifest.write_text(json.dumps({'index.html': digest}))
        with self.assertRaisesRegex(ValueError, 'index.html'):
            package.flight_assets(self.app, required={'index.html'})
        self.data.write_bytes(b'not empty')
        self.manifest.write_text('{"index.html":"stale", "index.html":"' + package.sha(self.data) + '"}')
        with self.assertRaisesRegex(ValueError, 'duplicate|Duplicate'):
            package.flight_assets(self.app, required={'index.html'})
        self.manifest.write_text('["index.html"]')
        with self.assertRaises(ValueError):
            package.flight_assets(self.app, required={'index.html'})

    def test_package_rejects_unpublished_or_modified_client(self):
        self.assertEqual(package.flight_assets(self.app, required={'index.html'}), [self.data])
        self.data.write_bytes(b'changed')
        with self.assertRaises(ValueError):
            package.flight_assets(self.app, required={'index.html'})
        self.manifest.unlink()
        with self.assertRaises(ValueError):
            package.flight_assets(self.app, required={'index.html'})

    def test_manifest_cannot_escape_site_or_silently_include_saves(self):
        extra = self.app / 'Saves'
        extra.mkdir()
        save = extra / 'Captain-24.json'
        save.write_bytes(b'{}')
        for path in ['../Saves/Captain-24.json', 'Saves/Captain-24.json', '../index.html', 'D:/game/other']:
            self.manifest.write_text(json.dumps({path:package.sha(save)}))
            with self.assertRaises(ValueError):
                package.flight_assets(self.app, required={'index.html'})

    def test_zip_checksum_and_rebuild(self):
        f = self.root / 'trial.zip'
        files = {'Flight/index.html': self.data}
        package.archive(f, files)
        first = package.sha(f)
        with ZipFile(f) as z:
            self.assertEqual(set(z.namelist()), {'Flight/index.html', 'SHA256SUMS.txt'})
            self.assertEqual(z.read('Flight/index.html'), self.data.read_bytes())
            self.assertEqual(z.read('SHA256SUMS.txt').decode().split()[0], hashlib.sha256(self.data.read_bytes()).hexdigest())
        package.archive(f, files)
        self.assertEqual(package.sha(f), first)

    def test_no_unsigned_path_aliases(self):
        for name in ['../outer', '/root.txt', 'a/../b', 'c:bad', 'a\\b', 'SHA256SUMS.txt']:
            with self.assertRaises(ValueError):
                package.archive(self.root / 'bad.zip', {name:self.data})

    def test_failed_build_leaves_existing_release_and_unrelated_partial_alone(self):
        target = self.root / 'existing.zip'
        partial = self.root / 'existing.partial'
        target.write_bytes(b'previous release')
        partial.write_bytes(b'another job')
        before = set(self.root.iterdir())
        with self.assertRaises(FileNotFoundError):
            package.archive(target, {'missing': self.root / 'missing'})
        self.assertEqual(target.read_bytes(), b'previous release')
        self.assertEqual(set(self.root.iterdir()), before)
        self.assertEqual(partial.read_bytes(), b'another job')
