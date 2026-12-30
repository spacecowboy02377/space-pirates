"""Exercise the shipped CMD, never PLAY.cmd. Run with python -B on Windows."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
CHECK = ROOT / 'Tools/Preflight/CHECK.cmd'
EXTRACT = ROOT / 'Evidence/Builds/Check-D'
HERE = Path(__file__).resolve().parent
LOD = {f'hull/lod/{name}.glb' for name in ('02', '05', '10', '24')}
MANUAL = 'Docs/Stations.html'
sys.path.insert(0, str(ROOT / 'Tools'))
from package import expected


def check(folder, tool=CHECK, args='/here', env=None):
    cmd = Path(os.environ['SystemRoot']) / 'System32/cmd.exe'
    command = f'"{cmd}" /d /v:off /s /c ""{tool}" {args}"'
    result = subprocess.run(command, cwd=folder, input=b'\r\n', env=env,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=30)
    return result.returncode, result.stdout.decode('ascii', 'replace')


@unittest.skipUnless(os.name == 'nt', 'Windows player only')
class Preflight(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(dir=HERE, prefix="Crew's [test] ! & ")
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.app = self.root / 'Builds/Playtest'
        self.site = self.app / 'Flight'

    def flight(self, legacy=False):
        shutil.copyfile(ROOT / 'PLAY.cmd', self.root / 'PLAY.cmd')
        self.assets = expected() - LOD if legacy else expected()
        if not legacy:
            (self.root / 'Docs').mkdir()
            shutil.copyfile(ROOT / MANUAL, self.root / MANUAL)
            shutil.copyfile(CHECK, self.root / 'CHECK.cmd')
        for name in self.assets:
            resource = self.site / name
            resource.parent.mkdir(exist_ok=True, parents=True)
            resource.write_bytes(b'fixture')
        (self.app / 'SolarCutthroats.exe').write_bytes(b'MZ fixture')

    def checksums(self):
        names = ['PLAY.cmd', 'Builds/Playtest/SolarCutthroats.exe']
        names += ['Builds/Playtest/Flight/' + name for name in sorted(self.assets)]
        if self.assets & LOD:
            names.extend(['CHECK.cmd', MANUAL])
        rows = [hashlib.sha256((self.root / name).read_bytes()).hexdigest() + '  ' + name
                for name in names]
        target = self.root / 'SHA256SUMS.txt'
        target.write_text('\n'.join(rows) + '\n', encoding='ascii')
        return target

    @unittest.skipUnless((EXTRACT / 'SHA256SUMS.txt').is_file(), 'Check-D not extracted')
    def test_real_extracted_archive_read_only(self):
        # Run in place without copying anything to the extraction or enumerating its directories.
        count = len((EXTRACT / 'SHA256SUMS.txt').read_text().splitlines())
        code, out = check(EXTRACT)
        self.assertIn(code, (0, 4), out)
        self.assertIn(f'SHA-256: {count} files match', out)

    def test_optional_standalone_host_is_checked_without_running_it(self):
        self.flight()
        launcher = self.root / 'HOST.cmd'
        shutil.copyfile(ROOT / 'Tools/Harbour/HOST.cmd', launcher)
        sums = self.checksums()
        with sums.open('a', encoding='ascii') as f:
            f.write(hashlib.sha256(launcher.read_bytes()).hexdigest() + '  HOST.cmd\n')
        code, out = check(self.root)
        self.assertIn(code, (0, 4), out)
        self.assertIn('files match SHA256SUMS.txt', out)
        launcher.write_bytes(b'changed fixture')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('SHA-256 mismatch: HOST.cmd', out)

    def test_original_milestones_remain_readable(self):
        for version in ('02', '03'):
            with self.subTest(version=version):
                folder = ROOT / 'Builds/Milestones' / ('Flight-' + version)
                if not (folder / 'PLAY.cmd').is_file():
                    self.skipTest('No local Flight-' + version)
                code, out = check(folder)
                self.assertIn(code, (0, 4), out)
                self.assertIn('71 Flight files', out)
                self.assertIn('No SHA256SUMS.txt' if version == '02' else 'SHA-256: 84 files match', out)
                self.assertNotIn('Press any key', out)

    def test_both_launcher_line_endings_and_manifest_binding(self):
        self.flight()
        launch = self.root / 'PLAY.cmd'
        for source in (ROOT / 'PLAY.cmd', EXTRACT / 'PLAY.cmd'):
            if not source.is_file():
                self.skipTest('No historical Check-D launcher')
            lf = source.read_bytes().replace(b'\r\n', b'\n')
            for eol in (b'\n', b'\r\n'):
                with self.subTest(source=source, eol=eol):
                    launch.write_bytes(lf.replace(b'\n', eol))
                    self.checksums()
                    code, out = check(self.root)
                    self.assertIn(code, (0, 4), out)
                    self.assertIn('files match', out)
        # An allowed current launcher is still wrong for the previous manifest.
        shutil.copyfile(ROOT / 'PLAY.cmd', launch)
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('SHA-256 mismatch: PLAY.cmd', out)

    def test_legacy_manifest_with_separate_checker_still_checks_every_asset(self):
        self.flight(legacy=True)
        manifest = self.checksums()
        tool = self.root / 'CHECK.cmd'
        shutil.copyfile(CHECK, tool)
        code, out = check(ROOT, tool, '')
        self.assertIn(code, (0, 4), out)
        self.assertIn('71 Flight files', out)
        self.assertIn(f'SHA-256: {len(manifest.read_text().splitlines())} files match', out)
        (self.site / 'hull/24.glb').write_bytes(b'changed')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('SHA-256 mismatch: Builds/Playtest/Flight/hull/24.glb', out)

    def test_historical_manifest_may_also_cover_the_checker_but_not_partial_lod(self):
        self.flight(legacy=True)
        manifest = self.checksums()
        shutil.copyfile(CHECK, self.root / 'CHECK.cmd')
        with manifest.open('a', encoding='ascii') as f:
            f.write(hashlib.sha256(CHECK.read_bytes()).hexdigest() + '  CHECK.cmd\n')
        code, out = check(self.root)
        self.assertIn(code, (0, 4), out)
        self.assertIn('71 Flight files', out)
        self.assertIn('files match', out)
        (self.site / 'hull/lod').mkdir()
        (self.site / 'hull/lod/02.glb').write_bytes(b'incomplete upgrade')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('hull/lod/24.glb', out)

    def test_current_manifest_cannot_drop_distant_ships_checker_or_manual(self):
        self.flight()
        target = self.checksums()
        rows = target.read_bytes().splitlines(keepends=True)
        for missing in ('hull/lod/02.glb', 'hull/lod/', 'CHECK.cmd', MANUAL):
            with self.subTest(missing=missing):
                target.write_bytes(b''.join(row for row in rows if missing.encode() not in row))
                code, out = check(self.root)
                self.assertEqual(code, 2, out)
                self.assertIn('Incomplete SHA256SUMS.txt', out)
                self.assertIn(missing, out)

    def test_new_files_are_hashed_and_missing_entire_lod_folder_is_not_legacy(self):
        self.flight()
        self.checksums()
        for name in [MANUAL, 'CHECK.cmd', 'Builds/Playtest/Flight/hull/lod/10.glb']:
            (self.root / name).write_bytes(b'changed')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('75 Flight files', out)
        for name in [MANUAL, 'CHECK.cmd', 'Builds/Playtest/Flight/hull/lod/10.glb']:
            self.assertIn('SHA-256 mismatch: ' + name, out)
        shutil.rmtree(self.site / 'hull/lod')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        for name in LOD:
            self.assertIn(name, out)

    def test_player_guides_are_verified_not_treated_as_unknown_files(self):
        self.flight()
        manifest = self.checksums()
        guides = ('Docs/Shipyard.html', 'Docs/Damage-control.html', 'Docs/Private-match.html', 'Docs/First-voyage.html', 'Docs/Notices.txt', 'Docs/Fire-control.html', 'Docs/Handbook.html')
        with manifest.open('a', encoding='ascii') as stream:
            for name in guides:
                shutil.copyfile(ROOT / name, self.root / name)
                stream.write(hashlib.sha256((self.root / name).read_bytes()).hexdigest() + '  ' + name + '\n')
        code, out = check(self.root)
        self.assertIn(code, (0, 4), out)
        (self.root / guides[-1]).write_bytes(b'changed')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('SHA-256 mismatch: ' + guides[-1], out)

    def test_missing_distant_ship_without_manifest(self):
        self.flight()
        (self.site / 'hull/lod/05.glb').unlink()
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('hull/lod/05.glb', out)

    def test_integrity_includes_checker_and_player_in_new_zip(self):
        self.flight()
        manifest = self.checksums()
        # Exercise the next release's root-level checker, including its own manifest row.
        tool = self.root / CHECK.name
        def snapshot():
            return {item.relative_to(self.root): (item.stat().st_size, item.stat().st_mtime_ns)
                    for item in self.root.rglob('*')}

        before = snapshot()
        code, out = check(ROOT, tool, '')
        self.assertEqual(snapshot(), before)
        self.assertIn(code, (0, 4), out)
        self.assertIn(f'SHA-256: {len(manifest.read_text().splitlines())} files match', out)
        (self.app / 'SolarCutthroats.exe').write_bytes(b'MZ altered')
        (self.site / 'surface/Moon.png').write_bytes(b'changed')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('SHA-256 mismatch: Builds/Playtest/Flight/surface/Moon.png', out)
        self.assertIn('SHA-256 mismatch: Builds/Playtest/SolarCutthroats.exe', out)

    def test_rejects_partial_unreadable_and_duplicate_checksum_lists(self):
        self.flight()
        target = self.checksums()
        raw = target.read_bytes()
        rows = raw.splitlines(keepends=True)
        for label, data in [('truncated', b''.join(rows[1:])), ('duplicate', raw + rows[-1]),
                            ('empty', b''), ('garbage', raw + b'no sha here')]:
            with self.subTest(label):
                target.write_bytes(data)
                code, out = check(self.root)
                self.assertEqual(code, 2, out)
                self.assertIn('SHA256SUMS.txt', out)

    def test_manifest_cannot_choose_arbitrary_reads(self):
        self.flight()
        target = self.checksums()
        with target.open('a') as f:
            for unsafe in ['../outside', 'Builds/Playtest/Saves/untouched.json',
                           'D:/not-an-asset', 'PLAY.cmd:stream', 'extra.txt', '//invalid/share/path']:
                f.write('0' * 64 + '  ' + unsafe + '\n')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('Invalid SHA256SUMS.txt', out)
        self.assertNotIn('outside', out)
        self.assertNotIn('untouched', out)

    def test_redirected_folder_is_not_traversed_even_for_valid_files(self):
        self.flight()
        self.checksums()
        # Both sides of this temporary directory junction contain only our fixtures.
        cards = self.site / 'cards'
        cards.rename(self.root / 'other')
        cmd = Path(os.environ['SystemRoot']) / 'System32/cmd.exe'
        subprocess.run([cmd, '/d', '/c', 'mklink', '/J', 'Builds\\Playtest\\Flight\\cards', 'other'],
                       cwd=self.root, check=True, capture_output=True)
        try:
            self.assertTrue(cards.samefile(self.root / 'other'))
            code, out = check(self.root)
            self.assertEqual(code, 2, out)
            self.assertIn('cards/02.jpg', out)
            self.assertNotIn('files match', out)
        finally:
            cards.rmdir()

    def test_missing_launcher_and_empty_player(self):
        self.flight()
        (self.root / 'PLAY.cmd').unlink()
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('PLAY.cmd', out)
        shutil.copyfile(ROOT / 'PLAY.cmd', self.root / 'PLAY.cmd')
        (self.app / 'SolarCutthroats.exe').write_bytes(b'')
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('Builds/Playtest/SolarCutthroats.exe', out)

    def test_missing_flight_tree_has_short_recovery_instructions(self):
        self.flight()
        shutil.rmtree(self.site)
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertLessEqual(len(out.splitlines()), 20, out)
        self.assertIn(f'{len(expected())} Flight files', out)
        self.assertIn('Extract All', out)

    def test_nested_tool_without_manifest(self):
        self.flight()
        tool = self.root / 'Tools/Preflight' / CHECK.name
        tool.parent.mkdir(parents=True)
        shutil.copyfile(CHECK, tool)
        code, out = check(ROOT, tool, '')
        self.assertIn(code, (0, 4), out)
        self.assertIn(f'{len(expected())} Flight files', out)
        self.assertIn('No SHA256SUMS.txt', out)
        self.assertIn('PLAY.cmd', out)

    def test_missing_or_empty_data_even_without_checksums(self):
        self.flight()
        damaged = ['hull/24.glb', 'hull/Market.glb', 'hull/cabin.json', 'cards/10.jpg',
                   'fx/flare.wav', 'surface/gold_M.png', 'index.html', 'pcm.js',
                   'fonts/cinzel.woff2', 'licenses/three.txt', 'flight.js', 'style.css']
        for i, name in enumerate(damaged):
            item = self.site / name
            if i % 2:
                item.write_bytes(b'')
            else:
                item.unlink()
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        for name in damaged:
            self.assertIn(name, out)
        self.assertNotIn('Double-click PLAY.cmd', out)

    def test_invalid_launcher_is_not_executed(self):
        self.flight()
        marker = self.root / 'bad-launch'
        (self.root / 'PLAY.cmd').write_bytes(b'@echo must never run>bad-launch\r\n')
        code, out = check(self.root)
        self.assertFalse(marker.exists())
        self.assertEqual(code, 2, out)
        self.assertIn('PLAY.cmd', out)

    def browser_roots(self):
        env = os.environ.copy()
        for key in ['ProgramFiles', 'ProgramFiles(x86)', 'ProgramW6432', 'LOCALAPPDATA']:
            env[key] = str(self.root / 'BrowserTest')
        return env

    def test_browser_hint_and_local_address_without_launching(self):
        self.flight()
        env = self.browser_roots()
        code, out = check(self.root, env=env)
        self.assertEqual(code, 4, out)
        self.assertIn('standard locations', out)
        self.assertNotIn('WebGL 2 supported', out)
        for name in ['Microsoft/Edge/Application/msedge.exe', 'Google/Chrome/Application/chrome.exe']:
            path = Path(env['LOCALAPPDATA']) / name
            path.parent.mkdir(parents=True)
            path.write_bytes(b'browser metadata test')
        code, out = check(self.root, env=env)
        self.assertEqual(code, 0, out)
        for hint in ['Edge, Chrome', 'Double-click PLAY.cmd', '127.0.0.1', 'WebGL 2',
                     'not tested', 'index.html', 'console open']:
            self.assertIn(hint, out)

    def windows(self):
        binary = self.root / 'Builds/Windows/SolarCutthroats.exe'
        binary.parent.mkdir(parents=True)
        binary.write_bytes(b'MZ native fixture')
        return binary.parent

    def test_unity_source_archive_is_not_a_broken_player(self):
        info = self.root / 'Unity/ProjectSettings/ProjectVersion.txt'
        info.parent.mkdir(parents=True)
        info.write_bytes(b'not a player')
        (self.root / 'SHA256SUMS.txt').write_bytes(b'not a flight archive')
        code, out = check(self.root)
        self.assertEqual(code, 3, out)
        self.assertIn('Unity source', out)
        self.assertIn('Flight ZIP', out)
        self.assertNotIn('Missing', out)

    def test_native_only_requires_its_own_runtime_not_a_browser(self):
        shutil.copyfile(ROOT / 'PLAY.cmd', self.root / 'PLAY.cmd')
        win = self.windows()
        data = win / 'SolarCutthroats_Data'
        data.mkdir()
        for file in [win / 'UnityPlayer.dll', data / 'globalgamemanagers', data / 'boot.config']:
            file.write_bytes(b'fixture')
        code, out = check(self.root, env=self.browser_roots())
        self.assertEqual(code, 0, out)
        self.assertIn('native Unity', out)
        self.assertNotIn('WebGL', out)

    def test_incomplete_native_build_shadows_working_flight(self):
        self.flight()
        self.checksums()
        self.windows()
        code, out = check(self.root)
        self.assertEqual(code, 2, out)
        self.assertIn('PLAY.cmd selects native Unity first', out)
        self.assertIn('UnityPlayer.dll', out)
        self.assertIn('SolarCutthroats_Data', out)
        self.assertIn('Builds/Playtest/SolarCutthroats.exe', out)
        self.assertIn('files match', out)
        self.assertNotIn('Double-click PLAY.cmd', out)

    def test_portable_double_click_from_unrelated_working_directory(self):
        self.site.mkdir(parents=True)
        shutil.copyfile(ROOT / 'PLAY.cmd', self.root / 'PLAY.cmd')
        self.assertTrue(CHECK.is_file(), 'No double-click diagnostic in the package')
        bundled = self.root / CHECK.name
        shutil.copyfile(CHECK, bundled)
        code, out = check(ROOT, bundled, '')
        self.assertEqual(code, 2, out)
        self.assertIn('Builds/Playtest/SolarCutthroats.exe', out)
        self.assertIn('Extract All', out)
        self.assertIn('Press any key', out)


if __name__ == '__main__':
    unittest.main(verbosity=2)
