"""Canaries for the ADR-number and glossary checkers: each gets a known violation and must fail."""

import subprocess
import tempfile
import unittest
from pathlib import Path


SCRIPTS = Path(__file__).resolve().parents[1] / "scripts"


def run(script, cwd, *args):
    return subprocess.run(
        ["sh", str(SCRIPTS / script), *args], cwd=cwd, capture_output=True, text=True
    )


class DocCheckerTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)

    def tearDown(self):
        self.temporary.cleanup()

    def test_adr_numbers_fail_on_a_shared_number(self):
        subprocess.run(["git", "init", "-q"], cwd=self.root, check=True)
        adr = self.root / "docs" / "adr"
        adr.mkdir(parents=True)
        (adr / "0002-other.md").write_text("# Other\n")
        (adr / "0003-first.md").write_text("# First\n")
        (adr / "3-second.md").write_text("# Second\n")

        result = run("check-adr-numbers.sh", self.root)

        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn("ADR number 3 is used by more than one file", result.stderr)
        self.assertIn("docs/adr/3-second.md", result.stderr)

    def test_glossary_fails_on_a_code_span_in_a_term_heading(self):
        glossary = self.root / "GLOSSARY.md"
        glossary.write_text(
            "# Glossary\n\n**Roster**: fine.\n\n- **Player detail (`PlayerDetail`)**: bad.\n"
        )

        result = run("check-glossary.sh", self.root, str(glossary))

        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn(":5: term heading holds a code span", result.stderr)


if __name__ == "__main__":
    unittest.main()
