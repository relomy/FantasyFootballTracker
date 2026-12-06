"""Behavior tests for scripts/check-long-ids.sh, run against temporary Git repositories."""

import subprocess
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "check-long-ids.sh"
# Built at runtime so this file holds no long digit run itself.
REAL_LOOKING = "7" * 18
FAKE = "1" + "0" * 15 + "001"


class LongIdCheckerTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        subprocess.run(["git", "init", "-q"], cwd=self.root, check=True)

    def tearDown(self):
        self.temporary.cleanup()

    def check(self, name, text, binary=False):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        if binary:
            path.write_bytes(text.encode() + b"\0")
        else:
            path.write_text(text)
        subprocess.run(["git", "add", name], cwd=self.root, check=True)
        return subprocess.run(["sh", str(SCRIPT)], cwd=self.root, capture_output=True, text=True)

    def test_passes_without_long_numbers(self):
        self.assertEqual(self.check("a.txt", "league 123456 and 12345678901234\n").returncode, 0)

    def test_fails_on_a_real_looking_id_and_names_its_location(self):
        result = self.check("src/a.cs", f'x\nvar id = "{REAL_LOOKING}";\n')
        self.assertEqual(result.returncode, 1)
        self.assertIn("src/a.cs:2:", result.stderr)

    def test_fails_at_fifteen_digits(self):
        self.assertEqual(self.check("a.txt", "7" * 15).returncode, 1)

    def test_fails_at_twenty_digits(self):
        self.assertEqual(self.check("a.txt", "7" * 20).returncode, 1)

    def test_ignores_runs_longer_than_twenty_digits(self):
        self.assertEqual(self.check("a.txt", "7" * 21).returncode, 0)

    def test_allows_fake_fixture_ids(self):
        self.assertEqual(self.check("a.txt", f"{FAKE} {FAKE[:-1]}9\n").returncode, 0)

    def test_fake_prefix_does_not_allow_a_longer_id(self):
        self.assertEqual(self.check("a.txt", FAKE + "1").returncode, 1)

    def test_fake_prefix_does_not_allow_a_different_leading_digit(self):
        self.assertEqual(self.check("a.txt", "2" + FAKE[1:]).returncode, 1)

    def test_skips_lockfiles(self):
        self.assertEqual(self.check("web/package-lock.json", REAL_LOOKING).returncode, 0)

    def test_skips_binaries(self):
        self.assertEqual(self.check("img.bin", REAL_LOOKING, binary=True).returncode, 0)


if __name__ == "__main__":
    unittest.main()
