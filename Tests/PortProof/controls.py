"""Negative controls: only an incomplete private mirror of a real Flight executable is used."""
import argparse
from contextlib import contextmanager
import json
from pathlib import Path
import socket
import subprocess
import sys
import tempfile

from run import ADDRESS, HERE, ROOT, OUT, snapshot


def failure(stage, expected, launched):
    result = subprocess.run([sys.executable, '-B', HERE / 'run.py', f'--stage={stage}'], cwd=ROOT,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', timeout=390)
    assert result.returncode == 1 and expected in result.stdout, f'missing diagnostic: {expected}\n{result.stdout}'
    path = Path(result.stdout.splitlines()[-1])
    report = json.loads(path.read_bytes())
    assert not report['ok'] and expected in report['error']
    assert bool(report['hosts']) == launched and report['cleaned']
    for host in report['hosts']:
        assert host['portReleased'] and host['exit'] is not None
    print(f'PASS rejected: {expected} ({path.parent.name}/report.json)', flush=True)


def exclusive():
    sock = socket.socket()
    sock.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
    sock.bind(ADDRESS)
    return sock


@contextmanager
def missing(path):
    # Keep each negative case independent, including the otherwise intact busy-port case.
    held = path.with_suffix(path.suffix + '.held')
    path.rename(held)
    try:
        yield
    finally:
        held.rename(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--stage', type=Path, required=True)
    parser.add_argument('--browser', action='store_true', help='also remove Earth.png during a real WebGL launch')
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    with exclusive():
        pass
    with tempfile.TemporaryDirectory(prefix='faults-', dir=OUT) as temp:
        fixture = Path(temp) / 'stage'
        snapshot(args.stage, fixture)
        site = fixture / 'Flight'
        if args.browser:
            with missing(site / 'surface/Earth.png'):
                failure(fixture, 'HTTP 404 /surface/Earth.png', True)
        with missing(site / 'flight.js'):
            failure(fixture, 'HTTP 404 /flight.js', True)
        with missing(site / 'index.html'):
            failure(fixture, 'Cannot find Flight/index.html', True)
        with exclusive() as sentinel:
            sentinel.listen()
            failure(fixture, '39494 is occupied', False)
            sentinel.setblocking(False)
            try:
                connection, _ = sentinel.accept()
            except BlockingIOError:
                pass
            else:
                connection.close()
                raise AssertionError('probe contacted an unowned listener')
    with exclusive():
        print('PASS missing resource, startup exit, occupied-port refusal; port free')


if __name__ == '__main__':
    if not __debug__:
        raise SystemExit('Run controls without Python optimization')
    main()
