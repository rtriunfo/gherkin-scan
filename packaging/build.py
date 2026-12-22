#!/usr/bin/env python3
"""Build the release archives: python3 packaging/build.py OUT_FOLDER [--version X.Y.Z] [--platform P]...

Each archive holds a self-contained executable, the gherkin-review skill, an installer and the README.
Every platform can be built on any OS. Standard library only.
"""
import argparse
import os
import re
import shutil
import subprocess
import tarfile
import tempfile
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLATFORMS = ("win-x64", "osx-arm64")


def source_version():
    with open(os.path.join(ROOT, "Directory.Build.props"), encoding="utf-8") as f:
        return re.search(r"<VersionPrefix>(.+?)</VersionPrefix>", f.read()).group(1)


def build(platform, version, out):
    windows = platform.startswith("win-")
    exe = "gherkin-scan.exe" if windows else "gherkin-scan"
    installer = "install.ps1" if windows else "install.sh"
    name = "gherkin-scan-%s-%s" % (version, platform)
    with tempfile.TemporaryDirectory() as tmp:
        published = os.path.join(tmp, "publish")
        subprocess.run(
            ["dotnet", "publish", os.path.join(ROOT, "src", "GherkinScan.Cli", "GherkinScan.Cli.csproj"),
             "-c", "Release", "-r", platform, "--self-contained", "--nologo", "-o", published,
             "-p:VersionPrefix=" + version, "-p:PublishSingleFile=true", "-p:DebugType=none"],
            check=True, stdin=subprocess.DEVNULL)
        if os.listdir(published) != [exe]:
            raise SystemExit("expected only %s, found %s" % (exe, os.listdir(published)))
        folder = os.path.join(tmp, name)
        os.makedirs(os.path.join(folder, "skill"))
        shutil.copyfile(os.path.join(published, exe), os.path.join(folder, exe))
        shutil.copyfile(os.path.join(ROOT, "packaging", installer), os.path.join(folder, installer))
        shutil.copyfile(os.path.join(ROOT, "README.md"), os.path.join(folder, "README.md"))
        shutil.copytree(os.path.join(ROOT, ".claude", "skills", "gherkin-review"),
                        os.path.join(folder, "skill", "gherkin-review"))
        if windows:
            archive = os.path.join(out, name + ".zip")
            with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as z:
                for parent, _, files in sorted(os.walk(folder)):
                    for file in sorted(files):
                        path = os.path.join(parent, file)
                        z.write(path, os.path.relpath(path, tmp))
        else:
            def clean(info):
                info.uid = info.gid = 0
                info.uname = info.gname = ""
                runs = info.isdir() or os.path.basename(info.name) in (exe, installer)
                info.mode = 0o755 if runs else 0o644
                return info
            archive = os.path.join(out, name + ".tar.gz")
            with tarfile.open(archive, "w:gz") as t:
                t.add(folder, name, filter=clean)
    print("Built %s (%.1f MB)" % (archive, os.path.getsize(archive) / 1e6))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("out")
    parser.add_argument("--version", default=source_version())
    parser.add_argument("--platform", action="append", choices=PLATFORMS)
    args = parser.parse_args()
    out = os.path.abspath(args.out)
    os.makedirs(out, exist_ok=True)
    for platform in args.platform or PLATFORMS:
        build(platform, args.version, out)


if __name__ == "__main__":
    main()
