"""Harness for tests/deploy_local_tests.py: runs scripts/deploy-local.sh against a temporary live
checkout.

Fake launchctl, npm, dotnet, node, curl and sleep come first on PATH. Each records its arguments,
working directory and VITE_API_BASE, then answers as the test configured it. HOME points into the temporary
directory, so nothing reaches the real launchd jobs, LaunchAgents folder, logs or live checkout.
setUp deploys once, so each test starts from a deployed host with job files and a log directory.
"""

import json
import os
import plistlib
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "deploy-local.sh"
JOB_TEMPLATES = SCRIPT.parent / "launchd"
FAKED_TOOLS = ("launchctl", "npm", "dotnet", "curl", "sleep", "node", "pkgutil", "sudo")
WEB_LABEL = "com.relomy.fantasyfootball-web"
API_LABEL = "com.relomy.fantasyfootball-api"
SITE = "http://127.0.0.1:5173/"
HEALTH = "http://127.0.0.1:5173/api/health"
ASSET = "http://127.0.0.1:5173/assets/index-Bx9fQ2aZ.js"
# The page the preview server returns for SITE, as Vite builds it.
BUILT_PAGE = (
    '<script type="module" crossorigin src="/assets/index-Bx9fQ2aZ.js"></script>\n'
    '<link rel="stylesheet" crossorigin href="/assets/index-C4lp0Ok1.css">\n'
)
WEB_BUILD = ["npm", "run", "build"]
# The file in the log directory that records the commit the API was last built and deployed at.
BUILD_RECORD = "api-built-commit"
DRY_RUN_WEB_BUILD = "[dry-run] env VITE_API_BASE= npm run build"
DRY_RUN_SMOKE = f"[dry-run] smoke check {SITE}, a hashed asset it references and {HEALTH}"

FAKE_TOOL = """#!{python}
import json, os, sys
from pathlib import Path

fakes = Path(__file__).resolve().parent
name = Path(__file__).name
env = {{k: os.environ[k] for k in ("VITE_API_BASE",) if k in os.environ}}
with open(fakes / "calls.jsonl", "a") as log:
    entry = {{"tool": name, "args": sys.argv[1:], "cwd": os.getcwd(), "env": env}}
    if name == "dotnet" and Path("global.json").is_file():
        entry["global_json"] = Path("global.json").read_text()
    log.write(json.dumps(entry) + "\\n")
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
    # The live checkout deploys the job templates it pulled, so seed the real ones.
    **{f"scripts/launchd/{p.name}": p.read_text() for p in JOB_TEMPLATES.glob("*.plist.in")},
}
HOST_CONFIG = "host-config.env"
HOST_CONFIG_TEXT = (
    "# host values\n"
    "\n"
    "WEB_ALLOWED_HOSTS=host.example.ts.net\n"
    "MyTeams__sleeper=example_handle\n"
)


class DeployLocalHarness(unittest.TestCase):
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
        self.config: dict[str, dict | list] = {}
        self.reset_config()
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
        # Start from a host that has deployed before: job files written, log directory created.
        self.fake("curl", stdout="200")
        result = self.deploy()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.forget_calls()
        self.reset_config()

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

    def reset_config(self):
        """Default answers: the API job is running when deploy checks it, a job unloads as soon as
        it is booted out, and the site serves the build."""
        self.config = {
            "launchctl print": [{"stdout": RUNNING}, JOB_GONE],
            "curl -fsS": {"stdout": BUILT_PAGE},
        }
        self.save_config()

    def save_config(self):
        (self.fakes / "config.json").write_text(json.dumps(self.config))

    def forget_calls(self):
        """Clear the recorded calls and restart every answer list from its first answer."""
        for state in ("calls.jsonl", "counts.json"):
            (self.fakes / state).unlink(missing_ok=True)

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

    def api_check_call(self):
        """The launchctl call that reads the API job's state before deciding to restart it."""
        return ["launchctl", "print", self.uid_target(API_LABEL)]

    def restart_calls(self, label):
        """launchctl calls of one restart whose job unloads at once: bootout, wait, bootstrap."""
        return [
            ["launchctl", "bootout", self.uid_target(label)],
            ["launchctl", "print", self.uid_target(label)],
            ["launchctl", "bootstrap", f"gui/{os.getuid()}", str(self.plist(label))],
        ]

    def plist(self, label):
        return self.home / "Library" / "LaunchAgents" / f"{label}.plist"

    def job_file(self, label):
        """The generated launchd job file, parsed; parsing fails on invalid XML."""
        with self.plist(label).open("rb") as handle:
            return plistlib.load(handle)

    def log(self, name):
        return self.home / "Library" / "Logs" / "FantasyFootballTracker" / name

    def build_record(self):
        return self.log(BUILD_RECORD)

    def log_names(self):
        """Files in the log directory, sorted, leaving out the build record."""
        return sorted(p.name for p in self.log("").iterdir() if p.name != BUILD_RECORD)

    def dry_run_write_jobs(self, api_state, web_state):
        """Dry-run lines for writing both job files, then creating the log directory."""
        write = "[dry-run] write {} from scripts/launchd/{}.plist.in ({})"
        return [
            write.format(self.plist(API_LABEL), "api", api_state),
            write.format(self.plist(WEB_LABEL), "web", web_state),
            f"[dry-run] mkdir -p {self.log('')}",
        ]

    def dry_run_restart(self, label):
        target = self.uid_target(label)
        log = self.log("api.log" if label == API_LABEL else "web.log")
        return [
            f"[dry-run] launchctl bootout {target}",
            f"[dry-run] wait up to 30s until launchctl print {target} finds no job",
            f"[dry-run] rotate {log} if it has reached 10 MB, keeping 3 files",
            f"[dry-run] launchctl bootstrap gui/{os.getuid()} {self.plist(label)}",
        ]
