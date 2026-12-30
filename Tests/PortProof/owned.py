"""Process containment for Windows Flight probes. Never attach to an existing listener."""
from contextlib import contextmanager
import os
from pathlib import Path
import socket
import subprocess as sp
import time
import uuid

import psutil
import win32api
import win32con
import win32job

ADDRESS = ('127.0.0.1', 39494)
ORIGIN = f'http://{ADDRESS[0]}:{ADDRESS[1]}'


def environment(work):
    keys = {'SYSTEMROOT', 'WINDIR', 'COMSPEC', 'PROGRAMFILES', 'PROGRAMFILES(X86)', 'PROGRAMW6432',
            'PROCESSOR_ARCHITECTURE', 'NUMBER_OF_PROCESSORS', 'PATHEXT', 'PATH', 'OS', 'GAME_BROWSER',
            'DOTNET_ROOT', 'DOTNET_ROOT_X64'}
    env = {k: v for k, v in os.environ.items() if k.upper() in keys}
    # Chrome checks the Windows known folders as well as LOCALAPPDATA even
    # with a temporary --user-data-dir. Provide a complete disposable tree.
    for key, name in {'TEMP': 'tmp', 'TMP': 'tmp', 'TMPDIR': 'tmp',
                      'APPDATA': 'home/AppData/Roaming', 'LOCALAPPDATA': 'home/AppData/Local',
                      'HOME': 'home', 'USERPROFILE': 'home', 'DOTNET_BUNDLE_EXTRACT_BASE_DIR': 'native'}.items():
        (work / name).mkdir(parents=True, exist_ok=True)
        env[key] = str(work / name)
    edge = Path('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
    env.setdefault('GAME_BROWSER', str(edge if edge.is_file() else 'C:/Program Files/Google/Chrome/Application/chrome.exe'))
    env.update(NO_PROXY='*', PYTHONUTF8='1', PYTHONDONTWRITEBYTECODE='1', PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD='1',
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false')
    return env


def free():
    with socket.socket() as sock:
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        try:
            sock.bind(ADDRESS)
        except OSError as exc:
            raise RuntimeError(f'{ADDRESS[1]} is occupied or unavailable: {exc}') from exc


@contextmanager
def owned(args, work, env, log, *, pipe=False):
    # Attach before the first instruction, so even a timed-out Node probe cannot orphan Chrome.
    job = win32job.CreateJobObject(None, 'PortProof-' + uuid.uuid4().hex)
    try:
        kind = win32job.JobObjectExtendedLimitInformation
        info = win32job.QueryInformationJobObject(job, kind)
        info['BasicLimitInformation']['LimitFlags'] |= win32job.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        win32job.SetInformationJobObject(job, kind, info)
        with log.open('xb') as output:
            process = sp.Popen(args, cwd=work, env=env, stdin=sp.PIPE if pipe else sp.DEVNULL,
                               stdout=output, stderr=sp.STDOUT,
                               creationflags=sp.CREATE_NO_WINDOW | win32con.CREATE_SUSPENDED)
            try:
                handle = win32api.OpenProcess(win32con.PROCESS_SET_QUOTA | win32con.PROCESS_TERMINATE,
                                              False, process.pid)
                try:
                    win32job.AssignProcessToJobObject(job, handle)
                finally:
                    handle.Close()
                psutil.Process(process.pid).resume()
                yield process
            finally:
                if process.poll() is None:
                    process.kill()
                process.wait(timeout=8)
    finally:
        job.Close()


def check_owner(process, exe, saves, log):
    deadline = time.monotonic() + 20
    while process.poll() is None:
        try:
            child = psutil.Process(process.pid)
            listening = [s.laddr for s in child.net_connections('tcp') if s.status == psutil.CONN_LISTEN]
            if listening:
                if (listening != [ADDRESS] or Path(child.exe()) != exe or
                        child.cmdline()[1:] != process.args[1:] or process.args[-1] != str(saves)):
                    raise RuntimeError(f'Unexpected player or listener: pid={process.pid}, {listening}')
                return
        except psutil.NoSuchProcess:
            process.wait(timeout=2)
            break
        if time.monotonic() > deadline:
            raise TimeoutError(f'No owned listener at {ORIGIN}: {log.read_text(errors="replace")[-800:]}')
        try:
            process.wait(timeout=.08)
        except sp.TimeoutExpired:
            continue
    raise RuntimeError(f'Launcher exited {process.returncode}: {log.read_text(errors="replace")[-1000:].strip()}')
