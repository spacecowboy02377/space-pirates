"""Run with python -B -m unittest discover -s Tests/Notices -v (offline)."""
import unittest
from pathlib import Path
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
NOTICE = ROOT / 'Docs/Notices.txt'
ZIP = ROOT / 'Builds/SolarCutthroats-Flight.zip'


class ReleaseTests(unittest.TestCase):
    def test_component_grants_are_exact_and_mandatory(self):
        from notice import EXTERNAL, attributed
        from check import grant_holds
        from unittest.mock import patch
        components=['fflate 0.8.2', 'mapbox/earcut 2.2.4 port']
        doc=NOTICE.read_bytes()
        self.assertEqual(grant_holds(doc, components), [])
        self.assertTrue(grant_holds(b'', []), 'Runtime licence required even without JS add-ons')
        self.assertTrue(grant_holds(doc, ['not-reviewed']))
        for name, (label, url, digest) in EXTERNAL.items():
            with self.subTest(grant=name):
                body=attributed(name)
                self.assertIn(label.encode(),doc)
                self.assertIn(url.encode(),doc)
                self.assertEqual(doc.count(body),1)
                self.assertTrue(grant_holds(doc.replace(body,b''),components))
                with patch.object(Path,'read_bytes',return_value=body+b'changed'):
                    with self.assertRaisesRegex(ValueError, 'licence'):
                        attributed(name)

    def test_actual_notices_and_shared_font_terms(self):
        self.assertTrue(NOTICE.is_file(), 'Missing distributable Docs/Notices.txt')
        text = NOTICE.read_bytes()
        with ZipFile(ZIP) as archive:
            for name in archive.namelist():
                if name.endswith(('/licenses/three.txt', '/LICENSE.TXT')):
                    self.assertIn(archive.read(name), text, name)
                elif '/licenses/' in name and name.endswith('.txt'):
                    head, separator, terms = archive.read(name).partition(b'-----')
                    self.assertTrue(separator, name)
                    self.assertIn(head.splitlines()[0], text, name)
                    self.assertEqual(text.count(separator + terms), 1, name)
        for word in ('Stöckli', 'Robert Simmon', 'Joshua Stevens', 'Miguel Román',
                     'Ernie Wright', 'Noah Petro', 'Arizona State University', 'LOLA'):
            self.assertIn(word, text.decode('utf-8'))
        for excluded in ('playwright', 'esbuild', 'dotnet-deb-tool', 'chromium authors'):
            self.assertNotIn(excluded, text.decode('utf-8').lower())


class AuditTests(unittest.TestCase):
    def test_release_is_not_the_newer_web_stage(self):
        from check import bundle
        with ZipFile(ZIP) as archive:
            js = archive.read('Builds/Playtest/Flight/flight.js')
            self.assertEqual(bundle(js)['additional_components'], [])
        stage = ROOT / 'Evidence/Builds/Stage-K/Flight/flight.js'
        if stage.exists():
            self.assertEqual(bundle(stage.read_bytes())['additional_components'],
                             ['fflate 0.8.2', 'mapbox/earcut 2.2.4 port'])
        with self.assertRaisesRegex(ValueError, 'renderer'):
            bundle(js.replace(b'three/build/three.core.js:', b''))

    def test_embedded_runtime_cannot_be_replaced_by_restore_metadata(self):
        from managed import inspect_exe
        with ZipFile(ZIP) as archive:
            exe = archive.read('Builds/Playtest/SolarCutthroats.exe')
        evidence = inspect_exe(exe)
        self.assertEqual(evidence['matched_package_files'], 309)
        self.assertEqual(evidence['icon_frames'], 0)
        # Simulate a restore/version mismatch without editing or starting the file.
        bad = exe.replace(b'"version": "8.0.34"', b'"version": "8.0.99"')
        self.assertNotEqual(exe, bad)
        with self.assertRaisesRegex(ValueError, 'framework'):
            inspect_exe(bad)

    def test_offline_guide_carries_its_own_attributed_font_terms(self):
        from check import guide, npm_sources
        page = ROOT / 'Docs/First-voyage.html'
        if not page.is_file():
            self.skipTest('No separate First voyage guide')
        data = page.read_bytes()
        copies = npm_sources()[1]
        self.assertEqual(len(guide(data, copies)['fonts']), 3)
        with self.assertRaisesRegex(ValueError, 'licence'):
            guide(data.replace(b'Copyright 2017 The Barlow', b'Altered 2017 The Barlow'), copies)

    def test_unlisted_or_unsigned_material_fails_archive_check(self):
        from io import BytesIO
        from check import inventory
        zip_bytes = BytesIO()
        with ZipFile(zip_bytes, 'w') as z:
            z.writestr('extra.js', b'')
            z.writestr('SHA256SUMS.txt', b'')
        with ZipFile(zip_bytes) as z, self.assertRaisesRegex(ValueError, 'inventory'):
            inventory(z)

    def test_missing_or_modified_copies_do_not_pass(self):
        from check import verify_copies
        expected = {'fonts/cinzel.woff2': 'correct'}
        for actual in ({}, {'fonts/cinzel.woff2': 'changed'}):
            with self.assertRaisesRegex(ValueError, 'cinzel'):
                verify_copies(expected, actual)


if __name__ == '__main__':
    unittest.main()
