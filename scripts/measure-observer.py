"""Windows-only offline comparison. Run with Python, psutil and the project's Go toolchain."""
import ctypes
from ctypes import wintypes
import hashlib
import json
import os
from pathlib import Path
import platform
import statistics
import subprocess
import tempfile
import time

import psutil


def token_flags(pid):
    kernel, security = ctypes.windll.kernel32, ctypes.windll.advapi32
    kernel.OpenProcess.restype = wintypes.HANDLE
    process = wintypes.HANDLE(kernel.OpenProcess(0x1000, False, pid))
    token = wintypes.HANDLE()
    if not process or not security.OpenProcessToken(process, 8, ctypes.byref(token)):
        raise ctypes.WinError()
    try:
        result = {}
        for label, kind in (("elevated", 20), ("appContainer", 29)):
            flag, size = wintypes.DWORD(), wintypes.DWORD()
            if not security.GetTokenInformation(token, kind, ctypes.byref(flag), 4, ctypes.byref(size)):
                raise ctypes.WinError()
            result[label] = bool(flag.value)
        return result
    finally:
        kernel.CloseHandle(token)
        kernel.CloseHandle(process)


def measure(exe, root, enabled, born):
    root.mkdir()
    base = root / "synthetic-profile"
    base.mkdir()
    log = root / "core.log"
    log.write_text("[fixture]\n", encoding="ascii")
    original = hashlib.sha256(log.read_bytes()).digest()
    env = dict(os.environ, CLAUDE_MASTER_REPLAY_BASE=str(base), LOCALAPPDATA=str(base),
               APPDATA=str(base), USERPROFILE=str(base), GOTRACEBACK="none")
    with subprocess.Popen([exe, "-test.run=^TestResourceFixture$"], stdin=subprocess.PIPE,
                          stdout=subprocess.PIPE, text=True, encoding="utf-8", env=env,
                          creationflags=subprocess.CREATE_NO_WINDOW) as child:
        def send(**command):
            child.stdin.write(json.dumps(command) + "\n")
            child.stdin.flush()

        try:
            process = psutil.Process(child.pid)
            # Both trials use the identical process table and sockets in fixture().
            image = "/Applications/Claude.app/Contents/MacOS/Claude"
            roots = [dict(account=n, pid=n*100+1, image=image, born=born) for n in (1, 2)]
            flags = token_flags(child.pid)
            cpu0 = process.cpu_times()
            io0 = process.io_counters()
            begin = time.monotonic()
            if enabled:
                send(op="roots", roots=roots, healthy=True)
                send(op="start", log=str(log))
            rss, sockets = [], []
            for _ in range(24):
                send(op="roots", roots=roots, healthy=True)
                rss.append(process.memory_info().rss)
                sockets.append(len(process.net_connections(kind="inet")))
                time.sleep(.25)
            send(op="stop", reason="pause")
            while True:
                line = child.stdout.readline()
                if not line:
                    raise RuntimeError("fixture exited before stop acknowledgment")
                if json.loads(line)["type"] == "stopped":
                    break
            elapsed = time.monotonic()-begin
            cpu1 = process.cpu_times()
            io1 = process.io_counters()
            child.stdin.close()
            child.wait(timeout=12)
            if child.returncode != 0:
                raise RuntimeError("fixture failed")
        finally:
            if child.poll() is None:
                child.kill()
    files = [f for f in root.rglob("*") if f.is_file() and f != log]
    record_dir = base / "Claude Master" / "Network Records"
    assert all(f.parent == record_dir and f.match("session-*.jsonl") for f in files)
    assert len(files) == int(enabled) and hashlib.sha256(log.read_bytes()).digest() == original
    assert max(sockets) == 0
    return dict(seconds=round(elapsed, 2), cpu_ms=round(1000*(cpu1.user+cpu1.system-cpu0.user-cpu0.system), 2),
                median_rss_MiB=round(statistics.median(rss)/2**20, 2),
                io_write_bytes=io1.write_bytes-io0.write_bytes,
                journal_bytes=sum(f.stat().st_size for f in files), inet_samples=len(sockets),
                max_inet_endpoints=max(sockets), **flags)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="claude-master-replay-") as folder:
        root = Path(folder)
        exe = root / "observer-test.exe"
        subprocess.run(["go", "test", "-c", "-o", exe], check=True,
                       cwd=Path(__file__).resolve().parents[1] / "observer")
        print(platform.platform(), subprocess.check_output(["go", "version"], text=True).strip())
        born = int(time.time() * 1000) - 60000
        for enabled in (False, True):
            print("on" if enabled else "off", measure(exe, root / str(enabled), enabled,born), flush=True)
