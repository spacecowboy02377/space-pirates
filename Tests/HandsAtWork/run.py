"""Build frozen in-memory crew replays in a disposable, offline evidence sandbox."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / HERE.name
RULES = Path('Unity/Assets/Scripts')
SUITES = ('ClaimRace', 'BridgeDeck', 'RoutePlan', 'Convoy')
CASES = ('iron', 'gold', 'ram', 'ghost', 'long-gold', 'long-iron', 'reset', 'quiet', 'defence', 'escort', 'fleet')


def freeze(neighbors):
    files = [p for area in ('Session', 'Simulation') for p in (ROOT / RULES / area).glob('*.cs')
             if p.name != 'Direct.cs' and (neighbors or p.name not in ('SoloSlot.cs', 'VoyageFile.cs'))]
    if neighbors:
        files.append(ROOT / RULES / 'Network/VoicePacket.cs')
    for test in (HERE.name, *(SUITES if neighbors else ())):
        files += [p for p in (ROOT / 'Tests' / test).iterdir() if p.suffix in {'.cs', '.csproj'}]
    files += [HERE / name for name in ('global.json', 'NuGet.Config', 'run.py')]
    return {p.relative_to(ROOT): p.read_bytes() for p in sorted(files)}


def digests(files):
    return {p.as_posix(): hashlib.sha256(data).hexdigest() for p, data in files.items()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--candidate', action='store_true')
    mode.add_argument('--paired', action='store_true')
    parser.add_argument('--proof', help='New folder name below Evidence/HandsAtWork')
    parser.add_argument('--neighbors', action='store_true', help='Also run four adjacent suites in isolation')
    parser.add_argument('cases', nargs='*', help='Default all. Choose from: ' + ', '.join(CASES))
    a = parser.parse_args()
    if set(a.cases) - set(CASES) or len(a.cases) != len(set(a.cases)):
        parser.error('Pick distinct replays from ' + ', '.join(CASES))
    expected = [name for case in CASES if not a.cases or case in a.cases
                for name in (('exposed', 'covered') if case == 'defence' else (case,))]
    if a.proof and not re.fullmatch(r'[a-zA-Z0-9_-]+', a.proof):
        parser.error('Expected a fresh simple run name')
    OUT.mkdir(parents=True, exist_ok=True)
    proof = OUT / a.proof if a.proof else None
    if proof:
        proof.mkdir()
    frozen = freeze(a.neighbors)
    diff = (HERE / 'crew.patch').read_bytes() if a.candidate or a.paired else None
    if frozen != freeze(a.neighbors):
        raise RuntimeError('Input changed during freeze')
    meta = dict(cases=a.cases or ['all'], expected=expected, input_sha256=digests(frozen), variants={})
    if diff:
        meta['patch_sha256'] = hashlib.sha256(diff).hexdigest()
        if proof:
            (proof / 'crew.patch').write_bytes(diff)
    traces = {}
    for variant in (['current', 'candidate'] if a.paired else ['candidate' if a.candidate else 'current']):
        print('---', variant, '---', flush=True)
        with tempfile.TemporaryDirectory(dir=OUT, prefix='sandbox-') as tmp:
            home = Path(tmp)
            src = home / 'snapshot'
            for rel, data in frozen.items():
                path = src / rel
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(data)
            for name in ('global.json', 'NuGet.Config'):
                (src / name).write_bytes(frozen[(HERE / name).relative_to(ROOT)])
            env = dict(os.environ, TMP=tmp, TEMP=tmp, TMPDIR=tmp, HOME=tmp, DOTNET_CLI_HOME=tmp,
                       DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                       DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                       DOTNET_CLI_UI_LANGUAGE='en-US', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', MSBUILDDISABLENODEREUSE='1',
                       NUGET_PACKAGES=str(home / 'packages'), NUGET_HTTP_CACHE_PATH=str(home / 'http-cache'),
                       NUGET_PLUGINS_CACHE_PATH=str(home / 'plugins'), NUGET_SCRATCH=str(home / 'nuscratch'))
            transcript = []

            def run(*cmd, cwd=src, check=True, verbose=True, data=None):
                r = subprocess.run(cmd, cwd=cwd, env=env, input=data, stdout=subprocess.PIPE,
                                   stderr=subprocess.STDOUT, timeout=180)
                log = r.stdout.decode('utf-8', errors='replace').replace('\r\n', '\n')
                transcript.extend(['$ ' + ' '.join(cmd) + '\n', log, f'exit={r.returncode}\n'])
                if verbose or r.returncode not in (0, 3):
                    print(log, end='', flush=True)
                if check:
                    r.check_returncode()
                return r.returncode, log

            if variant == 'candidate':
                if not diff:
                    raise RuntimeError('Missing private diff')
                run('git', 'apply', '--check', '--whitespace=error', '-', data=diff)
                run('git', 'apply', '--whitespace=error', '-', data=diff)
            compiled = {rel: (src / rel).read_bytes() for rel in frozen}
            changes = {rel for rel in compiled if compiled[rel] != frozen[rel]}
            allowed = {RULES / ('Session/' + name + '.cs') for name in ('Panels', 'Telemetry')}
            if changes != (allowed if variant == 'candidate' else set()):
                raise RuntimeError(f'Unexpected changes: {changes}')
            sdk = run('dotnet', '--version')[1].strip()
            if not sdk.startswith('8.'):
                raise RuntimeError('Use installed SDK 8')
            results = meta['variants'][variant] = dict(sdk=sdk, altered_sha256=digests({p: compiled[p] for p in changes}), exits={})
            for suite in (HERE.name, *(SUITES if a.neighbors else ())):
                work = src / 'Tests' / suite
                project = next(work.glob('*.csproj'))
                main_test = suite == HERE.name
                run('dotnet', 'build', project.name, '--disable-build-servers', '-c', 'Release', '-v:q',
                    '-p:NuGetAudit=false', '-p:UseSharedCompilation=false', '-p:UseAppHost=false',
                    '--configfile', str(src / 'NuGet.Config'), cwd=work, verbose=main_test)
                code, log = run('dotnet', f'bin/Release/net8.0/{project.stem}.dll', *(a.cases if main_test else []),
                                check=False, cwd=work, verbose=main_test and not proof)
                results['exits'][suite] = code
                if main_test:
                    traces[variant] = results['traces'] = re.findall(r'^TRACE (.+)$', log, re.M)
                    results['findings'] = re.findall(r'^GAP (.+)$', log, re.M)
                    if proof:
                        print(f"{suite}: exit {code}, {len(results['traces'])} finished, {len(results['findings'])} HUD findings")
                else:
                    print(f'{suite}: {code} · {log.strip().splitlines()[-1:]}', flush=True)
            if proof:
                (proof / (variant + '.txt')).write_text(''.join(transcript), encoding='utf-8', newline='\n')
    meta['unchanged'] = freeze(a.neighbors) == frozen and (diff is None or diff == (HERE / 'crew.patch').read_bytes())
    if a.paired:
        meta['identical_traces'] = bool(traces['current']) and traces['current'] == traces['candidate']
        print('Paired gameplay traces identical:', meta['identical_traces'])
    if proof:
        (proof / 'run.json').write_text(json.dumps(meta, indent=2, sort_keys=True) + '\n', encoding='utf-8')
        print('Evidence:', proof)
    if not meta['unchanged'] or not meta.get('identical_traces', True):
        raise RuntimeError('Input drift or gameplay divergence')
    for variant, result in meta['variants'].items():
        if [line.split()[0] for line in result['traces']] != expected:
            print(f'{variant}: incomplete replay, expected {expected}')
            return 1
        if any(code for name, code in result['exits'].items() if name != HERE.name):
            return 1
        code = result['exits'][HERE.name]
        if a.paired and variant == 'current':
            if code != 3 or not result['findings']:
                raise RuntimeError('Expected baseline HUD findings')
        elif code:
            return code
    return 0


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    sys.exit(main())
