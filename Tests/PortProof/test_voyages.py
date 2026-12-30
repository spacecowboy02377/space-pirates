"""Receipt controls: mutations of a real run, never synthetic performance data."""
import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from owned import environment
from voyages import audit


class Isolation(unittest.TestCase):
    def test_windows_directories(self):
        with TemporaryDirectory(dir=Path(__file__).parent) as job:
            root = Path(job).resolve()
            env = environment(root)
            for key in ('TEMP','HOME','USERPROFILE','LOCALAPPDATA','APPDATA','DOTNET_BUNDLE_EXTRACT_BASE_DIR'):
                location = Path(env[key])
                self.assertTrue(location.is_dir() and location.resolve().is_relative_to(root), key)
            for key, part in (('LOCALAPPDATA','Local'), ('APPDATA','Roaming')):
                self.assertEqual(Path(env[key]), Path(env['USERPROFILE'])/'AppData'/part)


@unittest.skipUnless(os.environ.get('VOYAGE_FRAMES'), 'Set VOYAGE_FRAMES to a full voyages.py --private Frames directory')
class Checks(unittest.TestCase):
    def setUp(self):
        self.folder = Path(os.environ['VOYAGE_FRAMES'])

    def test_read_only(self):
        data = audit(self.folder, True)
        self.assertEqual(4, len(data['stats']))
        self.assertEqual(7, len(data['private']))
        self.assertGreaterEqual(len(data['files']), 28)

    def test_unfinished(self):
        with TemporaryDirectory(dir=self.folder.parent) as work:
            with self.assertRaises(FileNotFoundError):
                audit(Path(work), True)

    def test_corrupt_copy(self):
        # No links to originals. Missing images must also fail after restoring the receipts.
        import json
        from shutil import copyfile
        with TemporaryDirectory(dir=self.folder.parent) as work:
            root = Path(work)
            for name in ('Flight-High','Private','Prize'):
                copyfile(self.folder/(name+'.json'), root/(name+'.json'))
            for name, key in [('Flight-High','stats'), ('Private','results'), ('Prize','trials')]:
                path = root/(name+'.json')
                good = path.read_bytes()
                bad = json.loads(good)
                bad[key].pop()
                path.write_text(json.dumps(bad), encoding='utf-8')
                with self.assertRaises(ValueError):
                    audit(root, True)
                path.write_bytes(good)
            with self.assertRaises(FileNotFoundError):
                audit(root, True)
