"""Offline contracts only. Never spawn the Editor or a player."""
import contextlib
import io
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Tools/PlayerSmoke'))
import run as smoke


class Launch(unittest.TestCase):
    def test_explicit_opt_in(self):
        for args in ([], ['--solar-player'], ['--solar-player-smoke=no'],
                     ['--solar-player-smoke', '--solar-player-smoke']):
            with self.subTest(args=args), contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as error:
                smoke.options(args)
            self.assertNotEqual(error.exception.code, 0)
        self.assertTrue(smoke.options(['--solar-player-smoke']).editor)

    def test_copy_only_project_inputs(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp:
            source, stage = Path(tmp) / 'Unity', Path(tmp) / 'stage'
            stage.mkdir()
            for name in ('Assets', 'Packages', 'ProjectSettings', 'Library', 'UserSettings'):
                folder = source / name
                folder.mkdir(parents=True)
                (folder / 'note').write_text('original')
            smoke.copy_project(source, stage)
            project = stage / 'Project'
            self.assertEqual({p.name for p in project.iterdir()}, {'Assets', 'Packages', 'ProjectSettings'})
            self.assertTrue((stage / '.solar-player-smoke').is_file())
            (project / 'Assets/note').write_text('change only the copy')
            self.assertEqual((source / 'Assets/note').read_text(), 'original')
            with self.assertRaises(FileExistsError):
                smoke.copy_project(source, stage)

    def test_no_launch_on_invalid_settings(self):
        with patch('subprocess.run') as launch, self.assertRaises(FileNotFoundError):
            smoke.run(Path(__file__).parent / 'missing/Unity.exe')
        launch.assert_not_called()

    def test_failed_build_keeps_evidence_and_cannot_launch_player(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp:
            root = Path(tmp)
            for name in ('Assets', 'Packages', 'ProjectSettings'):
                (root / 'Unity' / name).mkdir(parents=True)
            editor = root / 'Unity.exe'
            editor.touch()
            with patch.object(smoke, 'ROOT', root), patch.object(smoke, 'OUTPUT', root), \
                    patch('subprocess.run', side_effect=subprocess.TimeoutExpired('build', 1)) as child, \
                    contextlib.redirect_stdout(io.StringIO()), self.assertRaises(subprocess.TimeoutExpired):
                smoke.run(editor)
            child.assert_called_once()
            evidence, = root.glob('run-*')
            self.assertFalse(list(evidence.glob('work-*')))
            self.assertFalse((evidence / 'summary.json').exists())

    def test_isolated_visible_player(self):
        stage = ROOT / 'Tests/PlayerSmoke/example run/work'
        build, play = smoke.commands(Path('Unity.exe'), stage)
        self.assertEqual(build[build.index('-projectPath') + 1], stage / 'Project')
        self.assertIn('Solar.SmokePlayer.Build', build)
        self.assertEqual(play[0], stage / 'Player/SolarProbe.exe')
        for command in (build, play):
            self.assertEqual(command.count('--solar-player-smoke'), 1)
            self.assertEqual(command[command.index('-logFile') + 1].parent, stage.parent)
            self.assertNotIn('-nographics', command)
        self.assertNotIn('-batchmode', play)
        self.assertNotIn('-quit', play)


if __name__ == '__main__':
    unittest.main()
