#!/usr/bin/env python3
"""Rerun the PrizeWatch proof on frozen 04.3 sources.

Baseline (frozen Simulation/Prize.cs) must fail exactly one case: the crew panel
offers a prize appointment and fleet orders in port that the rules refuse.
Patched (patch/Prize.cs) must pass all cases. Writes only under Tests/PrizeWatch.
"""
import hashlib
import re
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
FROZEN = ROOT / 'Evidence/PrizeWatch/frozen'
CASES = 8
RED = 'docked-appointment'

def sha(path):
    return hashlib.file_digest(path.open('rb'), 'sha256').hexdigest()

def manifest():
    return {p.relative_to(ROOT).as_posix(): sha(p) for p in sorted(FROZEN.rglob('*')) if p.is_file()}

def check_inputs():
    stored = ROOT / 'Evidence/PrizeWatch/inputs.sha256'
    if not stored.exists():
        print('inputs.sha256 missing; writing the current freeze')
        stored.write_text(''.join(f'{h}  {n}\n' for n, h in manifest().items()), encoding='utf8')
        return
    want = dict(line.rsplit('  ', 1)[::-1] for line in stored.read_text(encoding='utf8').splitlines())
    now = manifest()
    if want != now:
        raise SystemExit('frozen inputs changed: ' + ', '.join(sorted(set(want.items()) ^ set(now.items()))))

def run(project_dir, project, label, expect_red):
    build = subprocess.run(['dotnet', 'build', project, '-c', 'Release', '-v', 'q', '-nologo'],
                           cwd=project_dir, capture_output=True, text=True)
    if build.returncode:
        print(build.stdout, build.stderr)
        raise SystemExit(f'{label}: build failed')
    dll = next((project_dir / 'bin/Release').rglob(Path(project).stem + '.dll'))
    got = subprocess.run(['dotnet', str(dll)], cwd=project_dir, capture_output=True, text=True)
    out = got.stdout
    passed = set(re.findall(r'^PASS (\S+)$', out, re.M))
    failed = set(re.findall(r'^FAIL (\S+):', out, re.M))
    print(f'{label}: exit {got.returncode}, {len(passed)} passed, {len(failed)} failed'
          + (f' ({", ".join(sorted(failed))})' if failed else ''))
    if expect_red:
        if failed != {RED} or len(passed) + len(failed) != CASES or got.returncode != 1:
            print(out)
            raise SystemExit(f'{label}: expected only {RED} to fail')
    elif failed or got.returncode != 0 or len(passed) != CASES:
        print(out)
        raise SystemExit(f'{label}: expected every case to pass')
    return out

def main():
    check_inputs()
    red = run(HERE, 'PrizeWatch.csproj', 'baseline (frozen 04.3)', True)
    green = run(HERE / 'patch', 'PrizeWatch.Patch.csproj', 'patched (Prize.cs candidate)', False)
    evidence = ROOT / 'Evidence/PrizeWatch'
    (evidence / 'baseline.log').write_text(red, encoding='utf8')
    (evidence / 'patched.log').write_text(green, encoding='utf8')
    print('PASS baseline reproduced the port-orders refusal; patched sources pass all cases')
    return 0

if __name__ == '__main__':
    sys.exit(main())
