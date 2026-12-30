"""Isolated managed and Flight wind checks. No browser or art load by default."""
import argparse
import os
from pathlib import Path
import subprocess
import sys

root = Path(__file__).resolve().parents[2]
parser = argparse.ArgumentParser(description=__doc__)
scene = parser.add_mutually_exclusive_group()
scene.add_argument('--webgl', action='store_true', help='render and verify a fresh, full Flight scene')
scene.add_argument('--existing', action='store_true', help='check saved before/after PNGs without replacing them')
parser.add_argument('--cpu-probe', action='store_true', help='test one glint in headless SwiftShader without loading art')
options = parser.parse_args()
checks = [
    ['dotnet', 'build', 'Tests/Slipstream/Check.csproj', '-c', 'Release', '--disable-build-servers', '-m:1'],
    ['dotnet', 'Tests/Slipstream/bin/Release/net8.0/Check.dll', 'Tests/Slipstream/obj/trace.jsonl'],
    ['node', 'Tests/Slipstream/flight.mjs'],
    ['node', 'Tests/Slipstream/parity.mjs'],
]
if options.cpu_probe:
    checks.append(['node', 'Tools/Slipstream/render.mjs', '--probe'])
if options.existing:
    checks.append([sys.executable, '-B', 'Tests/Slipstream/frame.py', '--existing'])
elif options.webgl:
    checks.extend([['node', 'Tools/Slipstream/render.mjs'], [sys.executable, '-B', 'Tests/Slipstream/frame.py']])

out = root / 'Evidence/Slipstream'
out.mkdir(exist_ok=True, parents=True)
suffix = ('-cpu' if options.cpu_probe else '') + ('-existing' if options.existing else '-webgl' if options.webgl else '')
env = {**os.environ, 'DOTNET_CLI_TELEMETRY_OPTOUT': '1', 'PYTHONIOENCODING': 'utf-8'}
with (out / f'verification{suffix}.txt').open('w', encoding='utf-8') as log:
    for command in checks:
        print('>', *command, file=log, flush=True)
        result = subprocess.run(command, cwd=root, stderr=subprocess.STDOUT, stdout=subprocess.PIPE,
                                encoding='utf-8', errors='replace', env=env, timeout=120)
        print(result.stdout, end='', flush=True)
        print(result.stdout, file=log)
        if result.returncode:
            sys.exit(result.returncode)
    print('PASS', file=log)
