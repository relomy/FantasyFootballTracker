"""Behavior tests for scripts/check-partial-classes.sh, run against temporary Git repositories."""

import subprocess
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "check-partial-classes.sh"
BASELINED = "FantasyFootball.Api/Baselined.cs"


class PartialClassCheckerTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        subprocess.run(["git", "init", "-q"], cwd=self.root, check=True)

    def tearDown(self):
        self.temporary.cleanup()

    def check(self, name, text, baseline=()):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text)
        subprocess.run(["git", "add", name], cwd=self.root, check=True)
        return subprocess.run(["sh", str(self.script(baseline))], cwd=self.root, capture_output=True, text=True)

    def script(self, baseline):
        """The script itself, or a copy whose baseline lists the given files (the real one is empty)."""
        if not baseline:
            return SCRIPT
        source = SCRIPT.read_text()
        empty = "baseline='\n'"
        self.assertIn(empty, source)
        copy = self.root.parent / f"{self.root.name}-check.sh"
        copy.write_text(source.replace(empty, "baseline='\n" + "\n".join(baseline) + "\n'"))
        self.addCleanup(copy.unlink)
        return copy

    def test_passes_without_partial_types(self):
        self.assertEqual(self.check("FantasyFootball.Api/A.cs", "public sealed class A { }\n").returncode, 0)

    def test_fails_on_a_partial_class_and_names_its_location(self):
        result = self.check("FantasyFootball.Api/A.cs", "x\npublic sealed partial class A { }\n")
        self.assertEqual(result.returncode, 1)
        self.assertIn("FantasyFootball.Api/A.cs:2:", result.stderr)

    def test_fails_on_a_partial_record_and_struct(self):
        self.assertEqual(self.check("FantasyFootball.Api/A.cs", "public partial record A;\n").returncode, 1)
        self.assertEqual(self.check("FantasyFootball.Api/B.cs", "partial struct B { }\n").returncode, 1)

    def test_allows_a_generated_regex_file(self):
        text = "public static partial class V { [GeneratedRegex(\"a\")] static partial Regex R(); }\n"
        self.assertEqual(self.check("FantasyFootball.Application/V.cs", text).returncode, 0)

    def test_allows_a_logger_message_file(self):
        text = "public static partial class L { [LoggerMessage(1)] static partial void M(); }\n"
        self.assertEqual(self.check("FantasyFootball.Application/L.cs", text).returncode, 0)

    def test_allows_program(self):
        self.assertEqual(self.check("FantasyFootball.Api/Program.cs", "public partial class Program { }\n").returncode, 0)

    def test_ignores_tests_and_other_projects(self):
        self.assertEqual(self.check("tests/A.Tests/A.cs", "public partial class A { }\n").returncode, 0)

    def test_the_baseline_is_empty(self):
        self.assertEqual(self.check(BASELINED, "public sealed partial class A { }\n").returncode, 1)

    def test_allows_a_baselined_file_while_it_still_holds_a_partial(self):
        result = self.check(BASELINED, "public sealed partial class A { }\n", baseline=[BASELINED])
        self.assertEqual(result.returncode, 0)

    def test_fails_when_a_baselined_file_no_longer_holds_a_partial(self):
        result = self.check(BASELINED, "public sealed class A { }\n", baseline=[BASELINED])
        self.assertEqual(result.returncode, 1)
        self.assertIn("remove it from the baseline", result.stderr)

    def test_ignores_the_word_partial_in_other_uses(self):
        self.assertEqual(self.check("FantasyFootball.Api/A.cs", "// a partial class is banned\nvar partialClass = 1;\n").returncode, 0)


if __name__ == "__main__":
    unittest.main()
