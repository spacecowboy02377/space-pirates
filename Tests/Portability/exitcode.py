"""Verify the real packaged PLAY.cmd against natural failures of its own EXE."""
import subprocess as sp


def compare(audit, detail, env, free):
    out = detail['output']
    assert not detail['pause'] and 'CHECK.cmd' in out and 'Extract All' in out, detail
    assert 'build steps' not in out and 'packaging script' not in out, detail
    if detail['test'] == 'missing-exe':
        assert detail['exit'] == 1 and not audit.exe.exists(), detail
        return
    free()
    result = sp.run([audit.exe, *audit.args], env=env, cwd=audit.cwd, stdin=sp.DEVNULL,
                    stdout=sp.PIPE, stderr=sp.STDOUT, timeout=15)
    free()
    text = result.stdout.decode('utf8', 'replace').strip().replace(str(audit.work), '<work>')
    detail['direct'] = {'exit': result.returncode, 'hex': hex(result.returncode), 'output': text}
    expected = {'missing-index': 1, 'blocked-extraction': 0x800080A0}[detail['test']]
    assert result.returncode == detail['exit'] == expected and 'SOLAR CUTTHROATS' not in text, detail
    if detail['test'] == 'blocked-extraction':
        assert detail['signedExit'] < 0 and 'temp' in out.lower(), detail
    print('matched direct and PLAY:', detail['test'], hex(expected))
