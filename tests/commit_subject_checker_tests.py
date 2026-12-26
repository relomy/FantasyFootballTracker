"""Behavior tests for scripts/check-commit-subject.sh and the commit-msg hook that runs it."""

import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "scripts" / "check-commit-subject.sh"


DEPENDABOT = "dependabot[bot]"


def check(subject, author=""):
    return subprocess.run(
        ["sh", str(SCRIPT), subject],
        capture_output=True,
        text=True,
        env={**os.environ, "SUBJECT_AUTHOR": author},
    )


class CommitSubjectCheckerTests(unittest.TestCase):
    def test_accepts_the_semantic_shapes(self):
        for subject in (
            "feat: add thing",
            "fix(api): restart the API (#246) (#247)",
            "ci(pr-title): run thing",
            "fixup! docs: describe thing",
            'Revert "Add thing"',
            "Merge branch 'main' into topic",
        ):
            with self.subTest(subject=subject):
                self.assertEqual(check(subject).returncode, 0)

    def test_rejects_other_shapes_and_names_the_format(self):
        for subject in (
            "",
            "Add thing",
            "Player page: add thing",
            "feature: add thing",
            "fix: Repair thing",
            "fix:repair thing",
            "fix: repair thing.",
            "fix: repair thing (#abc)",
        ):
            with self.subTest(subject=subject):
                result = check(subject)
                self.assertEqual(result.returncode, 1)
                self.assertIn("type(scope): lowercase summary", result.stderr)

    def test_accepts_bump_from_dependabot_only(self):
        for subject in (
            "chore: Bump xunit from 2.9.2 to 2.9.3",
            "chore(deps): Bump the nuget-minor-and-patch group with 13 updates",
        ):
            with self.subTest(subject=subject):
                self.assertEqual(check(subject, DEPENDABOT).returncode, 0)
                self.assertEqual(check(subject).returncode, 1)
                self.assertEqual(check(subject, "relomy").returncode, 1)

    def test_holds_dependabot_to_the_rest_of_the_rule(self):
        for subject in (
            "Bump xunit",
            "build: Bump xunit",
            "chore: Update xunit",
            "chore: Bump xunit.",
            "feat: Bump xunit",
        ):
            with self.subTest(subject=subject):
                self.assertEqual(check(subject, DEPENDABOT).returncode, 1)

    def test_pr_title_workflow_names_the_author(self):
        workflow = (ROOT / ".github" / "workflows" / "pr-title.yml").read_text()
        self.assertIn("SUBJECT_AUTHOR: ${{ github.event.pull_request.user.login }}", workflow)

    def test_hook_blocks_a_commit_with_a_bad_subject(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            shutil.copytree(ROOT / ".githooks", root / ".githooks")
            (root / "scripts").mkdir()
            shutil.copy(SCRIPT, root / "scripts")
            # Only the subject hook is under test.
            (root / ".githooks" / "pre-commit").unlink()

            def git(*args):
                return subprocess.run(["git", *args], cwd=root, capture_output=True, text=True)

            git("init", "-q")
            git("config", "core.hooksPath", ".githooks")
            git("config", "user.name", "test")
            git("config", "user.email", "test@example.com")

            self.assertNotEqual(git("commit", "--allow-empty", "-m", "Add thing").returncode, 0)
            self.assertEqual(git("commit", "--allow-empty", "-m", "feat: add thing").returncode, 0)


if __name__ == "__main__":
    unittest.main()
