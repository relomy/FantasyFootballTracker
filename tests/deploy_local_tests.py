"""Behavior tests for scripts/deploy-local.sh; tests/deploy_local_harness.py sets up the fakes."""

import os
import shutil
import unittest
from pathlib import Path

from tests.deploy_local_harness import (
    API_LABEL,
    ASSET,
    DRY_RUN_SMOKE,
    DRY_RUN_WEB_BUILD,
    HEALTH,
    HOST_CONFIG,
    HOST_CONFIG_TEXT,
    JOB_GONE,
    RUNNING,
    SCRIPT,
    SITE,
    SPAWN_FAILED,
    WEB_BUILD,
    WEB_LABEL,
    DeployLocalHarness,
)

SKIP_API = (
    "No backend or API job file changes and the API job is healthy: skipping API build and restart"
)


class DeployLocalTests(DeployLocalHarness):
    def test_dry_run_with_nothing_upstream_prints_each_step_and_only_reads_api_state(self):
        head = self.head()

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            result.stdout.splitlines(),
            [
                f"[dry-run] git merge --ff-only (comparing {head[:7]} with upstream {head[:7]})",
                "web/package-lock.json unchanged: skipping npm ci",
                DRY_RUN_WEB_BUILD,
                *self.dry_run_write_jobs("unchanged", "unchanged"),
                SKIP_API,
                *self.dry_run_restart(WEB_LABEL),
                DRY_RUN_SMOKE,
            ],
        )
        self.assertEqual(self.calls(), [self.api_check_call()])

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
                f"[dry-run] git merge --ff-only (comparing {head[:7]} with upstream {upstream[:7]})",
                "[dry-run] npm ci",
                "[dry-run] dotnet build FantasyFootball.Api",
                DRY_RUN_WEB_BUILD,
                *self.dry_run_write_jobs("unchanged", "unchanged"),
                *self.dry_run_restart(API_LABEL),
                *self.dry_run_restart(WEB_LABEL),
                DRY_RUN_SMOKE,
            ],
        )
        self.assertEqual(self.calls(), [self.api_check_call()])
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
                " known key (WEB_ALLOWED_HOSTS MyTeams__sleeper LEAGUE_IDS_SLEEPER LEAGUE_IDS_ESPN"
                " FantasyPros__ApiKey).",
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
                WEB_BUILD,
                self.api_check_call(),
                *self.restart_calls(WEB_LABEL),
                ["curl", "-s", "-o", "/dev/null", "-w", "%{http_code}", SITE],
                ["curl", "-fsS", SITE],
                ["curl", "-s", "-o", "/dev/null", "-w", "%{http_code}", ASSET],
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
                WEB_BUILD,
                self.api_check_call(),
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
        self.assertIn(SKIP_API, result.stdout)
        self.assertEqual(
            self.calls("launchctl", "npm", "dotnet"),
            [WEB_BUILD, self.api_check_call(), *self.restart_calls(WEB_LABEL)],
        )

    def test_unhealthy_api_job_restarts_without_backend_changes(self):
        # Issue #128, story 14: a deploy after a node or dotnet upgrade, with no code change,
        # brings the API back.
        lwcr = {"stdout": "job = {\n\tstate = running\n\tproperties = needs LWCR update\n}\n"}
        stopped = {"stdout": "job = {\n\tstate = not running\n}\n"}
        for state in (JOB_GONE, {"stdout": SPAWN_FAILED}, lwcr, stopped):
            with self.subTest(state=state):
                self.forget_calls()
                self.fake_in_turn("launchctl print", state, JOB_GONE)
                self.fake("curl", stdout="200")

                result = self.deploy()

                self.assertEqual(result.returncode, 0, result.stderr)
                restarting = "API job is unhealthy: restarting the API without a build"
                self.assertIn(restarting, result.stdout)
                self.assertEqual(
                    self.calls("launchctl", "dotnet"),
                    [
                        ["launchctl", "print", self.uid_target(API_LABEL)],
                        *self.restart_calls(API_LABEL),
                        *self.restart_calls(WEB_LABEL),
                    ],
                )

    def test_running_api_job_is_read_by_top_level_key_whatever_its_spacing(self):
        nested = "\tevent triggers = {\n\t\tstate = 0\n\t\tproperties = needs LWCR update\n\t}\n"
        for dump in ("job = {\n  state =running \n}\n", f"job = {{\n{nested}\tstate = running\n}}\n"):
            with self.subTest(dump=dump):
                self.forget_calls()
                self.fake_in_turn("launchctl print", {"stdout": dump}, JOB_GONE)
                self.fake("curl", stdout="200")

                result = self.deploy()

                self.assertEqual(result.returncode, 0, result.stderr)
                self.assertIn(SKIP_API, result.stdout)
                self.assertEqual(result.stderr, "")

    def test_api_job_state_that_cannot_be_read_warns_once_and_restarts_the_api(self):
        garbled = {"stdout": "job = {\n\tstatus: running\n}\n"}
        self.fake_in_turn("launchctl print", garbled, JOB_GONE, JOB_GONE, garbled)
        # The site and its asset answer; the health check fails, so the API is diagnosed too.
        self.fake_in_turn("curl", {"stdout": "200"}, {"stdout": "200"}, {"stdout": "502"})

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertIn("API job is unhealthy: restarting the API without a build", result.stdout)
        target = self.uid_target(API_LABEL)
        self.assertEqual(
            result.stderr.splitlines()[:3],
            [
                f"WARNING: launchctl print {target} shows no top-level state field; its format may"
                f" have changed. Treating {API_LABEL} as not running.",
                f"FAILED {HEALTH} returned 502",
                f"Diagnostics for {API_LABEL} (launchctl print {target}):",
            ],
        )
        self.assertEqual(result.stderr.count("WARNING"), 1)

    def test_restart_waits_for_the_job_to_unload_before_bootstrapping(self):
        running = {"stdout": RUNNING}
        self.fake_in_turn("launchctl print", running, running, running, JOB_GONE)
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        target = self.uid_target(WEB_LABEL)
        self.assertEqual(
            self.calls("launchctl", "sleep"),
            [
                self.api_check_call(),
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
        self.assertEqual(
            self.calls("launchctl"), [self.api_check_call(), *self.restart_calls(WEB_LABEL)]
        )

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
        running, spawn_failed = {"stdout": RUNNING}, {"stdout": SPAWN_FAILED}
        self.fake_in_turn("launchctl print", running, JOB_GONE, spawn_failed)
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
        self.assertNotIn(API_LABEL, result.stderr)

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
        self.fake_in_turn("launchctl print", {"stdout": api_state}, JOB_GONE, {"stdout": api_state})
        # The site and its asset answer; the health check fails.
        self.fake_in_turn("curl", {"stdout": "200"}, {"stdout": "200"}, {"stdout": "502"})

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
