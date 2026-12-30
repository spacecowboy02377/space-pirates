"""Windows command-line contracts. The only builder available in each fixture is a stub."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parents[1] / 'Tools/UnityReady'
LICENSE_ERROR = 'No valid Unity Editor license found. Please activate your license.'
LOG = 'Evidence/Builds/Unity.log'


class UnityReady(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory(prefix='project with spaces ', dir=HERE)
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        for name in ('READY.cmd', 'ready.py'):
            self.assertTrue((SOURCE / name).is_file(), f'Missing developer entry point: {name}')
            dest = self.root / 'Tools/UnityReady' / name
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(SOURCE / name, dest)
        self.write('Tools/Build-Unity.cmd', '@echo off\necho called>called.txt\nexit /b 1\n')
        self.editor = self.write('local editor/Unity.exe')

    def write(self, name, data='fixture'):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data.encode('utf-8') if isinstance(data, str) else data)
        return path

    def run_ready(self, *args, editor=None, from_tool=False):
        cmd = Path(os.environ['SystemRoot']) / 'System32/cmd.exe'
        cwd = self.root / 'Tools/UnityReady' if from_tool else self.root
        launcher = r'.\READY.cmd' if from_tool else r'.\Tools\UnityReady\READY.cmd'
        result = subprocess.run([cmd, '/d', '/v:off', '/c', launcher, *args],
                                cwd=cwd, env=dict(os.environ, UNITY_EDITOR=str(editor or self.editor)),
                                input='\n', stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                text=True, errors='replace', timeout=15)
        self.assertNotIn('Traceback', result.stdout)
        return result.returncode, result.stdout

    def project(self):
        self.write('Unity/ProjectSettings/ProjectVersion.txt', 'm_EditorVersion: 2022.3.57f1\n')
        self.write('Unity/Packages/manifest.json', '''{"dependencies": {
            "com.unity.render-pipelines.high-definition":"14.0.11",
            "com.unity.mathematics":"1.2.6", "com.unity.burst":"1.8.19"}}''')
        for name in ('BuildGame', 'RenderAssets', 'RenderChecks', 'SurfaceImporter'):
            self.write(f'Unity/Assets/Editor/{name}.cs')
        for source in ('Client/Flight', 'Rendering/LightRig', 'Rendering/Finish'):
            self.write(f'Unity/Assets/Scripts/{source}.cs')
        self.write('Unity/Assets/Resources/OrbitalHaze.shader')
        surface = 'Unity/Assets/Resources/Surface/'
        for name in ('Sky.hdr', 'Earth.png', 'Night.png', 'Moon.png', 'Clouds.png'):
            self.write(surface + name)
        for family in ('metal', 'glass', 'cloth', 'wood', 'gold', 'rock'):
            for suffix in ('', '_M', '_N'):
                self.write(f'{surface}{family}{suffix}.png')
        module = self.editor.parent / 'Data/PlaybackEngines/WindowsStandaloneSupport/Variations/win64_player_nondevelopment_mono'
        self.write(module / 'Data/Managed/UnityEngine.CoreModule.dll')
        return self.write(module / 'UnityPlayer.dll')

    def test_sources_and_module_are_not_a_build_or_live_license_check(self):
        self.project()
        self.write(LOG, LICENSE_ERROR)
        code, out = self.run_ready()
        self.assertEqual(code, 0, out)
        for text in ('2022.3.57f1', '14.0.11', 'Windows x64 Mono', 'Previous build',
                     'not a live', 'No compile', 'launch test'):
            self.assertIn(text, out)
        self.assertFalse((self.root / 'called.txt').exists())

    def test_project_only_works_without_an_editor_and_cannot_be_combined_with_build(self):
        self.project()
        self.editor.unlink()
        self.write(LOG, LICENSE_ERROR)
        code, out = self.run_ready('--project-only', from_tool=True)
        self.assertEqual(code, 0, out)
        self.assertIn('Editor and module NOT checked', out)
        self.assertIn('Previous build', out)
        self.assertIn('14.0.11', out)
        code, out = self.run_ready('--project-only', '--build')
        self.assertNotEqual(code, 0)
        self.assertIn('usage', out)
        self.assertFalse((self.root / 'called.txt').exists())

    def test_linked_log_is_not_read_or_overwritten(self):
        self.project()
        log = self.write(LOG, LICENSE_ERROR)
        os.link(log, self.root / 'fixture-link')
        for args in ([], ['--build']):
            code, out = self.run_ready(*args)
            self.assertNotEqual(code, 0)
            self.assertIn('unlinked', out)
            self.assertNotIn('Previous build', out)
            self.assertFalse((self.root / 'called.txt').exists())

    def test_missing_editor_and_incomplete_module_have_distinct_recovery(self):
        self.project().unlink()
        for editor, message in [(self.root / 'missing/Unity.exe', 'UNITY_EDITOR'),
                                (self.editor, 'Windows x64 Mono'),
                                (self.root / 'not-an-editor.exe', 'UNITY_EDITOR')]:
            with self.subTest(editor=editor):
                code, out = self.run_ready(editor=editor)
                self.assertNotEqual(code, 0)
                self.assertIn(message, out)
                self.assertNotIn('Previous build', out)

    def test_missing_shader_bad_manifest_or_project_mismatch_stops_preflight(self):
        for name, data, clue in [('Unity/Assets/Resources/OrbitalHaze.shader', '', 'OrbitalHaze'),
                                 ('Unity/Packages/manifest.json', '{', 'manifest.json'),
                                 ('Unity/Packages/manifest.json', '{"dependencies":{}}', '14.0.11'),
                                 ('Unity/ProjectSettings/ProjectVersion.txt', 'm_EditorVersion: 6000.0.0f1', '2022.3.57f1'),
                                 ('Tools/Build-Unity.cmd', '', 'Build-Unity.cmd')]:
            with self.subTest(name=name, clue=clue):
                self.project()
                self.write(name, data)
                code, out = self.run_ready()
                self.assertNotEqual(code, 0)
                self.assertIn(clue, out)

    def test_previous_or_partial_folder_blocks_check_and_build_without_moving_it(self):
        self.project()
        old = self.write('Builds/Windows/SolarCutthroats.exe', b'previous batch')
        for args in ([], ['--build']):
            code, out = self.run_ready(*args)
            self.assertNotEqual(code, 0)
            self.assertIn('PLAY.cmd', out)
            self.assertIn('move', out.lower())
            self.assertEqual(old.read_bytes(), b'previous batch')
            self.assertFalse((self.root / 'called.txt').exists())
        old.unlink()
        self.write('Builds/Windows/data/user-file.txt')
        code, out = self.run_ready('--build')
        self.assertNotEqual(code, 0)
        self.assertIn('Builds', out)
        self.assertFalse((self.root / 'called.txt').exists())

    def test_only_exact_opt_in_with_all_prerequisites_can_call_builder(self):
        module = self.project()
        for args in [('--b',), ('--build', '--build'), ('--build', '--anything'), ('--BUILD',)]:
            code, out = self.run_ready(*args)
            self.assertNotEqual(code, 0)
            self.assertFalse((self.root / 'called.txt').exists())
        module.unlink()
        code, out = self.run_ready('--build')
        self.assertNotEqual(code, 0)
        self.assertIn('Windows x64 Mono', out)
        self.assertFalse((self.root / 'called.txt').exists())
        self.assertFalse((self.root / 'Builds').exists())

    def test_opt_in_invokes_builder_and_reports_fresh_license_error_not_raw_output(self):
        self.project()
        self.write(LOG, 'previous unrelated run')
        self.write('Tools/Build-Unity.cmd', '@echo off\necho called>called.txt\necho hidden-stdout\n'
                   f'echo {LICENSE_ERROR}>Evidence\\Builds\\Unity.log\nexit /b 1\n')
        code, out = self.run_ready('--build')
        self.assertTrue((self.root / 'called.txt').is_file(), out)
        self.assertNotEqual(code, 0)
        self.assertIn('Unity Hub', out)
        self.assertIn('license', out)
        self.assertNotIn('hidden-stdout', out)
        self.assertNotIn('Previous build', out)
        self.assertNotIn('Verified', out)
        self.assertFalse((self.root / 'Builds/Windows').exists())

    def native_stub(self, exit_code=0, new_log=True):
        self.project()
        self.write(LOG, LICENSE_ERROR)
        self.write('Tools/Build-Unity.cmd', '@echo off\necho called>called.txt\n'
                   'python -I -B -S fixture.py\nif errorlevel 1 exit /b 99\n'
                   f'exit /b {exit_code}\n')
        self.write('fixture.py', 'import shutil\nfrom pathlib import Path\n'
                   'shutil.copytree("staged", "Builds/Windows", dirs_exist_ok=True)\n' +
                   ('Path("Evidence/Builds/Unity.log").write_text("unrelated fixture message")\n' if new_log else ''))
        # Header-only fixtures: no code, no executable game or real Editor involved.
        for name, flags in [('SolarCutthroats.exe', 2), ('UnityPlayer.dll', 0x2002)]:
            data = bytearray(256)
            data[:2] = b'MZ'
            data[60] = 128
            data[128:134] = b'PE\0\0\x64\x86'
            data[150:152] = flags.to_bytes(2, 'little')
            data[152:154] = b'\x0b\x02'
            self.write('staged/' + name, data)
        for name in ('globalgamemanagers', 'boot.config', 'Managed/Assembly-CSharp.dll'):
            self.write('staged/SolarCutthroats_Data/' + name)
        self.write('staged/MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll')

    def test_new_native_output_and_changed_log_required_even_after_previous_license_failure(self):
        self.native_stub()
        code, out = self.run_ready('--build', from_tool=True)
        self.assertEqual(code, 0, out)
        self.assertIn('Verified new', out)
        self.assertIn('SolarCutthroats.exe', out)
        self.assertIn('NOT launch-tested', out)
        self.assertNotIn('Previous build', out)
        self.assertTrue((self.root / 'Builds/Windows/SolarCutthroats.exe').is_file())
        (self.root / 'called.txt').unlink()
        code, out = self.run_ready('--build')
        self.assertNotEqual(code, 0)
        self.assertNotIn('Verified new', out)
        self.assertFalse((self.root / 'called.txt').exists())

    def test_unchanged_log_does_not_blame_historical_license_or_certify_output(self):
        self.native_stub(new_log=False)
        code, out = self.run_ready('--build')
        self.assertNotEqual(code, 0)
        self.assertIn('fresh Unity.log', out)
        self.assertNotIn('Unity Hub', out)
        self.assertNotIn('Verified new', out)
        self.assertFalse((self.root / 'Builds/Windows').exists())

    def test_failed_command_cannot_publish_even_a_complete_looking_player(self):
        self.native_stub(exit_code=7)
        code, out = self.run_ready('--build')
        self.assertNotEqual(code, 0)
        self.assertIn('exit 7', out)
        self.assertNotIn('Verified new', out)
        self.assertFalse((self.root / 'Builds/Windows').exists())
        self.assertEqual(len(list(self.root.glob('Evidence/UnityReady/failed-*/Windows/SolarCutthroats.exe'))), 1)

    def test_builder_cannot_replace_the_reserved_directory_with_an_old_player(self):
        self.native_stub()
        self.write('fixture.py', '''from pathlib import Path
out = Path('Builds/Windows')
out.rename('reserved')
Path('staged').rename(out)
Path('Evidence/Builds/Unity.log').write_text('fixture message')
''')
        code, out = self.run_ready('--build')
        self.assertNotEqual(code, 0)
        self.assertIn('folder changed', out)
        self.assertNotIn('Verified new', out)
        self.assertTrue((self.root / 'Builds/Windows/SolarCutthroats.exe').is_file())

    def test_zero_exit_without_any_output_is_not_a_build(self):
        self.project()
        self.write(LOG, LICENSE_ERROR)
        self.write('Tools/Build-Unity.cmd', '@echo off\necho fixture>Evidence\\Builds\\Unity.log\nexit /b 0\n')
        code, out = self.run_ready('--build')
        self.assertNotEqual(code, 0)
        self.assertIn('SolarCutthroats.exe', out)
        self.assertNotIn('Verified new', out)
        self.assertFalse((self.root / 'Builds/Windows').exists())

    def test_zero_exit_with_missing_empty_or_invalid_player_is_not_a_pass(self):
        for name, data in [('SolarCutthroats_Data/Managed/Assembly-CSharp.dll', b''),
                           ('SolarCutthroats.exe', b'not a PE'), ('UnityPlayer.dll', b'MZ'),
                           ('SolarCutthroats_Data/globalgamemanagers', None)]:
            with self.subTest(name=name):
                self.native_stub()
                path = self.root / 'staged' / name
                if data is None:
                    path.unlink()
                else:
                    path.write_bytes(data)
                code, out = self.run_ready('--build')
                self.assertNotEqual(code, 0)
                self.assertNotIn('Verified new', out)
                self.assertIn(path.name, out)
                self.assertFalse((self.root / 'Builds/Windows').exists())

    def test_double_click_explains_past_failure_without_running_or_writing(self):
        self.write(LOG, 'do-not-print-this\n' + LICENSE_ERROR + '\nother-private-text\n')
        before = {p: p.read_bytes() for p in self.root.rglob('*') if p.is_file()}
        code, out = self.run_ready(from_tool=True)
        self.assertNotEqual(code, 0)  # Project / module deliberately absent.
        self.assertIn('Previous build', out)
        self.assertIn('Unity Hub', out)
        self.assertIn('license', out)
        self.assertIn('not a live', out)
        self.assertIn('--build', out)
        self.assertNotIn('do-not-print-this', out)
        self.assertNotIn('other-private-text', out)
        self.assertEqual(before, {p: p.read_bytes() for p in self.root.rglob('*') if p.is_file()})
        self.assertFalse((self.root / 'Builds').exists())


if __name__ == '__main__':
    unittest.main()
