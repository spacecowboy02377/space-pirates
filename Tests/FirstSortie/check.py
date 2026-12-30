"""Check real HUD observations. Default: red on misleading guidance, green on corrected guidance."""
import argparse
import hashlib
import json
from pathlib import Path
import re
from PIL import Image

HERE = Path(__file__).resolve().parent
BASE = HERE.parents[1] / 'Evidence' / 'FirstSortie'


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def check(name):
    run = BASE / name
    assert run.resolve().parent == BASE.resolve()
    host = json.loads((run/'host.json').read_text(encoding='utf-8'))
    ui = json.loads((run/'ui.json').read_text(encoding='utf-8'))
    assert host['passed'] and host['freshBank'] and host['leaseReleased'] and host['privateTreeRemoved']
    assert host['portReleased'] and host['stoppedByHarness'] and not (run/'private').exists()
    assert host['origin'] == 'http://127.0.0.1:39783' and host['browserExit'] == 0
    assert host['args'] == ['--no-browser','--port','39783','--saves',str(run/'private/saves')]
    assert ui['complete'] and not ui['errors'] and ui['route'] == host['route']
    if host['version'] == 'release':
        assert host['exeSha256'] == host['releaseFiles']['SolarCutthroats.exe']
        assert all(host['releaseFiles']['Flight/'+key] == val for key,val in host['served'].items())
    elif host['version'] == 'candidate':
        assert host['patchSha256'] == sha(HERE/'FirstSortie.patch')
        assert set(host['changed']) == {'Unity/Assets/Scripts/Session/FirstWatch.cs',
            'Unity/Assets/Scripts/Session/Panels.cs', 'Playtest/src/hud.js'}
    else:
        assert host['version'] == 'current' and not host['changed']
    iron = ui['route'] == 'iron'
    hands = 4 if iron else 3
    assert ui['starts'] == [dict(mode='solo',crew=hands,design=2,raid=False)]*2
    states = {x['name']:x for x in ui['snapshots']}
    photos = {p.stem:p for p in (run/'screenshots').glob('*.jpg')}
    assert set(photos) == set(states) and len(photos) == len(ui['snapshots'])
    for photo in photos.values():
        with Image.open(photo) as img:
            assert img.size == (ui['viewport']['width'],ui['viewport']['height'])
            img.load()
    def rows(frame):
        return ' | '.join(r['label'] for r in states[frame]['rows'] if r['visible'])
    def matches(frame, field, pattern):
        return bool(re.search(pattern, states[frame][field], re.I))
    def expect(frame, field, pattern):
        assert matches(frame, field, pattern), (frame, field, states[frame][field])
    assert len(re.findall(r'\bAI\b', rows('03-crew'))) == hands-1
    assert 'First Watch ON' in rows('04-guide')
    expect('02-spawn','advice',r'^O .*dock'); expect('02-spawn','wallet',r'^250 cr .* 0 hold$')
    expect('18-stopped','target',r'^Iron · 2$'); expect('18-stopped','dist',r'^40 m$')
    expect('18-stopped','speeds',r' 0\.0 m/s$'); expect('18-stopped','wallet',r' 0 hold$')
    expect('19-cutting','meterText',r'Extract iron.*%'); expect('19-cutting','advice',r'M again cancels')
    expect('22-secured','wallet',r' 84 hold$'); expect('22-secured','log',r'Iron secured')
    expect('22-secured','advice',r'^P '); expect('23-home','target',r'^Anchorage$')
    expect('24-bank','alarm',r'serviced'); expect('24-bank','dist',r'^\d{1,2} m$')
    bonus, item, price = (175,'Hull plating',110) if iron else (0,'Pressure suit',85)
    due = 84 + bonus
    expect('24-bank','wallet',fr'^{250+due} cr .* 0 hold$')
    assert f'Deliveries 1 · Pay {due} cr' in rows('25-receipt')
    assert f'Your share 84 · Contract {bonus} cr' in rows('25-receipt')
    assert f'{item} 0 {price} CR' in rows('26-offer')
    expect('27-fitted','log',item + ' fitted')
    for frame in ['27-fitted','28-reloaded']:
        expect(frame,'wallet',fr'^{250+due-price} cr .* 0 hold$')
        assert f'{item} 1 {price} CR' in rows(frame)
    guide = rows('05-guide-end')
    tests = {'guide': all(x in guide for x in ('54 m','8 m/s','M again cancels','99 m','O casts off'))}
    if iron:
        expect('08-factor-closed','advice',r'E .*Trade'); assert 'Iron run' in rows('09-factor')
        assert 'Iron run • pending' in rows('10-signed')
        expect('11-cast-off','advice',r'^Enter ')
        expect('13-chart-enter','focus','Iron · 2'); expect('13-chart-enter','pilot','Set course')
        expect('14-chart-helm','pilot','Cancel'); expect('14-chart-helm','focus','^sky$')
        p = [c[1] for c in ui['presses']]; at = p.index('target:-1')
        assert p[at+1:at+4] == ['target:2','target:2','course']
        expect('18-stopped','advice',r'^M .*mine')
        tests['focus'] = matches('13-chart-enter','advice', r'←.*helm.*Enter')
        tests['upgrades'] = (matches('24-bank','advice',r'paid.*G .*upgrade') and
                              matches('26-offer','advice',r'shipwright.*armourer'))
    else:
        if ui['route'] == 'detour':
            expect('07-empty-stop','wallet',r' 0 hold$'); expect('07-empty-stop','dist','40 m')
            expect('09-empty-bank','wallet',r'^250 cr .* 0 hold$'); expect('09-empty-bank','log','Base 0 cr')
            tests['autoLock'] = matches('07-empty-stop','advice',r'^M .*mine')
        expect('16-too-early','toast',r'54 m.*Enter'); expect('20-cancelled','wallet',r' 0 hold$')
        assert not states['20-cancelled']['meterText']
        expect('21-restart','meterText','Extract iron')
        tests['selected'] = matches('16-too-early','advice',r'^Enter ')
        tests['mine'] = all(matches(f,'advice',r'^M .*mine') for f in ('18-stopped','20-cancelled'))
    assert all(s['hudFits'] and len(s['advice']) <= 68 for s in states.values())
    print(name, 'PASS gameplay, reload,',len(photos),'images, teardown;',tests)
    return tests


if __name__ == '__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--baseline', action='store_true', help='Require the original misleading prompts')
    parser.add_argument('runs', nargs='+', help='Subdirectory names under Evidence/FirstSortie')
    args=parser.parse_args()
    results=[check(d) for d in args.runs]
    wrong = [f'{d}: {k}' for d, result in zip(args.runs, results) for k,v in result.items() if v == args.baseline]
    if wrong:
        raise SystemExit('Unexpected guidance: ' + ', '.join(wrong))
