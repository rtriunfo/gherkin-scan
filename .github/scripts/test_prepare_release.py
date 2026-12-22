"""Tests for prepare_release.py: python3 -m unittest discover -s .github/scripts"""
import os
import tempfile
import unittest

import prepare_release as pr

LOG = "# Changelog\n\n## [Unreleased]\n\n- New thing\n\n## [1.0.0] - 2026-01-01\n\n- First\n"
OLD_LINK = "\n[1.0.0]: https://x/releases/tag/v1.0.0\n"


class PrepareRelease(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.addCleanup(os.chdir, os.getcwd())
        self.addCleanup(setattr, pr, "VERSION_FILES", pr.VERSION_FILES)
        os.chdir(tmp.name)
        pr.VERSION_FILES = [("v.txt", r"^version = (.+)$")]
        pr.write("v.txt", "name = a\nversion = 1.0.0\n")
        pr.write(pr.CHANGELOG, LOG + OLD_LINK)

    def bump(self, kind="minor"):
        return pr.bump_files(kind, "2026-02-03", "https://x")

    def test_bumps(self):
        self.assertEqual([pr.next_version("1.2.3", b) for b in ("patch", "minor", "major")],
                         ["1.2.4", "1.3.0", "2.0.0"])
        for args in (("1.2", "patch"), ("1.2.3", "huge")):
            with self.assertRaises(SystemExit):
                pr.next_version(*args)

    def test_release(self):
        self.assertEqual(self.bump(), ("1.1.0", "- New thing"))
        self.assertEqual(pr.read("v.txt")[0], "name = a\nversion = 1.1.0\n")
        self.assertEqual(pr.read(pr.CHANGELOG)[0], LOG.replace(
            "- New thing", "## [1.1.0] - 2026-02-03\n\n- New thing")
            + "\n[1.1.0]: https://x/releases/tag/v1.1.0" + OLD_LINK)

    def test_second_release_is_refused(self):
        self.bump()
        with self.assertRaisesRegex(SystemExit, "nothing to release"):
            self.bump()

    def test_first_release_adds_a_link(self):
        pr.write(pr.CHANGELOG, "# Changelog\n\n## [Unreleased]\n\n- First\n")
        self.bump()
        self.assertEqual(pr.read(pr.CHANGELOG)[0],
                         "# Changelog\n\n## [Unreleased]\n\n## [1.1.0] - 2026-02-03\n\n- First\n\n"
                         "[1.1.0]: https://x/releases/tag/v1.1.0\n")

    def test_failure_changes_nothing(self):
        pr.write(pr.CHANGELOG, "# Changelog\n")
        with self.assertRaisesRegex(SystemExit, "Unreleased"):
            self.bump()
        self.assertIn("1.0.0", pr.read("v.txt")[0])

    def test_version_files_must_agree(self):
        pr.VERSION_FILES.append(("w.txt", r"^(.+)$"))
        pr.write("w.txt", "0.9.0\n")
        with self.assertRaisesRegex(SystemExit, "expected 1.0.0"):
            self.bump()

    def test_keeps_windows_line_ends(self):
        pr.write(pr.CHANGELOG, LOG, "\r\n")
        self.bump()
        with open(pr.CHANGELOG, "rb") as f:
            data = f.read()
        self.assertEqual(data.count(b"\n"), data.count(b"\r\n"))

    def test_notes_of_an_existing_version(self):
        pr.main(["notes", "v1.0.0", "notes.md"])
        self.assertEqual(pr.read("notes.md")[0], "- First\n")


if __name__ == "__main__":
    unittest.main()
