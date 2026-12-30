"""Offline contract tests. Use disposable copies, never edit the actual QA captures."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

import make
import verify


class SourceSelection(unittest.TestCase):
    def test_a_changed_movie_is_rejected_before_decode_without_updating_proof(self):
        with TemporaryDirectory(dir=Path(__file__).parent) as tmp:
            folder = Path(tmp)
            closed = verify.ROOT / 'Evidence/ReviewReel'
            sheet = folder / 'Contact.jpg'
            sheet.write_bytes((closed / sheet.name).read_bytes())
            stamp = sheet.stat().st_mtime_ns
            movie = folder / verify.MOVIE
            movie.write_bytes((closed / movie.name).read_bytes())
            (folder / 'shots.json').write_bytes((closed / 'shots.json').read_bytes())
            (folder / 'SHA256SUMS').write_text(''.join(
                f'{verify.digest(folder / name)}  {name}\n' for name in (movie.name, 'shots.json', sheet.name)))
            with movie.open('ab') as changed:
                changed.write(b'!')
            with self.assertRaisesRegex(ValueError, 'digest'):
                verify.verify(folder)
            self.assertEqual(stamp, sheet.stat().st_mtime_ns)

    def test_study_labels_and_proof_ranges_are_binding(self):
        edit = make.edit_list()
        total = sum(s['frames'] for s in edit['shots'])
        with TemporaryDirectory(dir=Path(__file__).parent) as tmp:
            folder = Path(tmp)
            make.snapshot(verify.ROOT, folder, edit['sha256'])
            refs = make.render_shots(edit, folder)
            self.assertTrue(all(p.is_relative_to(folder / 'Sources') for s in refs for p in s['sources']))
            self.assertEqual(len(verify.check_sources(edit, total, folder)), 16)
            fx = next(s for s in edit['shots'] if s['kind'] == 'fx')
            for key, wrong, error in [('label', 'Animation test', 'label'),
                                      ('source_frame', 9999, 'trim'),
                                      ('samples', [fx['frames']], 'sample')]:
                old, fx[key] = fx[key], wrong
                with self.subTest(key=key), self.assertRaisesRegex(ValueError, error):
                    verify.check_sources(edit, total, folder)
                fx[key] = old

    def test_qa_replacement_cannot_change_render_input_or_proof(self):
        edit = make.edit_list()
        self.assertEqual(edit.get('source_root'), 'Sources', 'Edit still points at the mutable QA tree')
        cutting = 'Evidence/BridgeDeck/release/05-Cutting.png'
        original = (verify.ROOT / cutting).read_bytes()
        replacement = (verify.ROOT / 'Evidence/BridgeDeck/release/09-Intercept.png').read_bytes()
        self.assertNotEqual(original, replacement)
        with TemporaryDirectory(dir=Path(__file__).parent) as tmp:
            project, cut = Path(tmp) / 'project', Path(tmp) / 'cut'
            live = project / cutting
            live.parent.mkdir(parents=True)
            live.write_bytes(original)
            cut.mkdir()
            picks = {cutting: edit['sha256'][cutting]}
            make.snapshot(project, cut, picks)
            live.write_bytes(replacement)
            inputs = verify.private_sources(cut, picks)
            self.assertEqual(inputs[cutting].read_bytes(), original)
            self.assertFalse(inputs[cutting].samefile(live))
            with self.assertRaises(FileExistsError):
                make.snapshot(project, cut, picks)
            with self.assertRaisesRegex(ValueError, 'changed'):
                other = Path(tmp) / 'new'
                other.mkdir()
                make.snapshot(project, other, picks)
            inputs[cutting].chmod(0o644)
            inputs[cutting].write_bytes(replacement)
            inputs[cutting].chmod(0o444)
            with self.assertRaisesRegex(ValueError, 'drifted'):
                verify.private_sources(cut, picks)


if __name__ == '__main__':
    unittest.main()
