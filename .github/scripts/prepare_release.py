#!/usr/bin/env python3
"""Edit the version and changelog for a release. Used by release.yml.

    prepare_release.py bump patch|minor|major NOTES_FILE
    prepare_release.py notes vX.Y.Z NOTES_FILE

"bump" updates VERSION_FILES and CHANGELOG.md and writes the notes. "notes" only
writes the notes of a version already in the changelog. This script only edits
files; git and publishing belong to the workflow. Standard library only.
"""
import datetime
import os
import re
import sys

# (path, pattern) with the version as group 1. The first entry is the source of
# the current version. Each pattern must match exactly once in its file.
VERSION_FILES = [
    ("Directory.Build.props", r"<VersionPrefix>(.+?)</VersionPrefix>"),
]
CHANGELOG = "CHANGELOG.md"
SEMVER = r"(\d+)\.(\d+)\.(\d+)"
LINK = r"^\[" + SEMVER + r"\]: "


def read(path):
    """The text with \\n line ends, and the line end the file uses."""
    with open(path, encoding="utf-8", newline="") as f:
        text = f.read()
    return text.replace("\r\n", "\n"), "\r\n" if "\r\n" in text else "\n"


def write(path, text, eol="\n"):
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text.replace("\n", eol))


def next_version(current, bump):
    m = re.fullmatch(SEMVER, current)
    if not m:
        sys.exit("current version %r is not X.Y.Z" % current)
    major, minor, patch = map(int, m.groups())
    if bump == "major":
        return "%d.0.0" % (major + 1)
    if bump == "minor":
        return "%d.%d.0" % (major, minor + 1)
    if bump == "patch":
        return "%d.%d.%d" % (major, minor, patch + 1)
    sys.exit("bump must be patch, minor or major, not %r" % bump)


def find_version(path, pattern, text):
    found = list(re.finditer(pattern, text, re.M))
    if len(found) != 1:
        sys.exit("%s: expected one match for %s, found %d" % (path, pattern, len(found)))
    return found[0]


def section(text, name):
    """(start, end) of the body below "## [name]"."""
    head = re.search(r"^## \[%s\].*$" % re.escape(name), text, re.M)
    if not head:
        sys.exit("%s has no \"## [%s]\" heading" % (CHANGELOG, name))
    end = re.compile(r"^## \[|" + LINK, re.M).search(text, head.end())
    return head.end(), end.start() if end else len(text)


def release_changelog(text, version, date, url):
    """(new text, notes): move Unreleased into a section for version."""
    if re.search(r"^## \[%s\]" % re.escape(version), text, re.M):
        sys.exit("%s already has a section for %s" % (CHANGELOG, version))
    start, end = section(text, "Unreleased")
    notes = text[start:end].strip()
    if not notes:
        sys.exit("nothing to release: the Unreleased section is empty")
    rest = text[end:]
    text = "%s\n\n## [%s] - %s\n\n%s\n\n" % (text[:start], version, date, notes)
    if url:
        link = "[%s]: %s/releases/tag/v%s\n" % (version, url, version)
        first = re.search(LINK, rest, re.M)
        if first:
            rest = rest[:first.start()] + link + rest[first.start():]
        else:
            rest = (rest.rstrip("\n") + "\n\n" if rest.strip() else "") + link
    return (text + rest).rstrip("\n") + "\n", notes


def bump_files(bump, date, url):
    """Edit everything and return (version, notes). Checks all before writing."""
    path, pattern = VERSION_FILES[0]
    current = find_version(path, pattern, read(path)[0]).group(1)
    version = next_version(current, bump)
    edits = {}
    for path, pattern in VERSION_FILES:
        text, eol = edits.get(path) or read(path)
        m = find_version(path, pattern, text)
        if m.group(1) != current:
            sys.exit("%s has version %s, expected %s" % (path, m.group(1), current))
        edits[path] = text[:m.start(1)] + version + text[m.end(1):], eol
    text, eol = read(CHANGELOG)
    text, notes = release_changelog(text, version, date, url)
    edits[CHANGELOG] = text, eol
    for path, (text, eol) in edits.items():
        write(path, text, eol)
    return version, notes


def main(argv):
    if len(argv) != 3 or argv[0] not in ("bump", "notes"):
        sys.exit(__doc__)
    mode, arg, notes_file = argv
    if mode == "bump":
        repo = os.environ.get("GITHUB_REPOSITORY")
        url = repo and "%s/%s" % (os.environ.get("GITHUB_SERVER_URL", "https://github.com"), repo)
        version, notes = bump_files(arg, datetime.date.today().isoformat(), url)
    else:
        if not re.fullmatch("v" + SEMVER, arg):
            sys.exit("tag must be vX.Y.Z, not %r" % arg)
        version = arg[1:]
        text = read(CHANGELOG)[0]
        start, end = section(text, version)
        notes = text[start:end].strip()
    write(notes_file, notes + "\n")
    print("version %s\n\n%s" % (version, notes))
    if os.environ.get("GITHUB_OUTPUT"):
        files = " ".join(sorted({path for path, _ in VERSION_FILES} | {CHANGELOG}))
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as f:
            f.write("version=%s\ntag=v%s\nfiles=%s\n" % (version, version, files))


if __name__ == "__main__":
    main(sys.argv[1:])
