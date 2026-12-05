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
configs = json.loads((fakes / "config.json").read_text())
# A "<tool> <subcommand>" entry overrides the tool's entry. A list answers its calls in turn,
# repeating its last answer.
key = f"{{name}} {{sys.argv[1]}}" if len(sys.argv) > 1 else name
key = key if key in configs else name
config = configs.get(key, {{}})
if isinstance(config, list):
    counts_file = fakes / "counts.json"
    counts = json.loads(counts_file.read_text()) if counts_file.exists() else {{}}
    config = config[min(counts.get(key, 0), len(config) - 1)]
    counts[key] = counts.get(key, 0) + 1
    counts_file.write_text(json.dumps(counts))
sys.stdout.write(config.get("stdout", ""))
sys.stderr.write(config.get("stderr", ""))
sys.exit(config.get("exit", 0))
"""

# launchctl print answers: a job that is not registered, one running, one that failed to spawn.
JOB_GONE = {"stderr": "Could not find service in domain for user gui\n", "exit": 113}
RUNNING = "gui/501/job = {\n\tstate = running\n}\n"
# Shaped like launchctl print for the #124 failure: top-level fields are tab-indented.
SPAWN_FAILED = """gui/501/com.relomy.fantasyfootball-web = {
\tactive count = 0
\tstate = spawn failed

\tprogram = /opt/homebrew/bin/node
\tstdout path = /dev/null
\tstderr path = /dev/null

\tevent triggers = {
\t\tstate = 0
\t}

\tlast exit code = 78: EX_CONFIG
\tproperties = needs LWCR update | managed LWCR
}
"""

SEED_FILES = {
    "README.md": "seed\n",
    "web/package.json": "{}\n",
    "web/package-lock.json": "{}\n",
    "web/vite.config.ts": "export default {}\n",
    "FantasyFootball.Api/Program.cs": "// api\n",
    "FantasyFootball.Api/appsettings.Development.json": "{}\n",
}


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
        # By default a job unloads as soon as it is booted out.
        self.config: dict[str, dict | list] = {"launchctl print": JOB_GONE}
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

    def fake(self, tool, *, stdout="", stderr="", exit=0):
        """Set how a tool, or one subcommand of it ("launchctl print"), answers every call."""
        self.config[tool] = {"stdout": stdout, "stderr": stderr, "exit": exit}
        self.save_config()

    def fake_in_turn(self, tool, *answers):
        """Answer successive calls with these answers in order, then repeat the last."""
        self.config[tool] = list(answers)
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

    def restart_calls(self, label):
        """launchctl calls of one restart whose job unloads at once: bootout, wait, bootstrap."""
        return [
            ["launchctl", "bootout", self.uid_target(label)],
            ["launchctl", "print", self.uid_target(label)],
            ["launchctl", "bootstrap", f"gui/{os.getuid()}", str(self.plist(label))],
        ]

    def plist(self, label):
        return self.home / "Library" / "LaunchAgents" / f"{label}.plist"

    def dry_run_restart(self, label):
        target = self.uid_target(label)
        return [
            f"[dry-run] launchctl bootout {target}",
            f"[dry-run] wait up to 30s until launchctl print {target} finds no job",
            f"[dry-run] launchctl bootstrap gui/{os.getuid()} {self.plist(label)}",
        ]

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
                *self.dry_run_restart(WEB_LABEL),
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
                *self.dry_run_restart(API_LABEL),
                *self.dry_run_restart(WEB_LABEL),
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

    def test_host_config_edits_and_untracked_files_do_not_block_deploy(self):
        (self.live / "web/vite.config.ts").write_text("// host edit\n")
        (self.live / "FantasyFootball.Api/appsettings.Development.json").write_text("// host\n")
        (self.live / "notes.txt").write_text("untracked\n")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual((self.live / "web/vite.config.ts").read_text(), "// host edit\n")

    def test_deploy_with_nothing_upstream_restarts_web_and_smoke_checks(self):
        head = self.head()
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.calls(),
            [
                *self.restart_calls(WEB_LABEL),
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
                *self.restart_calls(API_LABEL),
                *self.restart_calls(WEB_LABEL),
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
            self.restart_calls(WEB_LABEL),
        )

    def test_restart_waits_for_the_job_to_unload_before_bootstrapping(self):
        self.fake_in_turn("launchctl print", {"stdout": RUNNING}, {"stdout": RUNNING}, JOB_GONE)
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        target = self.uid_target(WEB_LABEL)
        self.assertEqual(
            self.calls("launchctl", "sleep"),
            [
                ["launchctl", "bootout", target],
                ["launchctl", "print", target],
                ["sleep", "1"],
                ["launchctl", "print", target],
                ["sleep", "1"],
                ["launchctl", "print", target],
                ["launchctl", "bootstrap", f"gui/{os.getuid()}", str(self.plist(WEB_LABEL))],
            ],
        )

    def test_job_that_never_unloads_fails_deploy_without_bootstrapping(self):
        self.fake("launchctl print", stdout=RUNNING)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        target = self.uid_target(WEB_LABEL)
        self.assertEqual(
            result.stderr.splitlines(),
            [
                f"FAILED {WEB_LABEL} still registered 30s after bootout.",
                f"Check launchctl print {target}, then re-run this script.",
            ],
        )
        self.assertEqual(self.calls("launchctl").count(["launchctl", "print", target]), 30)
        self.assertEqual(self.calls("sleep"), [["sleep", "1"]] * 29)
        self.assertEqual(self.calls("launchctl", "curl")[-1], ["launchctl", "print", target])

    def test_job_not_registered_is_still_bootstrapped(self):
        self.fake("launchctl bootout", stderr="Boot-out failed: 3: No such process\n", exit=3)
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.calls("launchctl"), self.restart_calls(WEB_LABEL))

    def test_failed_bootstrap_fails_deploy_naming_the_job_file(self):
        self.fake("launchctl bootstrap", stderr="Bootstrap failed: 5: Input/output error\n", exit=5)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(
            result.stderr.splitlines(),
            [
                "Bootstrap failed: 5: Input/output error",
                f"FAILED to register {WEB_LABEL} from {self.plist(WEB_LABEL)};"
                " the job is not running.",
            ],
        )
        self.assertEqual(self.calls("curl"), [])

    def test_failed_api_build_stops_deploy_before_any_restart(self):
        self.push_change({"FantasyFootball.Api/Program.cs": "// broken\n"}, "api change")
        self.fake("dotnet", stdout="error CS1002: ; expected\n", exit=1)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertIn("error CS1002", result.stdout)
        self.assertEqual(self.calls("launchctl", "curl"), [])

    def test_spawn_failure_fails_deploy_with_diagnostics_for_that_job_only(self):
        # #124: the job is re-registered, but launchd still cannot spawn its program.
        self.fake_in_turn("launchctl print", JOB_GONE, {"stdout": SPAWN_FAILED})
        self.fake("curl", stdout="000")

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        target = self.uid_target(WEB_LABEL)
        self.assertEqual(
            result.stderr.splitlines(),
            [
                f"FAILED {SITE} returned 000",
                f"Diagnostics for {WEB_LABEL} (launchctl print {target}):",
                "  state = spawn failed",
                "  last exit code = 78: EX_CONFIG",
                "  properties = needs LWCR update | managed LWCR",
                "  log: no log file (stdout path = /dev/null)",
                "Likely fix: launchd could not start the job's program, as after a Homebrew node or"
                " dotnet upgrade. Re-run scripts/deploy-local.sh to re-register it; if it fails"
                f" again, check the program path in {self.plist(WEB_LABEL)}.",
            ],
        )
        self.assertEqual(
            self.calls("launchctl")[-1:], [["launchctl", "print", target]], "diagnosed once"
        )
        self.assertNotIn(API_LABEL, result.stdout + result.stderr)

    def test_smoke_check_failure_reports_status_after_retrying(self):
        self.fake("curl", stdout="502")

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        # The default fake reports the job gone, as if it unloaded after failing.
        self.assertEqual(
            result.stderr.splitlines(),
            [
                f"FAILED {SITE} returned 502",
                f"Diagnostics for {WEB_LABEL} (launchctl print {self.uid_target(WEB_LABEL)}):",
                "  state: not registered (launchctl print found no job)",
                "Likely fix: re-run scripts/deploy-local.sh to register it from"
                f" {self.plist(WEB_LABEL)}.",
            ],
        )
        self.assertEqual(
            self.calls("curl"),
            [["curl", "-s", "-o", "/dev/null", "-w", "%{http_code}", SITE]] * 30,
        )
        self.assertNotIn("Deployed", result.stdout)

    def test_smoke_check_with_empty_curl_output_reports_no_response(self):
        self.fake("curl", exit=7)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(result.stderr.splitlines()[0], f"FAILED {SITE} returned no response")

    def test_failing_health_check_diagnoses_the_api_with_its_log_tail(self):
        log = self.home / "api.log"
        log.write_text("".join(f"line {n}\n" for n in range(1, 26)))
        api_state = (
            f"{API_LABEL} = {{\n\tstate = running\n\tstdout path = {log}\n"
            f"\tstderr path = {log}\n\tlast exit code = (never exited)\n}}\n"
        )
        self.fake_in_turn("launchctl print", JOB_GONE, {"stdout": api_state})
        self.fake_in_turn("curl", {"stdout": "200"}, {"stdout": "502"})

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(
            result.stderr.splitlines(),
            [
                f"FAILED {HEALTH} returned 502",
                f"Diagnostics for {API_LABEL} (launchctl print {self.uid_target(API_LABEL)}):",
                "  state = running",
                "  last exit code = (never exited)",
                "  properties = (not reported)",
                f"  log: last 20 lines of {log}:",
                *(f"    line {n}" for n in range(6, 26)),
                "Likely fix: find the cause in the log above, fix it, then re-run"
                " scripts/deploy-local.sh.",
            ],
        )
        self.assertNotIn(WEB_LABEL, result.stderr)


if __name__ == "__main__":
    unittest.main()
