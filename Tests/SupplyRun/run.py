"""Freeze the shared rules, then build and replay only in a new offline sandbox."""
from pathlib import Path
import argparse
import difflib
import hashlib
import json
import os
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1]
RULES = PROJECT / 'Unity' / 'Assets' / 'Scripts'
PROOF = PROJECT / 'Evidence' / 'SupplyRun'


def sources():
    paths = sorted(p for group in ('Simulation', 'Session') for p in (RULES/group).glob('*.cs')
                   if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs'))
    return {p.relative_to(RULES): p.read_bytes() for p in paths}


def manifest(data):
    return {p.as_posix(): hashlib.sha256(content).hexdigest() for p, content in data.items()}


def proposal(src, filename, edits):
    # This path is always inside TemporaryDirectory. Fail closed on source drift.
    path = src / 'Session' / filename
    before = path.read_text(encoding='utf-8')
    after = before
    for old, new in edits:
        if after.count(old) != 1 or new in after:
            raise RuntimeError(f'{filename} changed; recheck candidate against current source')
        after = after.replace(old, new)
    path.write_text(after, encoding='utf-8', newline='\n')
    rel = 'Unity/Assets/Scripts/Session/' + filename
    return ''.join(difflib.unified_diff(before.splitlines(True), after.splitlines(True), 'a/'+rel, 'b/'+rel))


def candidate(src):
    anchor = '                    Casualties(s,h);\n                }'
    addition = '''else if(last.lost){
                    // A crew can relaunch and dock between views. The contract travels, not the wreck's hold.
                    last.loaded=false;last.cargo=last.gold=0;
                    Signals(w,s,h,start,incomplete);
                }'''
    log = proposal(src, 'ShipLog.cs', [(anchor, anchor + addition)])
    track = '&&op!="flare")return null;'
    gate = '            // A denied approach expires on clearance, not on a different order or ship.'
    mine = '''            // A crew cut has no actor in the event feed. Confirm the exact hand and deposit instead.
            if(outstanding.op=="mine"){
                if(Self.mine==outstanding.target)Warn("");
                return;
            }
'''
    return log + proposal(src, 'GameSession.cs', [
        (track, '&&op!="flare"&&\n                (op!="mine"||target<=0||h.mine!=0))return null;'),
        (gate, mine + gate)])


def itemisation(src):
    settled = '            bool settled=batch.services>0||!lastDeferred&&!last.docked&&s.docked;'
    label = '''
            if(batch.salvage>0){
                // Only a single, continuously observed transfer can explain a hold delta.
                total.recovered="Salvage · haul not itemised";
                if(!incomplete&&!settled&&!s.Lost()&&batch.salvage==1&&batch.captures==0){
                    int cargo=s.cargo-last.cargo-batch.iron,gold=s.gold-last.gold-batch.gold;
                    if(cargo>=0&&gold>=0){
                        string detail=$"Salvage: Cargo {cargo} · Gold {gold} cr";
                        total.recovered=detail.Length<=33?detail:$"Salvage +{(long)cargo+gold} cr to hold";
                    }
                }
            }'''
    line = '            if(total.bonus!=null)rows[i++]=total.bonus;'
    return proposal(src, 'ShipLog.cs', [
        ('other,bonus,sale,split,share,empty;', 'other,bonus,recovered,sale,split,share,empty;'),
        (settled, settled+label),
        ('+Line(total.bonus);', '+Line(total.bonus)+Line(total.recovered);'),
        (line, line+'\n            if(total.recovered!=null)rows[i++]=total.recovered;')])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--proof', help='New evidence subfolder (refuses to replace an existing run)')
    parser.add_argument('--candidate', action='store_true', help='Replay the two private display fixes')
    parser.add_argument('--itemise', action='store_true', help='Also require commodity detail for salvage (harbour-split)')
    parser.add_argument('cases', nargs='*')
    args = parser.parse_args()
    if args.proof and (args.proof in ('.', '..') or not all(c.isalnum() or c in '_-' for c in args.proof)):
        parser.error('Use a single fresh subfolder name')
    PROOF.mkdir(parents=True, exist_ok=True)
    output = PROOF / args.proof if args.proof else None
    if output:
        output.mkdir(exist_ok=False)
    frozen = sources()
    if frozen != sources():
        raise RuntimeError('Shared rules changed during snapshot; start a new run')
    harness = {p.relative_to(HERE): p.read_bytes() for p in HERE.iterdir()
               if p.is_file() and p.suffix in ('.cs', '.csproj', '.Config', '.json', '.py')}
    with tempfile.TemporaryDirectory(dir=PROOF, prefix='isolated-') as name:
        base = Path(name)
        src = base / 'test'
        for rel, data in {**frozen, **harness}.items():
            target = src / rel
            target.parent.mkdir(exist_ok=True, parents=True)
            target.write_bytes(data)
        diff = candidate(src) if args.candidate else None
        extra = itemisation(src) if args.candidate and args.itemise else None
        env = dict(os.environ, TMPDIR=name, TMP=name, TEMP=name, DOTNET_CLI_HOME=name,
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', MSBUILDDISABLENODEREUSE='1',
                   NUGET_PACKAGES=str(base / 'packages'), NUGET_HTTP_CACHE_PATH=str(base / 'http-cache'),
                   NUGET_PLUGINS_CACHE_PATH=str(base / 'plugins'), NUGET_SCRATCH=str(base / 'scratch'),
                   DOTNET_CLI_UI_LANGUAGE='en-US')
        def run(*command):
            result = subprocess.run(command, cwd=src, env=env, stdout=subprocess.PIPE,
                                    stderr=subprocess.STDOUT, encoding='utf-8', timeout=150)
            print(result.stdout, end='', flush=True)
            return result
        sdk = run('dotnet', '--version')
        sdk.check_returncode()
        build = run('dotnet', 'build', 'SupplyRun.csproj', '--disable-build-servers',
                    '-c', 'Release', '--nologo', '-v:q')
        build.check_returncode()
        result = run('dotnet', 'bin/Release/net8.0/SupplyRun.dll', *(['--itemise'] if args.itemise else []), *args.cases)
        same = sources() == frozen
        if output:
            record = dict(sdk=sdk.stdout.strip(), cases=args.cases or ['all'], exit=result.returncode,
                          unchanged_at_finish=same, rules_sha256=manifest(frozen),
                          harness_sha256=manifest(harness), candidate=bool(diff), itemise=args.itemise,
                          built_sha256=manifest({rel: (src / rel).read_bytes() for rel in frozen}))
            if diff:
                (output / 'candidate.patch').write_text(diff, encoding='utf-8', newline='\n')
            if extra:
                (output / 'salvage.patch').write_text(extra, encoding='utf-8', newline='\n')
            (output / 'run.json').write_text(json.dumps(record, indent=2)+'\n', encoding='utf-8')
            (output / 'replay.txt').write_text(build.stdout+result.stdout, encoding='utf-8')
            print('Evidence:', output)
        if not same:
            print('WARNING: shared input changed after the frozen snapshot')
        return result.returncode


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    sys.exit(main())
