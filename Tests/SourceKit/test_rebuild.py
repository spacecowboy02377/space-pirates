"""Negative controls for the isolated source-to-asset proof."""
import importlib.util
from pathlib import Path
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('fleetproof', ROOT / 'Tools/FleetProof/rebuild.py')
proof = importlib.util.module_from_spec(spec)
spec.loader.exec_module(proof)


class Assets(unittest.TestCase):
    def test_extra_models_and_effects_are_rebuilt_not_copied(self):
        files = set(proof.recipes(world=True))
        extra = set(proof.outputs(world=True)) - set(proof.outputs())
        self.assertFalse(files & extra)
        self.assertTrue(all(Path(p).suffix == '.py' for p in files - set(proof.recipes())))
        self.assertEqual({p.name for p in (ROOT/'Unity/Assets/Resources/Foley').glob('*.wav')},
                         {Path(p).name for p in extra if p.endswith('.wav')})
        for name in ('Captain','Officer','Crew','Port','Market'):
            self.assertIn('Art/Harbor/Web/'+name+'.glb', extra)
            self.assertIn('Unity/Assets/Resources/Harbor/'+name+'.bytes', extra)

    def test_no_existing_runtime_payload_is_a_recipe(self):
        recipes = set(proof.recipes())
        self.assertTrue(recipes)
        self.assertTrue(set(proof.outputs()).isdisjoint(recipes))
        self.assertFalse(any(Path(p).suffix.lower() in ('.glb','.png','.bytes','.blend','.js') for p in recipes))

    def test_drift_and_missing_files_fail(self):
        with tempfile.TemporaryDirectory() as name:
            root = Path(name)
            src, dest = root/'src',root/'stage'
            src.mkdir(); dest.mkdir()
            (src/'a').write_bytes(b'abc')
            (dest/'a').write_bytes(b'abc')
            report = proof.compare(src, dest, {'a': 'a'})
            self.assertEqual(len(report),1)
            (dest/'a').write_bytes(b'abd')
            with self.assertRaisesRegex(ValueError, 'a'):
                proof.compare(src, dest, {'a': 'a'})
            (dest/'a').unlink()
            with self.assertRaisesRegex(ValueError, 'a'):
                proof.compare(src, dest, {'a': 'a'})

    def test_distinct_renderer_mappings(self):
        table = proof.outputs()
        for code in proof.CODES:
            for folder in ('Fleet','FleetLOD','Heraldry'):
                p=f'Unity/Assets/Resources/{folder}/{code}.bytes'
                self.assertEqual(table[p],p)
            self.assertEqual(table[f'Unity/Assets/Resources/HullPortraits/{code}.png'],
                             f'Art/HullPortraits/{code}-broadside.png')
            self.assertIn(f'Art/Shipyard/Web/{code}.glb',table)
            self.assertIn(f'Art/ShipLOD/Web/{code}.glb',table)
            self.assertIn(f'Art/Heraldry/{code}/{code}.glb',table)
        self.assertIn('Playtest/src/crests.js',table)


if __name__=='__main__':
    unittest.main()
