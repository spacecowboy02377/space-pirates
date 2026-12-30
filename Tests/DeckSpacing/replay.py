"""Run offline at the shared command boundary. Only DeckSpacing evidence is written."""
import argparse
import ctypes
import json
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/DeckSpacing'
GAME = ROOT / 'Unity/Assets/Scripts'
sys.path.insert(0, str(HERE.parent/'Footing'))
import run as footing

SUITES = ('Footing', 'DeckSpacing', 'Succession', 'ThreeFlags', 'StationRace', 'BoardBalance',
          'DefendWatch', 'Reach', 'SeatIntent', 'Session', 'Simulation', 'Trials', 'MarketFix', 'Repel')
# Separate diagnostic overlays. Always retain and replay the unmodified tests as well.
OVERLAYS = {
    'SpacedJourney': ('ChainOfCommand', 'Journey.cs',
        'h.room==Room.Cabin && h.x==0 && h.z==0',
        '''h.room==Room.Cabin && h.axes.Equals(default(V)) && h.walk==0 &&
                    W.Nearby(h,Home).type==Touch.Up &&
                    crew.Skip(1).All(q => h==q || V.Distance(W.Position(h),W.Position(q))>=.9f)'''),
    'ObservedSuccession': ('Succession', 'Match.cs',
        'bool accepted = sent && p.NoticeId == notice;',
        '''bool accepted = sent && (p.NoticeId == notice || (p.Hosting && op=="strike" && p.Notice=="" &&
                W.events.Any(e => e.frame==W.frame && e.who==p.Id && e.victim==n && e.kind==(k==1?"bullet":"cutlass"))));'''),
    'ObservedMarket': ('MarketFix', 'Program.cs',
        '(buyer.NoticeId==alerts)==allowed',
        '(buyer.NoticeId==alerts || buyer.Notice=="")==allowed'),
}
EXTRA = ('ChainOfCommand', 'MedbayUI', 'WatchDrill', *OVERLAYS)


def overlay(suite):
    folder,name,old,new=OVERLAYS[suite]
    text=(HERE.parent/folder/name).read_text('utf8')
    if text.count(old)!=1:
        raise ValueError('Source assertion changed; review '+suite)
    copy=footing.WORK/name
    copy.write_text(text.replace(old,new),encoding='utf8')
    return ['-p:SkipFile=../'+folder+'/'+name, '-p:OverlayFile='+str(copy)]


PLACEMENT = {'baseline': footing.OUT/'baseline/Simulation', 'preview': footing.OUT/'candidate/Simulation',
             'live': GAME/'Simulation', 'sandbox': OUT/'sandbox'}


def inputs(variant, suite):
    files = {f'Simulation/{p.name}': p for p in (GAME/'Simulation').glob('*.cs')}
    files.update({f'Simulation/{n}': PLACEMENT[variant]/n for n in ('Fleet.cs', 'Navigation.cs')})
    files.update({f'Session/{p.name}': p for p in (GAME/'Session').glob('*.cs')
                  if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs')})
    test_folder = OVERLAYS[suite][0] if suite in OVERLAYS else suite
    tests = list((HERE.parent/test_folder).glob('*.cs'))
    if suite in OVERLAYS: tests.append(HERE/'replay.py')
    if suite=='WatchDrill': tests.append(HERE/'WatchDrill.cs')
    if suite=='DeckSpacing': tests.extend((HERE.parent/'Footing').glob('*.cs'))
    if suite=='DefendWatch': tests.append(HERE.parent/'BoardBalance/Match.cs')
    if suite=='Reach': tests.append(ROOT/'Art/Anchors/fleet.json')
    tests.append(HERE/'DeckSpacing.csproj')
    files.update({p.relative_to(ROOT).as_posix():p for p in tests})
    return {n:footing.digest(p) for n,p in sorted(files.items())}


def pin():
    # StationRace asserts one logical processor. Pin only for the test, not its build.
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    process = ctypes.c_void_p(-1)
    allowed, system = ctypes.c_size_t(), ctypes.c_size_t()
    if not kernel.GetProcessAffinityMask(process, ctypes.byref(allowed), ctypes.byref(system)):
        raise ctypes.WinError(ctypes.get_last_error())
    if not kernel.SetProcessAffinityMask(process, ctypes.c_size_t(allowed.value & -allowed.value)):
        raise ctypes.WinError(ctypes.get_last_error())
    def restore():
        if not kernel.SetProcessAffinityMask(process, allowed):
            raise ctypes.WinError(ctypes.get_last_error())
    return restore


def replay(variant, suite, attempts=3):
    digest = inputs(variant, suite)
    footing.WORK = OUT/'.work'/variant/suite
    env = footing.environment()
    env['DOTNET_PROCESSOR_COUNT']='1' if suite=='StationRace' else '2'
    artifacts = footing.WORK/'build'
    target = OVERLAYS[suite][0] if suite in OVERLAYS else suite
    command = ['dotnet', 'build', 'DeckSpacing.csproj', '--artifacts-path', str(artifacts),
               '--disable-build-servers', '-c', 'Release', '-p:Suite='+target,
               '-p:Placement='+str(PLACEMENT[variant]), '-v:q', '--nologo']
    if suite in OVERLAYS: command.extend(overlay(suite))
    def execute(cmd):
        proc = subprocess.run(cmd, cwd=HERE, env=env, capture_output=True, encoding='utf8', errors='replace')
        return proc.returncode, proc.stdout+proc.stderr
    code, log = execute(command)
    if code:
        if attempts>1 and digest!=inputs(variant,suite):
            print('Inputs changed; rebuilding', suite, flush=True)
            return replay(variant, suite, attempts-1)
        print(log, flush=True)
        raise RuntimeError('private build failed: '+suite)
    run = ['dotnet', str(artifacts/'bin/DeckSpacing/release/DeckSpacing.dll')]
    if suite=='MedbayUI': run.extend(['0','all'])
    if suite=='BoardBalance': run.append('--strict')
    restore = pin() if suite=='StationRace' else None
    try:
        code, log = execute(run)
    finally:
        if restore: restore()
    twice = suite in ('Footing', 'DeckSpacing')
    if twice:
        assert (code, log)==execute(run), 'replay diverged: '+suite
    if digest!=inputs(variant,suite):
        if attempts<=1: raise RuntimeError('inputs changed during replay: '+suite)
        print('Inputs changed; rebuilding', suite, flush=True)
        return replay(variant, suite, attempts-1)
    name = variant+'-'+suite
    text = OUT/(name+'.log')
    text.write_text(log, encoding='utf8')
    result = dict(exit=code, identicalRepeat=twice, sha256=footing.digest(text), inputs=digest)
    (OUT/(name+'.json')).write_text(json.dumps(result,indent=2)+'\n',encoding='utf8')
    print(name, 'exit', code, log.strip().splitlines()[-1], flush=True)
    if code:
        for line in log.splitlines():
            if line.startswith(('FAIL','ERROR','Unhandled')):print(line,flush=True)
    return code


if __name__ == '__main__':
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument('variant', choices=PLACEMENT)
    args.add_argument('suites', nargs='*')
    conf = args.parse_args()
    suites = conf.suites or SUITES
    if set(suites)-set(SUITES+EXTRA): args.error('choose from '+', '.join(SUITES+EXTRA))
    sys.exit(max(replay(conf.variant,s) for s in suites))
