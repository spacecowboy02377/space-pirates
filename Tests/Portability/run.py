"""Windows Flight portability audit, from project root: python -B Tests/Portability/run.py"""
import argparse
from contextlib import contextmanager
import ctypes
from ctypes import wintypes
import json
from pathlib import Path
import socket
import subprocess as sp
import tempfile
import time
from urllib.request import build_opener, ProxyHandler

import psutil
from websockets.sync.client import connect
from stage import CMD, EXE, HERE, OUT, environment, package, publish
from exitcode import compare

PORT = 39484
ADDR = ('127.0.0.1', PORT)
URL = f'http://127.0.0.1:{PORT}'
http = build_opener(ProxyHandler({}))


def free():
    with socket.socket() as s:
        s.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        s.bind(ADDR)


def bridge():
    return connect(f'ws://127.0.0.1:{PORT}/flight', origin=URL, proxy=None, open_timeout=5,
                   close_timeout=4, ping_interval=None)


def command(ws, msg, match):
    ws.send(json.dumps(msg))
    deadline = time.monotonic() + 8
    while time.monotonic() < deadline:
        frame = json.loads(ws.recv(timeout=4))
        if match(frame):
            return frame
    raise AssertionError((msg, frame['status'], frame['notice']))


def start(ws, design=5, raid=False):
    frame = command(ws, dict(op='start', mode='solo', name='Mara', crew=4, design=design, raid=raid),
                    lambda f: f['world'] or f['status'])
    if not frame['world']:
        raise AssertionError(frame['status'])
    return frame


def purchase(ws):
    first = start(ws)
    command(ws, dict(op='press', key='dock'), lambda f: f['world']['ships'][0]['docked'])
    command(ws, dict(op='press', key='market'), lambda f: f['ui']['room'] == 5)
    command(ws, dict(op='move', z=1), lambda f: f['world']['people'][0]['z'] >= 2)
    spent = command(ws, dict(op='press', key='buy:4'), lambda f: f['world']['people'][0]['kit'] == 1)
    before, after = [f['world']['people'][0]['credits'] for f in (first, spent)]
    assert before == 250 and after == 165 and not spent['status'], (before, after, spent['status'])
    return {'before': before, 'after': after, 'kit': spent['world']['people'][0]['kit']}


@contextmanager
def absent(path):
    moved = path.with_name(path.name + '.held')
    path.rename(moved)
    try:
        yield
    finally:
        moved.rename(path)


@contextmanager
def held_lease(path):
    # A separate process holds a Windows deny-share lease; no second listener is started.
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    create = kernel.CreateFileW
    create.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, wintypes.LPVOID,
                       wintypes.DWORD, wintypes.DWORD, wintypes.HANDLE]
    create.restype = wintypes.HANDLE
    kernel.CloseHandle.argtypes = [wintypes.HANDLE]
    kernel.CloseHandle.restype = wintypes.BOOL
    handle = create(str(path), 0xC0000000, 0, None, 1, 0x80, None)
    if handle == wintypes.HANDLE(-1).value:
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        yield
    finally:
        if not kernel.CloseHandle(handle):
            raise ctypes.WinError(ctypes.get_last_error())
        path.unlink()


class Audit:
    def __init__(self, work, root, info):
        assert work.parent == OUT and root.parent == work and work.resolve() == work and root.resolve() == root
        self.env = environment(work)
        self.work, self.root, self.info = work, root, info
        self.app = root / 'Builds/Playtest'
        self.exe = self.app / EXE
        self.site = self.app / 'Flight'
        self.saves = work / 'Capitaine 漁 帳簿'
        self.cwd = work / 'Ailleurs 別'
        self.cwd.mkdir(exist_ok=True)
        self.data = {'build': info, 'root': root.name, 'saves': self.saves.name, 'cwd': self.cwd.name,
                     'port': PORT, 'host': [], 'checks': {}, 'browser': {}}
        self.env.update(PATH=str(CMD.parent), DOTNET_ROOT=str(work / 'empty'), DOTNET_ROOT_X64=str(work / 'empty'))
        self.args = ['--no-browser', '--saves', str(self.saves), '--port', str(PORT)]
        self.play = f'"{CMD}" /d /v:off /s /c ""{root / "PLAY.cmd"}" --no-browser --saves "{self.saves}" --port {PORT}"'
        assert not (root / 'Builds/Windows').exists() and self.saves.is_absolute()
        assert package.sha(root / 'PLAY.cmd') == info['sha256']['PLAY.cmd']

    def preflight(self, name, expected):
        r = sp.run([CMD, '/d', '/c', r'.\CHECK.cmd', '/here'], input=b'\r\n', cwd=self.root, env=self.env,
                   stdout=sp.PIPE, stderr=sp.STDOUT, timeout=45)
        out = r.stdout.decode('utf8', 'replace').strip()
        self.data['checks'][name] = {'exit': r.returncode, 'output': out}
        print(name, r.returncode, out, flush=True)
        assert r.returncode == expected
        if expected == 0:
            assert f"SHA-256: {self.info['archiveFilesChecked']} files match" in out

    @contextmanager
    def process(self, name, via_cmd=True, env=None):
        free()
        record = {'test': name, 'via': 'PLAY.cmd' if via_cmd else EXE, 'exclusiveBindBefore': True}
        self.data['host'].append(record)
        commandline = self.play if via_cmd else [self.exe, *self.args]
        with (self.work / (name + '.log')).open('w+b') as log:
            p = sp.Popen(commandline, cwd=self.cwd, env=env or self.env, stdin=sp.PIPE, stdout=log, stderr=sp.STDOUT,
                         creationflags=sp.CREATE_NO_WINDOW)
            p.stdin.write(b'\r\n'); p.stdin.close()
            try:
                yield p, record
            finally:
                if p.poll() is None:
                    if via_cmd:
                        for child in psutil.Process(p.pid).children():
                            if Path(child.exe()) == self.exe and child.cmdline()[1:] == self.args:
                                child.terminate()
                                child.wait(timeout=10)
                    if p.poll() is None:
                        try:
                            p.wait(timeout=2 if via_cmd else 0)
                        except sp.TimeoutExpired:
                            p.terminate(); p.wait(timeout=10)
                log.seek(0)
                output = log.read().decode('utf8', 'replace').strip().replace(str(self.work), '<work>')
                record.update(exit=p.returncode, output=output)
                print(name, p.returncode, output[:900], flush=True)
                free()
                record['exclusiveBindAfter'] = True

    def expected_failure(self, name, env=None):
        with self.process(name, env=env) as (p, detail):
            p.wait(timeout=15)
            detail['signedExit'] = p.returncode - 2**32 if p.returncode >= 2**31 else p.returncode
        detail['pause'] = 'Press any key' in detail['output']
        assert 'SOLAR CUTTHROATS' not in detail['output']
        compare(self, detail, env or self.env, free)

    @contextmanager
    def running(self, name, via_cmd):
        with self.process(name, via_cmd) as (p, detail):
            deadline = time.monotonic() + 25
            while p.poll() is None and time.monotonic() < deadline:
                owners = [c.pid for c in psutil.net_connections(kind='tcp4') if c.laddr == ADDR and c.status == 'LISTEN']
                if owners:
                    break
                try:
                    p.wait(timeout=.12)
                except sp.TimeoutExpired:
                    continue
            else:
                raise AssertionError('No private listener: ' + name)
            pid, = owners
            host = psutil.Process(pid)
            assert (host.ppid() == p.pid if via_cmd else pid == p.pid) and Path(host.exe()) == self.exe
            assert host.cmdline()[1:] == self.args, host.cmdline()
            assert package.sha(self.exe) == self.info['sha256']['exe']
            with http.open(URL + '/', timeout=4) as r:
                assert r.status == 200 and r.read() == (self.site / 'index.html').read_bytes()
            runtime_files = [p.name for p in (self.work / 'native').rglob('*.dll')]
            assert runtime_files, 'missing native libraries in private bundle cache'
            detail.update(verifiedChildAndArguments=True, indexMatches=True, nativeExtraction=runtime_files, stoppedByHarness=True)
            print('verified private host:', name, flush=True)
            yield

    def browser(self, mode):
        # Chromium receives only an isolated TEMP/LOCALAPPDATA and a new Playwright profile.
        result = sp.run(['node', HERE / 'browser.mjs', mode, self.work], env=environment(self.work), cwd=self.cwd,
                        stdout=sp.PIPE, stderr=sp.STDOUT, timeout=150)
        print(result.stdout.decode('utf8', 'replace'), flush=True)
        result.check_returncode()
        self.data['browser'][mode] = json.loads((self.work / (mode + '.json')).read_bytes())

    def launch_failures(self):
        self.preflight('intact', 0)
        with absent(self.exe):
            self.expected_failure('missing-exe'); self.preflight('no-exe', 2)
        with absent(self.site / 'index.html'):
            self.expected_failure('missing-index'); self.preflight('no-index', 2)
        block = self.work / 'not-a-directory'
        block.write_bytes(b'private bundle extraction obstacle')
        self.expected_failure('blocked-extraction', dict(self.env, DOTNET_BUNDLE_EXTRACT_BASE_DIR=str(block)))

    def faults(self):
        self.launch_failures()
        with absent(self.site / 'flight.js'):
            self.preflight('no-js', 2)
            with self.running('no-script', False):
                self.browser('missing')
        self.preflight('restored', 0)

    def play_and_resume(self):
        self.saves.mkdir()
        (self.saves / 'Captain-24.json.lock').mkdir()
        corrupt = [self.saves / ('Captain-10.json' + suffix) for suffix in ('', '.bak')]
        for path in corrupt:
            path.write_bytes(b'{truncated')
        with self.running('foreign-cwd', True):
            self.browser('webgl')
            with bridge() as first:
                self.data['purchase'] = purchase(first)
                command(first, dict(op='pause'), lambda f: f['paused'])
                self.browser('errors')
                assert not (self.saves / 'Captain-02.json.lock').exists()
                with bridge() as retry:
                    f = start(retry, 2)
                    self.data['afterBrowserExit'] = {'reacquiredDesign': f['world']['ships'][0]['design'],
                                                     'pinnedHostAlive': True}
                    assert self.data['afterBrowserExit']['reacquiredDesign'] == 2
            assert all(p.read_bytes() == b'{truncated' for p in corrupt)
            self.data['invalidPairUntouched'] = True
            assert not (self.saves / 'Captain-05.json.lock').exists()
        bank = self.saves / 'Captain-05.json'
        backup = bank.with_suffix('.json.bak')
        before = [p.read_bytes() for p in (bank, backup)]
        assert [json.loads(b)['credits'] for b in before] == [165, 250]
        with self.running('relaunch-direct', False):
            with held_lease(self.saves / 'Captain-05.json.lock'), bridge() as second:
                collision = command(second, dict(op='start', mode='solo', design=5, name='Mara', crew=4),
                                    lambda f: f['world'] or f['status'])
                assert not collision['world'] and 'already in use' in collision['status']
                self.data['crossProcessLease'] = collision['status']
            self.browser('resume')
            assert not (self.saves / 'Captain-05.json.lock').exists()
            with bridge() as again:
                f = start(again, raid=True)
                h = f['world']['people'][0]
                assert h['kit'] == 1 and h['credits'] == 165
                self.data['raidAfterFreeSail'] = {'kit': h['kit'], 'credits': h['credits']}
            assert [p.read_bytes() for p in (bank, backup)] == before
            bank.write_bytes(b'{damaged')
            with bridge() as recovered:
                f = start(recovered)
                assert 'backup' in f['notice'].lower() and bank.read_bytes() == before[1]
                self.data['backupRecovery'] = f['notice']
        assert not any((d / 'Saves').exists() for d in (self.app, self.cwd, self.root))
        self.data['onlyExplicitSaves'] = True
        self.preflight('post-play', 0)

    def run(self):
        self.faults()
        self.play_and_resume()
        free()
        (OUT / 'audit.json').write_text(json.dumps(self.data, ensure_ascii=False, indent=2), encoding='utf8')
        print('PASS: portability checks completed; inspect evidence for UX findings.')


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--failures-only', action='store_true', help='Run CHECK and startup failures only; no game session or browser')
    args = cli.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    free()
    with tempfile.TemporaryDirectory(prefix='w-', dir=OUT) as temp:
        work = Path(temp)
        root, info = publish(work, environment(work))
        audit = Audit(work, root, info)
        if args.failures_only:
            audit.launch_failures()
            audit.preflight('restored', 0)
            assert not audit.saves.exists() and not (audit.app / 'Saves').exists()
            (OUT / 'launcher.json').write_text(json.dumps(audit.data, ensure_ascii=False, indent=2), encoding='utf8')
            print('PASS: packaged launcher and checker failure controls; no game session or browser.')
        else:
            audit.run()
    free()
