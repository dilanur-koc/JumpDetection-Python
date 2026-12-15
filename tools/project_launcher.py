"""Yerel API, Unity Editor ve radar penceresi için tek tıklamalı başlatıcı.

Algılama veya oyun kurallarını değiştirmez; seri portu kendisi açmaz.
"""

import argparse
import base64
import ctypes
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import queue
import re
import shutil
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request


ROOT = Path(__file__).resolve().parents[1]
UNITY_PROJECT = ROOT / "unity" / "RadarPlatformGame"
API_PROJECT = ROOT / "backend" / "RadarPlatformGame.Api" / "RadarPlatformGame.Api.csproj"
HEALTH_URL = "http://localhost:5269/api/health"
RADAR_OPTIONS = ["-m", "radar", "--counter-window", "--game-events", "--instant-game",
                 "--max-distance-mm", "3000", "--baud", "256000"]
HIDDEN = getattr(subprocess, "CREATE_NO_WINDOW", 0)


def powershell(script, timeout=12):
    # Yol/ad içindeki tırnaklar kabuk komutuna dönüşmesin; kod UTF-16 ile taşınır.
    encoded = base64.b64encode(script.encode("utf-16-le")).decode("ascii")
    return subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive",
                           "-EncodedCommand", encoded], capture_output=True,
                          encoding="utf-8", errors="replace", timeout=timeout,
                          creationflags=HIDDEN)


def existing_roles():
    # Tam komut satırlarını döndürme/kaydetme: Unity başlatma anahtarları içerebilir.
    root = str(ROOT).replace("'", "''")
    unity = str(UNITY_PROJECT).replace("'", "''")
    script = r"""
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new()
$projectRoot = '__ROOT__'
$unityProject = '__UNITY__'
$roles = @()
Get-CimInstance Win32_Process -Filter "Name='python.exe' OR Name='pythonw.exe' OR Name='Unity.exe' OR Name='dotnet.exe' OR Name='RadarPlatformGame.Api.exe'" | ForEach-Object {
    $line = [string]$_.CommandLine
    $exe = [string]$_.ExecutablePath
    $role = $null
    if ($_.Name -ieq 'Unity.exe' -and $line.IndexOf($unityProject, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        $role = 'Unity'
    } elseif ($_.Name -like 'python*' -and $line -match '(?i)(?:^|\s)-m\s+radar(?:\s|$)') {
        $role = 'Radar'
    } elseif (($_.Name -ieq 'RadarPlatformGame.Api.exe' -and $exe.IndexOf($projectRoot, [StringComparison]::OrdinalIgnoreCase) -ge 0) -or
              ($_.Name -ieq 'dotnet.exe' -and $line.IndexOf($projectRoot, [StringComparison]::OrdinalIgnoreCase) -ge 0 -and $line -match 'RadarPlatformGame.Api')) {
        $role = 'API'
    }
    if ($role) { $roles += $role }
}
ConvertTo-Json -InputObject @($roles | Select-Object -Unique) -Compress
""".replace("__ROOT__", root).replace("__UNITY__", unity)
    result = powershell(script)
    if result.returncode:
        raise RuntimeError("Running apps could not be checked; no duplicate apps were opened.")
    return set(json.loads(result.stdout.strip() or "[]"))


def api_health():
    # SQL'e yalnız sağlık okuması gider; hesap/sonuç verisi yazılmaz.
    try:
        with urllib.request.urlopen(HEALTH_URL, timeout=1.5) as response:
            data = json.load(response)
        return isinstance(data, dict) and data.get("status") == "ok" and data.get("database") == "RadarPlatformGameDb"
    except (OSError, ValueError, urllib.error.URLError):
        return False


def python_environment():
    # Kameranın .venv ortamını değiştirme; PySerial/Tk olan Python'u bul.
    candidates = [Path(sys.executable).with_name("python.exe"),
                  Path(os.environ.get("LOCALAPPDATA", "")) / "Programs/Python/Python312/python.exe",
                  ROOT / ".venv/Scripts/python.exe"]
    for candidate in dict.fromkeys(candidates):
        if not candidate.is_file():
            continue
        try:
            result = subprocess.run(
                [str(candidate), "-c", "import serial, tkinter; from serial.tools.list_ports import comports; import json; print(json.dumps([p.device for p in comports() if p.vid == 0x1A86 and p.pid == 0x7523]))"],
                capture_output=True, text=True, timeout=8, creationflags=HIDDEN)
            if result.returncode == 0:
                gui = candidate.with_name("pythonw.exe")
                return (gui if gui.is_file() else candidate), json.loads(result.stdout)
        except (OSError, ValueError, subprocess.TimeoutExpired):
            continue
    raise RuntimeError("Python with PySerial and Tkinter was not found. No packages were changed.")


def unity_editor():
    version_file = UNITY_PROJECT / "ProjectSettings/ProjectVersion.txt"
    match = re.search(r"^m_EditorVersion: (\S+)", version_file.read_text(), re.MULTILINE)
    if not match:
        raise RuntimeError("Unity Editor version could not be read.")
    version = match.group(1)
    candidates = [Path(os.environ.get("NEON_UNITY_EDITOR", "")),
                  Path(os.environ.get("ProgramFiles", r"C:\Program Files")) /
                  "Unity/Hub/Editor" / version / "Editor/Unity.exe"]
    for candidate in candidates:
        if candidate.is_file():
            return candidate
    raise RuntimeError(f"Unity Editor {version} was not found. Set NEON_UNITY_EDITOR if installed elsewhere.")


def start_background(arguments, log_path, cwd=ROOT):
    # stdout/stderr yerel tmp altında kalır; görünür terminal açılmaz.
    with log_path.open("ab") as log:
        return subprocess.Popen([str(arg) for arg in arguments], cwd=cwd,
                                stdout=log, stderr=log, creationflags=HIDDEN)


class ProjectStarter:
    def __init__(self, notify):
        self.notify = notify
        self.logs = ROOT / "tmp" / "launcher"

    def run(self):
        self.logs.mkdir(parents=True, exist_ok=True)
        try:
            roles = existing_roles()
        except Exception as exc:
            self.notify("Launcher", str(exc), False)
            return
        # Bağımsız uygulamalar: SQL/API sorunu Unity veya radarın açılmasını engellemez.
        for name, action in (("Unity", self.open_unity), ("Radar", self.open_radar),
                             ("API", self.open_api)):
            try:
                action(roles)
            except Exception as exc:
                self.notify(name, str(exc), False)

    def open_api(self, roles):
        if api_health():
            self.notify("API", "Already running; database connection OK.", True)
            return
        if "API" not in roles:
            dotnet = shutil.which("dotnet")
            if not dotnet:
                raise RuntimeError("dotnet was not found. Install the project's .NET SDK.")
            # Hizmet zaten çalışıyorsa hiçbir işlem yapılmaz. Yetki yoksa yükseltme isteme.
            service = powershell("$s = Get-Service MSSQLSERVER -ErrorAction Stop; if ($s.Status -ne 'Running') { Start-Service MSSQLSERVER -ErrorAction Stop }")
            if service.returncode:
                self.notify("SQL Server", "Could not start MSSQLSERVER. Start it manually; Guest play is still available.", False)
            process = start_background([dotnet, "run", "--project", API_PROJECT,
                                        "--launch-profile", "http"], self.logs / "api.log")
        else:
            process = None
        self.notify("API", "Waiting for API / SQL health check...", None)
        deadline = time.monotonic() + 25
        while time.monotonic() < deadline:
            if api_health():
                self.notify("API", "Ready at localhost:5269; database connection OK.", True)
                return
            if process is not None and process.poll() is not None:
                break
            time.sleep(.5)
        self.notify("API", "Not ready yet. Check SQL Server and tmp/launcher/api.log; Guest play is available.", False)

    def open_unity(self, roles):
        if "Unity" in roles:
            self.notify("Unity", "Project is already open.", True)
            return
        start_background([unity_editor(), "-projectPath", UNITY_PROJECT,
                          "-logFile", self.logs / "unity.log"], self.logs / "unity-start.log")
        self.notify("Unity", "Editor launch requested. Wait for the project to load, then press Play.", True)

    def open_radar(self, roles):
        if "Radar" in roles:
            self.notify("Radar", "Counter window is already open; a second reader was not started.", True)
            return
        python, ports = python_environment()
        if len(ports) > 1:
            raise RuntimeError("Multiple CH340 adapters found. Leave only the radar adapter connected and retry.")
        # Portu yalnız numaralandırır; USB yokken de pencere açılır, Başlat kullanıcıdadır.
        port = ports[0] if ports else "COM5"
        stamp = datetime.now().strftime("%Y%m%d-%H%M%S-%f")
        start_background([python, "-u", *RADAR_OPTIONS, "--port", port],
                         self.logs / f"radar-{stamp}.log")
        self.notify("Radar", f"Counter window opened ({port}). Press Baslat when in position."
                    if ports else "Window opened; radar USB not found. Connect USB before Baslat. If COM changes, close the counter and use CHECK / OPEN AGAIN.", bool(ports))


def preflight():
    # Pencere/uygulama/hizmet açmadan kurulum kontrolü; test ve destek için.
    report = {"project": str(ROOT), "api_ready": api_health(), "roles": sorted(existing_roles())}
    for name, resolve in (("unity", unity_editor), ("radar_python", python_environment)):
        try:
            result = resolve()
            report[name] = ([str(result[0]), result[1]] if isinstance(result, tuple) else str(result))
        except Exception as exc:
            report[name] = {"error": str(exc)}
    print(json.dumps(report, ensure_ascii=False, indent=2))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true", help="Inspect setup without starting apps")
    args = parser.parse_args()
    if args.check:
        preflight()
        return
    import tkinter as tk
    from tkinter import ttk

    # Hızlı çift tıklamalar aynı projeye iki başlatıcı açmasın. Uygulamalar kapatılmaz.
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.CreateMutexW.argtypes = [ctypes.c_void_p, ctypes.c_bool, ctypes.c_wchar_p]
    kernel.CreateMutexW.restype = ctypes.c_void_p
    kernel.CloseHandle.argtypes = [ctypes.c_void_p]
    lock_name = "Local\\NeonLinkLauncher-" + hashlib.sha256(str(ROOT).lower().encode()).hexdigest()[:20]
    mutex = kernel.CreateMutexW(None, False, lock_name)
    if not mutex:
        raise OSError(ctypes.get_last_error(), "Launcher lock could not be created")
    if ctypes.get_last_error() == 183:
        kernel.CloseHandle(mutex)
        return
    try:
        root = tk.Tk()
        root.title("NEON / LINK — Launcher")
        root.geometry("720x460")
        root.minsize(650, 420)
        body = ttk.Frame(root, padding=24)
        body.pack(fill="both", expand=True)
        ttk.Label(body, text="NEON / LINK", font=("Segoe UI", 24, "bold")).pack(anchor="w")
        ttk.Label(body, text="API + Unity + Radar", font=("Segoe UI", 12)).pack(anchor="w", pady=(0, 16))
        status = tk.Text(body, height=10, wrap="word", state="disabled", font=("Segoe UI", 10))
        status.pack(fill="both", expand=True)
        ttk.Label(body, text="Unity: Play > RADAR DEMO > START RUN\nRadar: Baslat > wait for OYUN HAZIR > jump",
                  justify="left").pack(anchor="w", pady=12)
        messages = queue.Queue()
        worker = None
        closing = False

        def notify(name, text, ready):
            messages.put((name, text, ready))

        def start():
            nonlocal worker
            if worker is not None and worker.is_alive():
                return
            button.config(state="disabled")
            status.config(state="normal")
            status.delete("1.0", "end")
            status.config(state="disabled")
            worker = threading.Thread(target=ProjectStarter(notify).run, daemon=True)
            worker.start()

        def poll():
            if closing:
                return
            while not messages.empty():
                name, text, ready = messages.get_nowait()
                prefix = "OK" if ready is True else "CHECK" if ready is False else "WAIT"
                status.config(state="normal")
                status.insert("end", f"[{prefix}] {name}: {text}\n")
                status.see("end")
                status.config(state="disabled")
            if worker is not None and not worker.is_alive():
                button.config(state="normal")
            root.after(100, poll)

        def close():
            nonlocal closing
            # Açılış ortasında işçi öldürülüp bir sonraki tıklamada kopya açılmasın.
            if worker is not None and worker.is_alive():
                root.bell()
                return
            closing = True
            root.destroy()

        button = ttk.Button(body, text="CHECK / OPEN AGAIN", command=start)
        button.pack(anchor="w")
        ttk.Label(body, text="Closing this launcher leaves the game and radar windows open.").pack(anchor="w", pady=(8, 0))
        root.protocol("WM_DELETE_WINDOW", close)
        root.after(100, start)
        root.after(100, poll)
        root.mainloop()
    finally:
        kernel.CloseHandle(mutex)


if __name__ == "__main__":
    main()
