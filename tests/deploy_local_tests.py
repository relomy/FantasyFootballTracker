"""Behavior tests for scripts/deploy-local.sh, run against a temporary live checkout.

Fake launchctl, npm, dotnet, curl and sleep come first on PATH. Each records its arguments and
working directory, then answers as the test configured it. HOME points into the temporary
directory, so nothing reaches the real launchd jobs, LaunchAgents folder or live checkout.
"""

import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "deploy-local.sh"
FAKED_TOOLS = ("launchctl", "npm", "dotnet", "curl", "sleep")
WEB_LABEL = "com.relomy.fantasyfootball-web"
API_LABEL = "com.relomy.fantasyfootball-api"
SITE = "http://127.0.0.1:5173/"
HEALTH = "http://127.0.0.1:5173/api/health"

FAKE_TOOL = """#!{python}
import json, os, sys
from pathlib import Path

fakes = Path(__file__).resolve().parent
name = Path(__file__).name
with open(fakes / "calls.jsonl", "a") as log:
    log.write(json.dumps({{"tool": name, "args": sys.argv[1:], "cwd": os.getcwd()}}) + "\\n")
config = json.loads((fakes / "config.json").read_text()).get(name, {{}})
sys.stdout.write(config.get("stdout", ""))
sys.exit(config.get("exit", 0))
"""

SEED_FILES = {
    "README.md": "seed\n",
    "web/package.json": "{}\n",
    "web/package-lock.json": "{}\n",
    "web/vite.config.ts": "export default {}\n",
    "FantasyFootball.Api/Program.cs": "// api\n",
    "FantasyFootball.Api/appsettings.Development.json": "{}\n",
}
HOST_CONFIG = "host-config.env"
HOST_CONFIG_TEXT = (
    "# host values\n"
    "\n"
    "WEB_ALLOWED_HOSTS=host.example.ts.net\n"
    "MyTeams__sleeper=example_handle\n"
)


class DeployLocalTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        root = Path(self.temporary.name).resolve()
        self.home = root / "home"
        self.home.mkdir()
        (self.home / ".gitconfig").write_text(
            "[user]\n\tname = Deploy Tests\n\temail = deploy@example.invalid\n"
            "[init]\n\tdefaultBranch = main\n"
        )
        self.fakes = root / "fakes"
        self.fakes.mkdir()
        self.config = {}
        self.save_config()
        for tool in FAKED_TOOLS:
            path = self.fakes / tool
            path.write_text(FAKE_TOOL.format(python=sys.executable))
            path.chmod(0o755)
        self.env = {
            **os.environ,
            "HOME": str(self.home),
            "PATH": f"{self.fakes}{os.pathsep}{os.environ['PATH']}",
            "GIT_CONFIG_GLOBAL": str(self.home / ".gitconfig"),
            "GIT_CONFIG_NOSYSTEM": "1",
        }
        for tool in FAKED_TOOLS:
            # Guard: a real launchctl here would restart the host's live jobs.
            self.assertEqual(shutil.which(tool, path=self.env["PATH"]), str(self.fakes / tool))
        self.origin = root / "origin.git"
        self.git(root, "init", "-q", "--bare", str(self.origin))
        self.dev = root / "dev"
        self.git(root, "clone", "-q", str(self.origin), str(self.dev))
        self.push_change(SEED_FILES, "seed")
        self.live = root / "live"
        self.git(root, "clone", "-q", str(self.origin), str(self.live))
        (self.live / HOST_CONFIG).write_text(HOST_CONFIG_TEXT)

    def tearDown(self):
        self.temporary.cleanup()

    def git(self, cwd, *args):
        result = subprocess.run(
            ["git", *args], cwd=cwd, env=self.env, check=True, capture_output=True, text=True
        )
        return result.stdout.strip()

    def push_change(self, files, message):
        """Commit files to origin from a separate clone, as a merged PR would."""
        for name, text in files.items():
            path = self.dev / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text)
        self.git(self.dev, "add", "-A")
        self.git(self.dev, "commit", "-qm", message)
        self.git(self.dev, "push", "-q", "origin", "HEAD:main")
        return self.git(self.dev, "rev-parse", "HEAD")

    def fake(self, tool, *, stdout="", exit=0):
        self.config[tool] = {"stdout": stdout, "exit": exit}
        self.save_config()

    def save_config(self):
        (self.fakes / "config.json").write_text(json.dumps(self.config))

    def call_entries(self):
        """Every fake-tool call so far, in order: tool name, arguments and working directory."""
        log = self.fakes / "calls.jsonl"
        if not log.exists():
            return []
        return [json.loads(line) for line in log.read_text().splitlines()]

    def calls(self, *tools):
        """Recorded command lines, limited to the named tools when any are given."""
        return [
            [entry["tool"], *entry["args"]]
            for entry in self.call_entries()
            if not tools or entry["tool"] in tools
        ]

    def deploy(self, *args):
        return subprocess.run(
            ["bash", str(SCRIPT), *args],
            cwd=self.live,
            env=self.env,
            capture_output=True,
            text=True,
        )

    def head(self):
        return self.git(self.live, "rev-parse", "HEAD")

    def uid_target(self, label):
        return f"gui/{os.getuid()}/{label}"

    def test_dry_run_with_nothing_upstream_prints_each_step_and_runs_no_tool(self):
        head = self.head()

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            result.stdout.splitlines(),
            [
                f"[dry-run] git pull --ff-only (comparing {head[:7]} with upstream {head[:7]})",
                "web/package-lock.json unchanged: skipping npm ci",
                "No backend changes: skipping API build and restart",
                f"[dry-run] launchctl kickstart -k {self.uid_target(WEB_LABEL)}",
                f"[dry-run] smoke check {SITE} and {HEALTH}",
            ],
        )
        self.assertEqual(self.calls(), [])

    def test_dry_run_with_upstream_changes_prints_builds_and_restarts_without_pulling(self):
        head = self.head()
        upstream = self.push_change(
            {"web/package-lock.json": '{"v": 2}\n', "FantasyFootball.Api/Program.cs": "// v2\n"},
            "web and api change",
        )
        self.git(self.live, "fetch", "-q")

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            result.stdout.splitlines(),
            [
                f"[dry-run] git pull --ff-only (comparing {head[:7]} with upstream {upstream[:7]})",
                "[dry-run] npm ci",
                "[dry-run] dotnet build FantasyFootball.Api",
                f"[dry-run] launchctl kickstart -k {self.uid_target(API_LABEL)}",
                f"[dry-run] launchctl kickstart -k {self.uid_target(WEB_LABEL)}",
                f"[dry-run] smoke check {SITE} and {HEALTH}",
            ],
        )
        self.assertEqual(self.calls(), [])
        self.assertEqual(self.head(), head)

    def test_modified_tracked_file_refuses_deploy_before_any_step(self):
        upstream = self.push_change({"README.md": "upstream\n"}, "upstream change")
        self.git(self.live, "fetch", "-q")
        (self.live / "README.md").write_text("local edit\n")

        for args in ((), ("--dry-run",)):
            with self.subTest(args=args):
                result = self.deploy(*args)

                self.assertEqual(result.returncode, 1)
                self.assertEqual(
                    result.stderr.splitlines(),
                    [
                        "Refusing to deploy: unexpected modified files:",
                        "  README.md",
                        "Resolve them yourself; this script never stashes, resets or commits.",
                    ],
                )
                self.assertEqual(result.stdout, "")
                self.assertEqual(self.calls(), [])
                self.assertNotEqual(self.head(), upstream)
                self.assertEqual((self.live / "README.md").read_text(), "local edit\n")

    def test_edits_to_formerly_tolerated_host_files_block_deploy(self):
        (self.live / "web/vite.config.ts").write_text("// host edit\n")
        (self.live / "FantasyFootball.Api/appsettings.Development.json").write_text("// host\n")

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(
            result.stderr.splitlines(),
            [
                "Refusing to deploy: unexpected modified files:",
                "  FantasyFootball.Api/appsettings.Development.json",
                "  web/vite.config.ts",
                "Resolve them yourself; this script never stashes, resets or commits.",
            ],
        )
        self.assertEqual(self.calls(), [])
        self.assertEqual((self.live / "web/vite.config.ts").read_text(), "// host edit\n")

    def test_untracked_files_do_not_block_deploy(self):
        (self.live / "notes.txt").write_text("untracked\n")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)

    def test_missing_host_config_file_refuses_deploy_naming_the_file(self):
        upstream = self.push_change({"README.md": "upstream\n"}, "upstream change")
        self.git(self.live, "fetch", "-q")
        (self.live / HOST_CONFIG).unlink()

        for args in ((), ("--dry-run",)):
            with self.subTest(args=args):
                result = self.deploy(*args)

                self.assertEqual(result.returncode, 1)
                self.assertEqual(
                    result.stderr.splitlines(),
                    [
                        f"Refusing to deploy: host config file {self.live / HOST_CONFIG} is missing.",
                        "Copy host-config.example.env to host-config.env and fill in this host's"
                        " values; see docs/agents/local-hosting.md.",
                    ],
                )
                self.assertEqual(result.stdout, "")
                self.assertEqual(self.calls(), [])
                self.assertNotEqual(self.head(), upstream)

    def test_tracked_example_is_a_valid_host_config_file(self):
        shutil.copy(SCRIPT.parents[1] / "host-config.example.env", self.live / HOST_CONFIG)
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)

    def test_host_config_line_with_unknown_key_refuses_deploy(self):
        (self.live / HOST_CONFIG).write_text(HOST_CONFIG_TEXT + "ALLOWED_HOST=typo\n")

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(
            result.stderr.splitlines(),
            [
                f"Refusing to deploy: {self.live / HOST_CONFIG} line 5 is not KEY=value with a"
                " known key (WEB_ALLOWED_HOSTS MyTeams__sleeper).",
            ],
        )
        self.assertEqual(self.calls(), [])

    def test_deploy_with_nothing_upstream_restarts_web_and_smoke_checks(self):
        head = self.head()
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.calls(),
            [
                ["launchctl", "kickstart", "-k", self.uid_target(WEB_LABEL)],
                ["curl", "-s", "-o", "/dev/null", "-w", "%{http_code}", SITE],
                ["curl", "-s", "-o", "/dev/null", "-w", "%{http_code}", HEALTH],
            ],
        )
        self.assertIn(f"OK 200 {SITE}", result.stdout)
        self.assertIn(f"OK 200 {HEALTH}", result.stdout)
        self.assertEqual(result.stdout.splitlines()[-1], f"Deployed {head[:7]}")

    def test_deploy_with_upstream_changes_pulls_builds_and_restarts_in_order(self):
        upstream = self.push_change(
            {"web/package-lock.json": '{"v": 2}\n', "FantasyFootball.Api/Program.cs": "// v2\n"},
            "web and api change",
        )
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.head(), upstream)
        self.assertEqual(
            self.calls("launchctl", "npm", "dotnet"),
            [
                ["npm", "ci"],
                ["dotnet", "build", "FantasyFootball.Api"],
                ["launchctl", "kickstart", "-k", self.uid_target(API_LABEL)],
                ["launchctl", "kickstart", "-k", self.uid_target(WEB_LABEL)],
            ],
        )
        npm = next(e for e in self.call_entries() if e["tool"] == "npm")
        self.assertEqual(Path(npm["cwd"]), self.live / "web")
        self.assertEqual(result.stdout.splitlines()[-1], f"Deployed {upstream[:7]}")

    def test_web_only_change_skips_api_build_and_restart(self):
        self.push_change({"web/src/app.ts": "// web\n"}, "web change")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("No backend changes: skipping API build and restart", result.stdout)
        self.assertEqual(
            self.calls("launchctl", "npm", "dotnet"),
            [["launchctl", "kickstart", "-k", self.uid_target(WEB_LABEL)]],
        )

    def test_failed_api_build_stops_deploy_before_any_restart(self):
        self.push_change({"FantasyFootball.Api/Program.cs": "// broken\n"}, "api change")
        self.fake("dotnet", stdout="error CS1002: ; expected\n", exit=1)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertIn("error CS1002", result.stdout)
        self.assertEqual(self.calls("launchctl", "curl"), [])

    def test_smoke_check_failure_reports_status_after_retrying(self):
        self.fake("curl", stdout="502")

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(result.stderr.splitlines(), [f"FAILED {SITE} returned 502"])
        self.assertEqual(
            self.calls("curl"),
            [["curl", "-s", "-o", "/dev/null", "-w", "%{http_code}", SITE]] * 30,
        )
        self.assertNotIn("Deployed", result.stdout)

    def test_smoke_check_with_empty_curl_output_reports_no_response(self):
        self.fake("curl", exit=7)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(result.stderr.splitlines(), [f"FAILED {SITE} returned no response"])


if __name__ == "__main__":
    unittest.main()
