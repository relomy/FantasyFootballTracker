"""Behavior tests for the token-budget command-line checker."""

import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "check-token-budget.sh"


class TokenBudgetCheckerTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.git("init", "-q")
        self.git("config", "user.name", "Token Budget Tests")
        self.git("config", "user.email", "token-budget@example.invalid")

    def tearDown(self):
        self.temporary.cleanup()

    def git(self, *args):
        return subprocess.run(
            ["git", *args], cwd=self.root, check=True, capture_output=True
        )

    def write(self, name, data):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data if isinstance(data, bytes) else data.encode())
        return path

    def stage(self, name, data):
        self.write(name, data)
        self.git("add", "--", name)

    def commit(self):
        self.git("commit", "--allow-empty", "-qm", "seed")

    def check(self, *args):
        return subprocess.run(
            ["sh", str(SCRIPT), *args],
            cwd=self.root,
            capture_output=True,
            text=True,
        )

    def test_staged_file_at_exact_limit_passes(self):
        self.stage("exact.txt", b"x" * 20_000)

        result = self.check()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(result.stderr, "")

    def test_staged_file_one_token_over_reports_actionable_size(self):
        self.stage("src/oversized file.cs", b"x" * 20_001)

        result = self.check()

        self.assertEqual(result.returncode, 1)
        self.assertIn("src/oversized file.cs", result.stderr)
        self.assertIn("5001 tokens", result.stderr)
        self.assertIn("limit 5000", result.stderr)
        self.assertIn("over by 1", result.stderr)

    def test_staged_check_uses_index_bytes_instead_of_worktree_bytes(self):
        self.stage("content.txt", b"x" * 20_001)
        (self.root / "content.txt").write_bytes(b"small unstaged edit")

        result = self.check()

        self.assertEqual(result.returncode, 1)
        self.assertIn("content.txt: estimated 5001 tokens", result.stderr)

    def test_staged_check_ignores_large_worktree_edit_when_index_is_small(self):
        self.stage("content.txt", b"small staged content")
        (self.root / "content.txt").write_bytes(b"x" * 20_001)

        result = self.check()

        self.assertEqual(result.returncode, 0, result.stderr)

    def test_staged_check_skips_generated_lockfile_binary_and_deleted_paths(self):
        self.stage(".gitattributes", "generated/* linguist-generated\n")
        self.stage("generated/output.cs", b"x" * 24_000)
        self.stage("web/package-lock.json", b"x" * 24_000)
        self.stage("assets/image.bin", b"\x00" * 24_000)
        self.stage("removed.txt", b"x" * 24_000)
        self.commit()
        self.git("rm", "-q", "removed.txt")

        result = self.check()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(result.stderr, "")

    def test_staged_copy_and_rename_destinations_are_checked(self):
        self.stage("copy-source.txt", b"c" * 20_001)
        self.stage("rename-source.txt", b"r" * 20_001)
        self.commit()
        shutil.copyfile(self.root / "copy-source.txt", self.root / "copy destination.txt")
        self.git("add", "--", "copy destination.txt")
        self.git("mv", "rename-source.txt", "rename destination.txt")

        result = self.check()

        self.assertEqual(result.returncode, 1)
        self.assertIn("copy destination.txt: estimated 5001 tokens", result.stderr)
        self.assertIn("rename destination.txt: estimated 5001 tokens", result.stderr)

    def test_explicit_paths_check_worktree_files_with_spaces(self):
        self.write("docs/oversized page.md", b"x" * 20_001)

        result = self.check("docs/oversized page.md")

        self.assertEqual(result.returncode, 1)
        self.assertIn("docs/oversized page.md: estimated 5001 tokens", result.stderr)

    def test_tracked_mode_checks_every_tracked_file_and_ignores_untracked_files(self):
        self.stage("tracked.txt", b"small")
        self.stage("small.bin", b"small")
        self.commit()
        (self.root / "tracked.txt").write_bytes(b"x" * 20_001)
        (self.root / "untracked.txt").write_bytes(b"x" * 24_000)

        result = self.check("--tracked")

        self.assertEqual(result.returncode, 1)
        self.assertIn("tracked.txt: estimated 5001 tokens", result.stderr)
        self.assertNotIn("untracked.txt", result.stderr)

    def test_tracked_mode_passes_for_a_clean_tree(self):
        self.stage("maintained.txt", b"x" * 20_000)
        self.commit()

        result = self.check("--tracked")

        self.assertEqual(result.returncode, 0, result.stderr)

    def test_staged_modification_is_checked(self):
        self.stage("modified.txt", b"small")
        self.commit()
        self.stage("modified.txt", b"x" * 20_001)

        result = self.check()

        self.assertEqual(result.returncode, 1)
        self.assertIn("modified.txt: estimated 5001 tokens", result.stderr)

    def test_staged_and_tracked_modes_check_paths_containing_newlines(self):
        name = "docs/oversized\npage with spaces.md"
        self.stage(name, b"x" * 20_001)

        staged = self.check()

        self.assertEqual(staged.returncode, 1)
        self.assertIn(f"{name}: estimated 5001 tokens", staged.stderr)

        self.commit()

        tracked = self.check("--tracked")

        self.assertEqual(tracked.returncode, 1)
        self.assertIn(f"{name}: estimated 5001 tokens", tracked.stderr)


if __name__ == "__main__":
    unittest.main()
