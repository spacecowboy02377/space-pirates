"""Match a Flight 04.4 menu to its ZIP without playing a voyage. Optional private console start/stop."""
import argparse
from hashlib import sha256
from pathlib import Path
import socket
import subprocess
from urllib.request import build_opener, ProxyHandler, HTTPRedirectHandler
from uuid import uuid4
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
ZIP = ROOT/'Builds/Milestones/Flight-04-4.zip'
FOLDER = ZIP.with_suffix('')
PROGRAM = 'Builds/Playtest/SolarCutthroats.exe'
FLIGHT = 'Builds/Playtest/Flight/'


class LocalOnly(HTTPRedirectHandler):
    def redirect_request(self, *args):
        raise RuntimeError('Unexpected redirect from localhost')


def operator():
    # No credentials on the command line, even for a disposable test match.
    with socket.socket() as probe:
        probe.bind(('127.0.0.1', 0))
        port = probe.getsockname()[1]
    code = uuid4().hex
    result = subprocess.run(['cmd.exe', '/d', '/c', r'.\HOST-04-4.cmd'], cwd=ROOT,
                            input=f'127.0.0.1\n{port}\nF\n{code}\n\n', capture_output=True,
                            encoding='utf-8', errors='replace', timeout=20)
    assert code not in result.stdout + result.stderr
    assert result.returncode == 0 and not result.stderr.strip()
    assert f'FREE SAIL   /   Listening on 127.0.0.1:{port}   /   32 player seats' in result.stdout
    assert 'Harbour closed.' in result.stdout
    with socket.socket() as probe:
        probe.bind(('127.0.0.1', port))
    print('PASS HOST-04-4.cmd: local-only setup, no code echo, 32 seats, Enter stops, port released')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('port', type=int, help='local player menu port, not the TCP match port')
    parser.add_argument('--operator', action='store_true', help='also start and stop a separate empty match on loopback')
    args = parser.parse_args()
    assert 1024 <= args.port <= 65535
    client = build_opener(ProxyHandler({}), LocalOnly())
    with ZipFile(ZIP) as z:
        for f in ('PLAY.cmd', 'HOST.cmd', PROGRAM):
            assert (FOLDER/f).read_bytes() == z.read(f), f
        for name in ('index.html', 'flight.js', 'style.css', 'pcm.js', 'hull/02.glb', 'hull/05.glb', 'hull/10.glb', 'hull/24.glb'):
            route = '' if name == 'index.html' else name
            item = z.read(FLIGHT + name)
            assert item == (FOLDER/FLIGHT/name).read_bytes(), name
            with client.open(f'http://127.0.0.1:{args.port}/{route}', timeout=12) as reply:
                assert reply.status == 200 and reply.read(len(item)+1) == item, name
            print('PASS', name, len(item), sha256(item).hexdigest())
    if args.operator:
        operator()


if __name__ == '__main__':
    main()
