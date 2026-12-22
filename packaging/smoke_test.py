#!/usr/bin/env python3
"""Install, run, update and uninstall real release archives on this machine.

    python3 packaging/smoke_test.py NEW_FOLDER OLD_FOLDER [--json FILE]

Each folder holds this platform's archive from build.py; OLD_FOLDER's has a lower version. The update
comes from a local server that behaves like GitHub releases. On macOS everything happens in a temporary
home folder. On Windows the real user profile and PATH are changed, so there it only runs in CI.
"""
import argparse
import glob
import hashlib
import http.server
import os
import re
import shutil
import subprocess
import tarfile
import tempfile
import threading
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WINDOWS = os.name == "nt"
PLATFORM, EXTENSION = ("win-x64", ".zip") if WINDOWS else ("osx-arm64", ".tar.gz")


def run(*command, env, expect=0):
    result = subprocess.run(command, env=env, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, timeout=120)
    output = result.stdout.decode("utf-8", "replace").strip()
    if result.returncode != expect:
        raise SystemExit("exit %d, expected %d: %s\n%s" % (result.returncode, expect, command, output))
    return output


def check(condition, message):
    if not condition:
        raise SystemExit("FAILED: " + message)
    print("ok: " + message, flush=True)


def find(folder):
    found = glob.glob(os.path.join(folder, "gherkin-scan-*-" + PLATFORM + EXTENSION))
    if len(found) != 1:
        raise SystemExit("expected one %s archive in %s, found %s" % (PLATFORM, folder, found))
    return found[0], re.search(r"gherkin-scan-(\d+\.\d+\.\d+)-", os.path.basename(found[0])).group(1)


def extract(archive, to):
    if WINDOWS:
        with zipfile.ZipFile(archive) as z:
            z.extractall(to)
    else:
        with tarfile.open(archive) as t:
            t.extractall(to, filter="data")
    return os.path.join(to, os.path.basename(archive)[:-len(EXTENSION)])


def serve(archive, version):
    with open(archive, "rb") as f:
        body = f.read()
    name = os.path.basename(archive)
    sums = "%s  %s\n" % (hashlib.sha256(body).hexdigest(), name)
    files = {"/releases/tag/v" + version: b"release page",
             "/releases/download/v%s/%s" % (version, name): body,
             "/releases/download/v%s/SHA256SUMS.txt" % version: sums.encode()}

    class Handler(http.server.BaseHTTPRequestHandler):
        def do_GET(self):
            data = files.get(self.path, b"")
            latest = self.path == "/releases/latest"
            self.send_response(302 if latest else 200 if data else 404)
            if latest:
                self.send_header("Location", "/releases/tag/v" + version)
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)

        def log_message(self, *args):
            pass

    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    return server


def user_path():
    import winreg
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as key:
        try:
            return winreg.QueryValueEx(key, "Path")[0]
        except FileNotFoundError:
            return ""


def test(shell, new, old, tmp, url, json_file):
    print("== " + (shell or "sh"), flush=True)
    (new_archive, new_version), (old_archive, old_version) = new, old
    env = dict(os.environ, GHERKIN_SCAN_RELEASES_URL=url)
    if WINDOWS:
        home = env["USERPROFILE"]
        folder = os.path.join(env["LOCALAPPDATA"], "Programs", "gherkin-scan")
        exe = os.path.join(folder, "gherkin-scan.exe")
        command = exe
        tool = os.path.join(home, ".dotnet", "tools", "gherkin-scan.exe")
        path_before = user_path()
        env.pop("PSModulePath", None)  # PowerShell 7's value breaks 5.1

        def install(source, *args, **kw):
            return run(shell, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                       os.path.join(source, "install.ps1"), *args, env=env, **kw)
        uninstall = "-Uninstall"
    else:
        home = os.path.join(tmp, "home with space")
        os.makedirs(home)
        env["HOME"] = home
        folder = os.path.join(home, ".local", "share", "gherkin-scan")
        exe = os.path.join(folder, "gherkin-scan")
        command = os.path.join(home, ".local", "bin", "gherkin-scan")
        tool = os.path.join(home, ".dotnet", "tools", "gherkin-scan")

        def install(source, *args, **kw):
            return run(os.path.join(source, "install.sh"), *args, env=env, **kw)
        uninstall = "--uninstall"

    skills = [os.path.join(home, p, "skills", "gherkin-review") for p in (".claude", ".copilot")]
    extracted = os.path.join(tmp, "extracted " + (shell or "sh"))
    new_source = extract(new_archive, extracted)
    old_source = extract(old_archive, extracted)

    if os.path.exists(tool):
        raise SystemExit("remove the .NET tool first: " + tool)
    os.makedirs(os.path.dirname(tool), exist_ok=True)
    open(tool, "w").close()
    try:
        output = install(old_source, expect=1)
    finally:
        os.remove(tool)
    check("dotnet tool uninstall" in output and not os.path.exists(exe), "refuses to install next to a .NET tool")

    install(old_source)
    check(run(command, "--version", env=env) == old_version, "installs " + old_version)
    check(all(os.path.isfile(os.path.join(s, "SKILL.md")) for s in skills), "installs the skill")
    if WINDOWS:
        check(user_path().split(";").count(folder) == 1, "adds the user PATH entry")

    check("--update" in run(command, "--check-update", env=env), "sees the newer version")
    for skill in skills:
        open(os.path.join(skill, "stale.md"), "w").close()
    run(command, "--update", env=env)
    check(run(command, "--version", env=env) == new_version, "updates itself to " + new_version)
    check(all(os.listdir(s) == ["SKILL.md"] for s in skills), "updates the skill")
    check("up to date" in run(command, "--update", env=env), "does not update twice")

    report = run(command, os.path.join(ROOT, "samples", "corpus"), "--format", "json", env=env)
    check('"schemaVersion": 1' in report, "scans the corpus")
    if json_file:
        run(command, os.path.join(ROOT, "samples", "corpus"), "--format", "json", "--out", json_file, env=env)

    install(new_source)
    if WINDOWS:
        check(user_path().split(";").count(folder) == 1, "reinstalling does not repeat the PATH entry")
    install(new_source, uninstall)
    check(not os.path.lexists(command) and not os.path.exists(folder)
          and not any(os.path.exists(s) for s in skills), "uninstalls everything")
    if WINDOWS:
        check([p for p in user_path().split(";") if p] == [p for p in path_before.split(";") if p], "restores the user PATH")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("new")
    parser.add_argument("old")
    parser.add_argument("--json")
    args = parser.parse_args()
    if WINDOWS and os.environ.get("CI") != "true":
        raise SystemExit("On Windows this changes the user profile, so it only runs in CI.")
    new, old = find(args.new), find(args.old)
    server = serve(*new)
    url = "http://127.0.0.1:%d/releases" % server.server_port
    tmp = tempfile.mkdtemp(prefix="gherkin-scan-smoke-")
    try:
        for shell in ("powershell", "pwsh") if WINDOWS else (None,):
            test(shell, new, old, tmp, url, args.json)
    finally:
        server.shutdown()
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    main()
