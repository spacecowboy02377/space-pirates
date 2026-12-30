"""Run the local Salvos checks only. Requires the existing SDK references, JS deps and Chrome."""
from pathlib import Path
import subprocess
import sys


ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/Salvos'
COMMANDS = (
    ('dotnet', 'build', 'Tests/Salvos/Check.csproj', '-c', 'Release', '--no-restore', '-v:q'),
    ('dotnet', 'Tests/Salvos/bin/Release/net8.0/Check.dll'),
    ('node', 'Tests/Salvos/check.mjs'),
    ('node', 'Tests/Salvos/render.mjs'),
    (sys.executable, '-B', 'Tests/Salvos/pixels.py'),
)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    log = []
    for command in COMMANDS:
        result = subprocess.run(command, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                text=True, encoding='utf-8', errors='replace')
        print(result.stdout, end='', flush=True)
        result.check_returncode()
        log.extend(['$ ' + subprocess.list2cmdline(command), result.stdout.rstrip(), ''])
    (OUT / 'checks.txt').write_text('\n'.join(log), encoding='utf-8')


if __name__ == '__main__':
    main()
