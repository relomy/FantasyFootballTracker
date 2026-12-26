"""Deploy tests for the launchd job files and log files (#133); see tests/deploy_local_tests.py."""

import os
import shutil
import unittest
from pathlib import Path

from tests.deploy_local_harness import (
    API_LABEL,
    DRY_RUN_SMOKE,
    DRY_RUN_WEB_BUILD,
    HOST_CONFIG,
    HOST_CONFIG_TEXT,
    JOB_GONE,
    JOB_TEMPLATES,
    RUNNING,
    WEB_BUILD,
    WEB_LABEL,
    DeployLocalHarness,
)

LOG_LIMIT = 10 * 1024 * 1024


class DeployLocalJobFilesTests(DeployLocalHarness):
    def push_api_template_change(self):
        template = (JOB_TEMPLATES / "api.plist.in").read_text()
        return self.push_change({"scripts/launchd/api.plist.in": template + "<!-- v2 -->\n"}, "job")

    def test_deploy_writes_both_job_files_from_the_templates_with_host_paths(self):
        # Every deploy rewrites both files, whatever is there.
        self.plist(API_LABEL).unlink()
        self.plist(WEB_LABEL).write_text("hand edit\n")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        jobs = {label: self.job_file(label) for label in (API_LABEL, WEB_LABEL)}
        for label, job in jobs.items():
            self.assertNotIn("/dev/null", self.plist(label).read_text())
            self.assertEqual(job["Label"], label)
            self.assertIs(job["RunAtLoad"], True)
            self.assertIs(job["KeepAlive"], True)
        api, web = jobs[API_LABEL], jobs[WEB_LABEL]
        self.assertEqual(
            api["ProgramArguments"],
            [
                str(self.fakes / "dotnet"),
                *("run", "--project", str(self.live / "FantasyFootball.Api"), "--no-build"),
                *("--urls", "http://127.0.0.1:5231"),
            ],
        )
        self.assertEqual(api["WorkingDirectory"], str(self.live))
        self.assertEqual(api["StandardOutPath"], str(self.log("api.log")))
        self.assertEqual(api["StandardErrorPath"], str(self.log("api.log")))
        # The web job's program is tested in tests/deploy_local_web_build_tests.py.
        self.assertEqual(web["StandardOutPath"], str(self.log("web.log")))
        self.assertEqual(web["StandardErrorPath"], str(self.log("web.log")))

    def test_host_config_values_become_environment_variables_of_both_jobs(self):
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        host = {"WEB_ALLOWED_HOSTS": "host.example.ts.net", "MyTeams__sleeper": "example_handle"}
        self.assertEqual(
            self.job_file(API_LABEL)["EnvironmentVariables"],
            {"ASPNETCORE_ENVIRONMENT": "Development", **host},
        )
        # An empty VITE_API_BASE overrides one in a host web/.env.local, which would turn off the
        # preview server's /api proxy.
        self.assertEqual(
            self.job_file(WEB_LABEL)["EnvironmentVariables"], {"VITE_API_BASE": "", **host}
        )

    def test_host_config_fantasypros_api_key_reaches_the_api_job(self):
        (self.live / HOST_CONFIG).write_text("FantasyPros__ApiKey=example_key\n")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.job_file(API_LABEL)["EnvironmentVariables"]["FantasyPros__ApiKey"], "example_key"
        )

    def test_host_config_values_are_xml_escaped_and_empty_values_left_unset(self):
        (self.live / HOST_CONFIG).write_text("WEB_ALLOWED_HOSTS=a&b<c>\nMyTeams__sleeper=\n")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.job_file(API_LABEL)["EnvironmentVariables"],
            {"ASPNETCORE_ENVIRONMENT": "Development", "WEB_ALLOWED_HOSTS": "a&b<c>"},
        )

    def test_host_config_file_with_windows_line_endings_gives_values_without_carriage_returns(self):
        (self.live / HOST_CONFIG).write_text(HOST_CONFIG_TEXT.replace("\n", "\r\n"))
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.job_file(API_LABEL)["EnvironmentVariables"],
            {
                "ASPNETCORE_ENVIRONMENT": "Development",
                "WEB_ALLOWED_HOSTS": "host.example.ts.net",
                "MyTeams__sleeper": "example_handle",
            },
        )

    def test_changed_api_job_file_restarts_the_api_without_a_build(self):
        self.push_api_template_change()
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        wrote = f"Wrote {self.plist(API_LABEL)} from scripts/launchd/api.plist.in (changed)"
        self.assertIn(wrote, result.stdout)
        self.assertIn("API job file changed: restarting the API without a build", result.stdout)
        self.assertEqual(
            self.calls("launchctl", "npm", "dotnet"),
            [
                WEB_BUILD,
                self.api_check_call(),
                *self.restart_calls(API_LABEL),
                *self.restart_calls(WEB_LABEL),
            ],
        )

    def push_web_template_change(self):
        template = (JOB_TEMPLATES / "web.plist.in").read_text()
        return self.push_change({"scripts/launchd/web.plist.in": template + "<!-- v2 -->\n"}, "job")

    def test_failed_bootstrap_of_a_changed_job_file_registers_the_previous_one_again(self):
        previous = self.plist(WEB_LABEL).read_text()
        self.push_web_template_change()
        failed = {"stderr": "Bootstrap failed: 5: Input/output error\n", "exit": 5}
        self.fake_in_turn("launchctl bootstrap", failed, {})

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        plist = self.plist(WEB_LABEL)
        # git pull's progress comes first.
        self.assertEqual(
            result.stderr.splitlines()[-2:],
            [
                "Bootstrap failed: 5: Input/output error",
                f"FAILED to register {WEB_LABEL} from {plist}; restored its previous job file and"
                f" registered that, so {WEB_LABEL} is still serving from it. Fix"
                " scripts/launchd/web.plist.in, then re-run this script.",
            ],
        )
        bootstrap = ["launchctl", "bootstrap", f"gui/{os.getuid()}", str(plist)]
        self.assertEqual(self.calls("launchctl")[-2:], [bootstrap, bootstrap])
        self.assertEqual(plist.read_text(), previous)
        self.assertEqual(sorted(p.name for p in plist.parent.iterdir()), sorted(
            [plist.name, self.plist(API_LABEL).name]
        ))
        self.assertEqual(self.calls("curl"), [])

    def test_failed_bootstrap_with_no_previous_job_file_registered_leaves_the_job_down(self):
        self.push_web_template_change()
        self.fake("launchctl bootstrap", stderr="Bootstrap failed: 5: Input/output error\n", exit=5)
        plist = self.plist(WEB_LABEL)
        bootstrap = ["launchctl", "bootstrap", f"gui/{os.getuid()}", str(plist)]
        # The previous job file fails to register too, or there is none to put back.
        for previous, bootstraps in (("fails too", 2), ("missing", 1)):
            with self.subTest(previous=previous):
                self.forget_calls()
                if previous == "missing":
                    plist.unlink()

                result = self.deploy()

                self.assertEqual(result.returncode, 1)
                self.assertEqual(
                    result.stderr.splitlines()[-1],
                    f"FAILED to register {WEB_LABEL} from {plist}; the job is not running.",
                )
                self.assertEqual(self.calls("launchctl").count(bootstrap), bootstraps)
                self.assertEqual(self.calls("curl"), [])

    def test_job_that_never_unloads_keeps_its_previous_job_file(self):
        previous = self.plist(WEB_LABEL).read_text()
        self.push_web_template_change()
        self.fake("launchctl print", stdout=RUNNING)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        target = self.uid_target(WEB_LABEL)
        self.assertEqual(
            result.stderr.splitlines()[-2:],
            [
                f"FAILED {WEB_LABEL} still registered 30s after bootout; restored its previous job"
                " file, which launchd still has registered.",
                f"Check launchctl print {target}, then re-run this script.",
            ],
        )
        self.assertEqual(self.plist(WEB_LABEL).read_text(), previous)
        self.assertNotIn("bootstrap", [call[1] for call in self.calls("launchctl")])

    def assert_job_file_write_fails(self, label, step):
        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(
            result.stderr.splitlines()[-1],
            f"FAILED to write job file {self.plist(label)}: could not {step}.",
        )
        self.assertEqual(self.calls("launchctl"), [])

    def test_job_template_gone_upstream_fails_deploy_naming_the_template(self):
        self.git(self.dev, "rm", "-q", "scripts/launchd/web.plist.in")
        upstream = self.push_change({}, "drop the web job template")

        self.assert_job_file_write_fails(
            WEB_LABEL, f"read scripts/launchd/web.plist.in at {upstream[:7]}"
        )

    def test_launch_agents_folder_that_cannot_be_created_fails_deploy(self):
        agents = self.plist(API_LABEL).parent
        shutil.rmtree(agents)
        agents.write_text("not a folder\n")

        self.assert_job_file_write_fails(API_LABEL, f"create {agents}")

    def test_previous_job_file_that_cannot_be_kept_fails_deploy(self):
        self.plist(WEB_LABEL).chmod(0)

        self.assert_job_file_write_fails(WEB_LABEL, "keep a copy of the previous job file")

    def test_job_file_that_cannot_be_replaced_fails_deploy_leaving_no_temporary_file(self):
        # A read-only folder where the job file goes: the temporary file can't be moved into place.
        plist = self.plist(WEB_LABEL)
        plist.unlink()
        plist.mkdir(mode=0o555)

        self.assert_job_file_write_fails(WEB_LABEL, "replace it")
        self.assertEqual(
            sorted(p.name for p in plist.parent.iterdir()),
            sorted([plist.name, self.plist(API_LABEL).name]),
        )
        self.assertEqual(list(plist.iterdir()), [])

    def test_dry_run_shows_a_changed_job_file_and_its_restart_without_writing_it(self):
        head = self.head()
        before = self.plist(API_LABEL).read_text()
        upstream = self.push_api_template_change()
        self.git(self.live, "fetch", "-q")

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            result.stdout.splitlines(),
            [
                f"[dry-run] git merge --ff-only (comparing {head[:7]} with upstream {upstream[:7]})",
                "web/package-lock.json unchanged: skipping npm ci",
                DRY_RUN_WEB_BUILD,
                *self.dry_run_write_jobs("changed", "unchanged"),
                "API job file changed: restarting the API without a build",
                *self.dry_run_restart(API_LABEL),
                *self.dry_run_restart(WEB_LABEL),
                DRY_RUN_SMOKE,
            ],
        )
        self.assertEqual(self.plist(API_LABEL).read_text(), before)
        self.assertEqual(self.calls(), [self.api_check_call()])

    def test_failed_smoke_check_shows_the_tail_of_the_jobs_log_file(self):
        # launchd reports the paths the generated job file set; the job has written its log.
        job = self.job_file(WEB_LABEL)
        log = Path(job["StandardOutPath"])
        log.write_text("".join(f"web {n}\n" for n in range(1, 26)))
        state = (
            f"{WEB_LABEL} = {{\n\tstate = running\n\tstdout path = {job['StandardOutPath']}\n"
            f"\tstderr path = {job['StandardErrorPath']}\n\tlast exit code = 1\n}}\n"
        )
        self.fake_in_turn("launchctl print", {"stdout": RUNNING}, JOB_GONE, {"stdout": state})
        self.fake("curl", stdout="502")

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(
            result.stderr.splitlines()[2:],
            [
                "  state = running",
                "  last exit code = 1",
                "  properties = (not reported)",
                f"  log: last 20 lines of {self.log('web.log')}:",
                *(f"    web {n}" for n in range(6, 26)),
                "Likely fix: find the cause in the log above, fix it, then re-run"
                " scripts/deploy-local.sh.",
            ],
        )

    def test_runtime_missing_from_path_refuses_deploy_naming_it(self):
        path = self.env["PATH"]
        for tool in ("node", "dotnet"):
            with self.subTest(tool=tool):
                # One directory links every command on PATH except the tool, fakes first.
                mirror = self.fakes.parent / f"path-without-{tool}"
                mirror.mkdir()
                for directory in filter(os.path.isdir, path.split(os.pathsep)):
                    for entry in os.scandir(directory):
                        link = mirror / entry.name
                        if entry.name != tool and not link.is_symlink():
                            link.symlink_to(entry.path)
                self.env["PATH"] = str(mirror)

                result = self.deploy()

                self.assertEqual(result.returncode, 1)
                self.assertEqual(
                    result.stderr.splitlines(),
                    [
                        f"Refusing to deploy: {tool} is not on PATH; the launchd job files run it"
                        " by its full path.",
                    ],
                )
                self.assertEqual(self.calls(), [])

    def test_deploy_creates_the_log_directory_before_registering_jobs(self):
        shutil.rmtree(self.log(""))
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertTrue(self.log("").is_dir())
        lines = result.stdout.splitlines()
        self.assertLess(
            lines.index(f"+ mkdir -p {self.log('')}"),
            lines.index(f"+ launchctl bootstrap gui/{os.getuid()} {self.plist(WEB_LABEL)}"),
        )

    def test_logs_of_stopped_jobs_rotate_at_10_mb_keeping_3_files(self):
        self.log("").mkdir(exist_ok=True)
        web = self.log("web.log")
        web.write_bytes(b"w" * LOG_LIMIT)
        Path(f"{web}.1").write_text("older\n")
        Path(f"{web}.2").write_text("oldest\n")
        # Nothing upstream, so the API keeps running and its log stays open: no rotation.
        self.log("api.log").write_bytes(b"a" * LOG_LIMIT)
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.log_names(), ["api.log", "web.log.1", "web.log.2"]
        )
        self.assertEqual(Path(f"{web}.1").stat().st_size, LOG_LIMIT)
        self.assertEqual(Path(f"{web}.2").read_text(), "older\n")
        self.assertEqual(self.log("api.log").stat().st_size, LOG_LIMIT)
        lines = result.stdout.splitlines()
        self.assertEqual(
            lines[lines.index(f"+ launchctl bootout {self.uid_target(WEB_LABEL)}") + 1 :][:3],
            [
                f"+ mv {web}.1 {web}.2",
                f"+ mv {web} {web}.1",
                f"+ launchctl bootstrap gui/{os.getuid()} {self.plist(WEB_LABEL)}",
            ],
        )

    def test_log_under_10_mb_is_not_rotated(self):
        self.log("").mkdir(exist_ok=True)
        self.log("web.log").write_bytes(b"w" * (LOG_LIMIT - 1))
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.log_names(), ["web.log"])
        self.assertNotIn("+ mv", result.stdout)


if __name__ == "__main__":
    unittest.main()
