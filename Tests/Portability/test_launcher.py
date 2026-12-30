"""Windows PLAY.cmd controls: no installed game, browser, listener or native player."""
import hashlib
from pathlib import Path
import shutil
import subprocess as sp
import tempfile
import unittest

from stage import CMD, EXE, OUT, ROOT, environment, package

# Never execute a binary selected just by filename or by a self-reported manifest.
MILESTONE = ROOT / 'Builds/Milestones/Flight-03/Builds/Playtest' / EXE
PIN = 'f18e582699ca8749ed16afb08225796be5cd10e272fc2923d2e2cd34377858a3'


class Launcher(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        OUT.mkdir(parents=True, exist_ok=True)
        temp = tempfile.TemporaryDirectory(dir=OUT, prefix='launcher-')
        cls.addClassCleanup(temp.cleanup)
        cls.work = Path(temp.name)
        cls.env = environment(cls.work)
        cls.env['PATH'] = str(CMD.parent)
        cls.control = cls.work / EXE
        shutil.copyfile(MILESTONE, cls.control)
        if package.sha(cls.control) != PIN:
            raise ValueError('Unrecognized Flight-03 control; refusing to run it')
        print('Flight-03 EXE:', PIN, flush=True)

    def setUp(self):
        temp = tempfile.TemporaryDirectory(dir=self.work, prefix='Jeu ! & 海港 ')
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.app = self.root / 'Builds/Playtest'
        self.app.mkdir(parents=True)
        self.exe = self.app / EXE
        self.play = self.root / 'PLAY.cmd'
        shutil.copyfile(ROOT / 'PLAY.cmd', self.play)
        self.saves = self.root / 'Private 漁 ! & saves'
        self.args = ['--no-browser', '--saves', str(self.saves), '--port', '0']
        self.check = 'CHECK.cmd'
        shutil.copyfile(ROOT / 'Tools/Preflight/CHECK.cmd', self.root / self.check)

    def project_layout(self):
        nested = self.root / 'Tools/Preflight/CHECK.cmd'
        nested.parent.mkdir(parents=True)
        (self.root / self.check).rename(nested)
        self.check = r'Tools\Preflight\CHECK.cmd'

    def invoke(self, args=(), *, direct=False, **env):
        # Even a broken launcher cannot find Unity or a valid site in either directory.
        self.assertFalse((self.root / 'Builds/Windows').exists())
        if (self.app / 'Flight/index.html').exists():
            self.assertEqual(package.sha(self.exe), package.sha(CMD))
        cwd = self.work / 'tmp'
        self.assertFalse((cwd / 'Builds').exists())
        command = [self.exe, *args] if direct else (
            f'"{CMD}" /d /v:off /s /c ""{self.play}" {sp.list2cmdline(args)}"')
        result = sp.run(command, cwd=cwd, env=dict(self.env, **env), input=b'\r\n',
                        stdout=sp.PIPE, stderr=sp.STDOUT, timeout=15, creationflags=sp.CREATE_NO_WINDOW)
        text = result.stdout.decode('utf8', 'replace').strip()
        self.assertNotIn('SOLAR CUTTHROATS', text)
        self.assertFalse(self.saves.exists() or (self.app / 'Saves').exists())
        return result.returncode, text

    def recovery(self, result, code):
        rc, out = result
        self.assertEqual(rc, code, out)
        self.assertIn('Extract All', out)
        self.assertIn(self.check, out)
        self.assertIn('writable', out)
        self.assertNotIn('Press any key', out)
        self.assertNotIn('build steps', out)
        return out

    def test_missing_player_from_foreign_cwd(self):
        self.recovery(self.invoke(), 1)
        self.project_layout()
        self.recovery(self.invoke(self.args), 1)

    def test_default_missing_index_has_no_developer_instructions(self):
        shutil.copyfile(self.control, self.exe)
        for args in ((), self.args):
            with self.subTest(args=bool(args)):
                out = self.recovery(self.invoke(args), 1)
                self.assertIn('index.html', out)
                self.assertNotIn('packaging script', out)

    def test_real_host_exits_match_with_site_override_and_blocked_extraction(self):
        shutil.copyfile(self.control, self.exe)
        # Force actual host execution even when the default web directory is missing.
        args = [*self.args, '--site', str(self.root / 'Other 根 ! & site')]
        obstacle = self.root / 'blocked'
        obstacle.write_bytes(b'not a directory')
        for name, code, env in [('missing-index', 1, {}), ('blocked-extraction', 0x800080A0,
                                {'DOTNET_BUNDLE_EXTRACT_BASE_DIR': str(obstacle)})]:
            with self.subTest(name=name):
                if name == 'blocked-extraction':
                    self.project_layout()
                direct, diagnostic = self.invoke(args, direct=True, **env)
                self.assertEqual(direct, code, diagnostic)
                self.assertTrue(diagnostic)
                via = self.invoke(args, **env)
                print(f'{name}: direct={direct:#x} PLAY={via[0]:#x}', flush=True)
                out = self.recovery(via, direct)
                self.assertIn(diagnostic, out, 'PLAY must forward real EXE diagnostics')
                self.assertIn('temp', out.lower())

    def test_success_and_signed_error_in_both_line_endings(self):
        # A harmless local command processor is the success/argument control, not a game.
        shutil.copyfile(CMD, self.exe)
        (self.app / 'Flight').mkdir()
        (self.app / 'Flight/index.html').write_bytes(b'inert')
        lf = self.play.read_bytes().replace(b'\r\n', b'\n')
        for ending, data in [('LF', lf), ('CRLF', lf.replace(b'\n', b'\r\n'))]:
            self.play.write_bytes(data)
            print(ending, 'PLAY.cmd SHA-256:', hashlib.sha256(data).hexdigest(), flush=True)
            with self.subTest(ending=ending):
                args = ['/d', '/c', 'exit']
                self.assertEqual(self.invoke([*args, '0']), (0, ''))
                self.recovery(self.invoke([*args, '-7'], ERRORLEVEL='0'), 0xFFFFFFF9)


if __name__ == '__main__':
    unittest.main(verbosity=2)
