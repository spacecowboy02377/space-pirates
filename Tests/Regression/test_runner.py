"""CLI contracts. All fixtures and .NET outputs live in disposable private workspaces."""
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
TOOL = ROOT / 'Tools' / 'Regression'


def invoke(tool, *args):
    return subprocess.run([sys.executable, '-B', tool / 'run.py', *args], cwd=tool.parent,
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                          encoding='utf-8', errors='replace', timeout=150)


class RunnerTests(unittest.TestCase):
    def test_fast_and_deep_are_explicit(self):
        self.assertTrue((TOOL / 'run.py').is_file(), 'missing regression entry point')
        fast = invoke(TOOL, '--list')
        self.assertEqual(fast.returncode, 0, fast.stdout)
        self.assertEqual(fast.stdout.splitlines(), ['Simulation', 'Session', 'Trials short'])
        deep = invoke(TOOL, '--deep', '--list')
        self.assertEqual(deep.returncode, 0, deep.stdout)
        names = deep.stdout.splitlines()
        self.assertEqual(len(names), len({line.split()[0] for line in names}))
        for case in ('Simulation', 'Session', 'Trials', 'BridgeDeck', 'NativeLedger',
                     'BowClearance', 'PilotBook', 'Geometry', 'Reach --mesh', 'RigTrial',
                     'PrizeAudit', 'TradeAudit', 'MarketFix', 'OpenWorld all orders.tsv'):
            self.assertIn(case, names)
        for forbidden in ('Direct', 'Wire', 'Flotilla', 'UnityCompile', 'HandoverFix', 'WorldSoak'):
            self.assertNotIn(forbidden, names)

    def test_pvp_is_a_separate_tier_with_ordered_unique_selection(self):
        cases = ['SeatIntent', 'AuthorityShift', 'PrizeFix', 'PrizeAudit',
                 'Succession', 'ReadyTiming', 'StationRace']
        plan = invoke(TOOL, '--pvp', '--list')
        self.assertEqual(plan.returncode, 0, plan.stdout)
        self.assertEqual(plan.stdout.splitlines(), cases)
        deep = invoke(TOOL, '--deep', '--world-soak', '--list')
        self.assertEqual(set(cases).intersection(deep.stdout.splitlines()), {'PrizeFix', 'PrizeAudit', 'Succession'})
        subset = invoke(TOOL, '--pvp', '--list', '--only', 'StationRace', 'SeatIntent', 'SeatIntent')
        self.assertEqual(subset.stdout.splitlines(), ['SeatIntent', 'StationRace'])
        for args in [('--pvp', '--deep'), ('--pvp', '--world-soak'), ('--only', 'StationRace'),
                     ('--deep', '--only', 'SeatIntent'), ('--pvp', '--only', 'HandoverFix'),
                     ('--pvp', '--only', 'MountLock')]:
            with self.subTest(args=args):
                self.assertEqual(invoke(TOOL, '--list', *args).returncode, 2)

    def test_additional_market_and_cpu_bound_audits_are_opt_in(self):
        deep = invoke(TOOL, '--list', '--deep')
        self.assertIn('ShopActions', deep.stdout.splitlines())
        self.assertIn('ClaimRace', deep.stdout.splitlines())
        self.assertEqual(invoke(TOOL, '--world-soak').returncode, 2)
        extra = invoke(TOOL, '--deep', '--world-soak', '--list', '--only', 'WorldSoak')
        self.assertEqual(extra.returncode, 0, extra.stdout)
        self.assertEqual(extra.stdout.splitlines(), ['WorldSoak'])

    def test_selection_is_validated_before_starting(self):
        for args in [('--only', 'TradeAudit'), ('--only', 'Typo'), ('--timeout', '0')]:
            with self.subTest(args=args):
                result = invoke(TOOL, *args)
                self.assertEqual(result.returncode, 2, result.stdout)
                self.assertIn('error:', result.stdout)
        subset = invoke(TOOL, '--deep', '--list', '--only', 'TradeAudit', 'Geometry', 'Geometry')
        self.assertEqual(subset.stdout.splitlines(), ['Geometry', 'TradeAudit'])

    def test_missing_tool_and_stalled_child_are_not_successful(self):
        step = runpy.run_path(str(TOOL / 'run.py'))['step']
        transcript = []
        missing = step('build', [str(TOOL / 'missing-executable')], TOOL, os.environ, 2, transcript)
        self.assertEqual(missing[:2], ('ERROR', None))
        child = [sys.executable, '-B', '-c', 'import time; print("before timeout", flush=True); time.sleep(10)']
        stalled = step('run', child, TOOL, os.environ, 1, transcript)
        self.assertEqual(stalled[:2], ('TIMEOUT', None))
        self.assertIn('before timeout', '\n'.join(transcript))
        self.assertIn('run exceeded 1s', stalled[2])

    def workspace(self, projects):
        evidence = ROOT / 'Evidence' / 'Regression'
        evidence.mkdir(parents=True, exist_ok=True)
        scratch = self.enterContext(tempfile.TemporaryDirectory(prefix='test space ', dir=evidence))
        root = Path(scratch)
        tool = root / 'Tools' / 'Regression'
        shutil.copytree(TOOL, tool)
        for name, body in projects.items():
            folder = root / 'Tests' / name
            folder.mkdir(parents=True)
            (folder / f'{name}.csproj').write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                '<TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>', encoding='utf-8')
            (folder / 'Program.cs').write_text(body, encoding='utf-8')
            (folder / 'obj').mkdir()
            (folder / 'obj' / 'old.cs').write_text('do not compile this', encoding='utf-8')
        return root, tool

    @unittest.skipUnless(sys.platform in ('win32', 'linux'), 'StationRace needs CPU affinity')
    def test_pvp_builds_direct_sources_and_keeps_station_lab_private(self):
        root, tool = self.workspace({'StationRace': r"""
            using System;
            using System.Diagnostics;
            using System.Numerics;
            using System.Runtime.InteropServices;
            [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
            if (OperatingSystem.IsWindows() && GetConsoleWindow() != IntPtr.Zero) return 8;
            if (!Console.IsInputRedirected || Console.ReadLine() != null) return 9;
            if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux()) {
                ulong mask = (ulong)Process.GetCurrentProcess().ProcessorAffinity.ToInt64();
                return BitOperations.PopCount(mask) == 1 ? 0 : 10;
            }
            return 11;
        """})
        station = root / 'Tests' / 'StationRace'
        for name in ('Directory.Build.props', 'run.py', 'NuGet.Config'):
            shutil.copy(ROOT / 'Tests' / 'StationRace' / name, station)
        adapter = root / 'Tests' / 'Regression'
        adapter.mkdir()
        shutil.copy(ROOT / 'Tests' / 'Regression' / 'SeatIntent.csproj', adapter)
        guest = root / 'Tests' / 'SeatIntent'
        guest.mkdir()
        (guest / 'Probe.cs').write_text('return Races.Code;', encoding='utf-8')
        (guest / 'Races.cs').write_text('class Races { public const int Code = 7; }', encoding='utf-8')
        result = invoke(tool, '--pvp', '--only', 'StationRace', 'SeatIntent', 'StationRace')
        self.assertEqual(result.returncode, 1, result.stdout)
        report, = (root / 'Evidence' / 'Regression').glob('pvp-*/summary.json')
        data = json.loads(report.read_text(encoding='utf-8'))
        self.assertEqual(data['tier'], 'pvp')
        self.assertEqual([(r['name'], r['phase'], r['exit_code']) for r in data['results']],
                         [('SeatIntent', 'run', 7), ('StationRace', 'run', 0)], result.stdout)
        self.assertEqual([p.name for p in (root / 'Evidence').iterdir()], ['Regression'])
        self.assertFalse(list(root.rglob('*.dll')))
        self.assertFalse(list(root.rglob('project.assets.json')))

    def test_compile_and_run_failures_do_not_mask_later_checks(self):
        root, tool = self.workspace({
            'Simulation': 'this is invalid C#;',
            'Session': 'System.Console.Error.WriteLine("sentinel failure"); return 7;',
            'Trials': 'System.Console.WriteLine(args[0]); return args[0] == "short" ? 0 : 8;',
        })
        result = invoke(tool)
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn('sentinel failure', result.stdout)
        self.assertIn('PASS Trials', result.stdout)
        report, = (root / 'Evidence' / 'Regression').glob('*/summary.json')
        data = json.loads(report.read_text(encoding='utf-8'))
        self.assertEqual(data['tier'], 'fast')
        self.assertEqual(data['passed'], 1)
        self.assertEqual(data['failed'], 2)
        build, run, ok = data['results']
        self.assertEqual((build['name'], build['phase'], build['status']), ('Simulation', 'build', 'FAIL'))
        self.assertEqual((run['phase'], run['exit_code']), ('run', 7))
        self.assertEqual(ok['status'], 'PASS')
        self.assertIn('sentinel failure', (report.parent / run['log']).read_text(encoding='utf-8'))
        self.assertFalse(list((root / 'Tests').glob('*/bin')))
        self.assertEqual({p.name for p in (root / 'Tests').glob('*/obj/*')}, {'old.cs'})
        self.assertFalse(list(report.parent.rglob('*.dll')))

    def test_open_world_setup_abort_keeps_red_and_exercises_each_scenario(self):
        root, tool = self.workspace({'OpenWorld': r"""
            if (args[0] == "all") {
                System.Console.WriteLine("INVALID SETUP: stopped at fleet\nline1\nline2\nline3\nline4");
                return 2;
            }
            System.IO.File.WriteAllText(args[1], args[0]);
            System.Console.WriteLine("ran " + args[0]);
            return args[0] == "ore" ? 1 : 0;
        """})
        result = invoke(tool, '--deep', '--only', 'OpenWorld')
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn('INVALID SETUP: stopped at fleet', result.stdout)
        report, = (root / 'Evidence' / 'Regression').glob('*/summary.json')
        row, = json.loads(report.read_text(encoding='utf-8'))['results']
        self.assertEqual((row['status'], row['exit_code']), ('FAIL', 2))
        self.assertEqual(row['scenarios'], dict(raid=0, fleet=0, cap=0, free=0, gold=0, ore=1, ai=0))
        log = (report.parent / row['log']).read_text(encoding='utf-8')
        self.assertIn('ran ai', log)
        self.assertFalse(list(root.rglob('*.tsv')))


if __name__ == '__main__':
    unittest.main()
