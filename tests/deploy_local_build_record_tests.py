"""Behavior tests for the build record of scripts/deploy-local.sh: deploy builds the API (#141)
and runs npm ci (#298) when their files changed since the commit it last deployed, even if the
checkout was pulled beforehand. tests/deploy_local_harness.py sets up the fakes."""

from tests.deploy_local_harness import API_LABEL, WEB_BUILD, WEB_LABEL, DeployLocalHarness

NPM_CI = ["npm", "ci"]
SKIP_API = (
    "No backend or API job file changes and the API job is healthy: skipping API build and restart"
)


class DeployLocalBuildRecordTests(DeployLocalHarness):
    def test_pre_pulled_backend_change_still_builds_and_restarts_the_api(self):
        # Issue #141: a manual git pull before deploy must not hide the backend change.
        pulled = self.push_change({"FantasyFootball.Api/Program.cs": "// v2\n"}, "api change")
        self.git(self.live, "pull", "-q", "--ff-only")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.calls("launchctl", "npm", "dotnet"),
            [
                ["dotnet", "build", "FantasyFootball.Api"],
                WEB_BUILD,
                self.api_check_call(),
                *self.restart_calls(API_LABEL),
                *self.restart_calls(WEB_LABEL),
            ],
        )
        self.assertEqual(self.build_record().read_text().strip(), pulled)

    def test_pre_pulled_lockfile_change_still_runs_npm_ci(self):
        # Issue #298: a pull before deploy must not hide the lockfile change.
        self.push_change({"web/package-lock.json": '{"v": 2}\n'}, "web dependencies")
        self.git(self.live, "pull", "-q", "--ff-only")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.calls("npm"), [NPM_CI, WEB_BUILD])

    def test_lockfile_reverted_after_a_failed_deploy_runs_npm_ci_again(self):
        # node_modules holds the failed deploy's packages, though the lockfile is back to the
        # deployed one.
        self.push_change({"web/package-lock.json": '{"v": 2}\n'}, "web dependencies")
        self.fake("npm run", exit=1)
        self.assertEqual(self.deploy().returncode, 1)
        self.push_change({"web/package-lock.json": "{}\n"}, "revert web dependencies")
        self.forget_calls()
        self.reset_config()
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.calls("npm"), [NPM_CI, WEB_BUILD])
        self.forget_calls()
        self.assertEqual(self.deploy().returncode, 0)
        self.assertEqual(self.calls("npm"), [WEB_BUILD])

    def test_missing_build_record_runs_npm_ci(self):
        self.build_record().unlink()
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.calls("npm"), [NPM_CI, WEB_BUILD])

    def test_dry_run_reports_a_pre_pulled_npm_ci_without_marking_it(self):
        self.push_change({"web/package-lock.json": '{"v": 2}\n'}, "web dependencies")
        self.git(self.live, "pull", "-q", "--ff-only")
        logs = self.log_names()

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("[dry-run] npm ci", result.stdout)
        self.assertEqual(self.log_names(), logs)

    def test_pre_pulled_web_only_change_skips_api_build(self):
        self.push_change({"web/src/app.ts": "// web\n"}, "web change")
        self.git(self.live, "pull", "-q", "--ff-only")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(SKIP_API, result.stdout)
        self.assertEqual(self.calls("dotnet"), [])
        # The lockfile is unchanged since the last deploy.
        self.assertEqual(self.calls("npm"), [WEB_BUILD])

    def test_build_after_a_deploy_records_the_commit_and_the_next_deploy_skips_it(self):
        self.push_change({"FantasyFootball.Api/Program.cs": "// v2\n"}, "api change")
        self.fake("curl", stdout="200")
        self.assertEqual(self.deploy().returncode, 0)
        self.forget_calls()

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(SKIP_API, result.stdout)
        self.assertEqual(self.calls("dotnet"), [])

    def test_missing_build_record_builds_the_api(self):
        self.build_record().unlink()
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.calls("dotnet"), [["dotnet", "build", "FantasyFootball.Api"]])
        self.assertEqual(self.build_record().read_text().strip(), self.head())

    def test_unknown_recorded_commit_builds_the_api(self):
        unknown = "0123456789abcdef0123456789abcdef01234567"
        self.build_record().write_text(unknown + "\n")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        message = f"Commit {unknown} is not in this checkout: treating as changed"
        self.assertIn(message, result.stdout)
        self.assertEqual(self.calls("dotnet"), [["dotnet", "build", "FantasyFootball.Api"]])

    def test_failed_api_build_is_not_recorded_so_the_next_deploy_builds_again(self):
        self.push_change({"FantasyFootball.Api/Program.cs": "// broken\n"}, "api change")
        self.git(self.live, "pull", "-q", "--ff-only")
        recorded = self.build_record().read_text()
        self.fake("dotnet", exit=1)
        self.assertEqual(self.deploy().returncode, 1)
        self.assertEqual(self.build_record().read_text(), recorded)
        self.forget_calls()
        self.reset_config()
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.calls("dotnet"), [["dotnet", "build", "FantasyFootball.Api"]])

    def test_dry_run_reports_a_pre_pulled_build_without_recording_it(self):
        self.push_change({"FantasyFootball.Api/Program.cs": "// v2\n"}, "api change")
        self.git(self.live, "pull", "-q", "--ff-only")
        recorded = self.build_record().read_text()

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("[dry-run] dotnet build FantasyFootball.Api", result.stdout)
        self.assertEqual(self.build_record().read_text(), recorded)

    def test_failed_later_step_leaves_no_record_so_the_next_deploy_builds_and_restarts(self):
        # A build that succeeded but whose deploy did not finish must not count as deployed.
        failures = {
            "web build": lambda: self.fake("npm", exit=1),
            "smoke check": lambda: self.fake("curl", stdout="000"),
        }
        for name, fail in failures.items():
            with self.subTest(failure=name):
                self.push_change({"FantasyFootball.Api/Program.cs": f"// {name}\n"}, name)
                self.git(self.live, "pull", "-q", "--ff-only")
                recorded = self.build_record().read_text()
                fail()
                self.assertEqual(self.deploy().returncode, 1)
                self.assertEqual(self.build_record().read_text(), recorded)
                self.forget_calls()
                self.reset_config()
                self.fake("npm")
                self.fake("curl", stdout="200")

                result = self.deploy()

                self.assertEqual(result.returncode, 0, result.stderr)
                self.assertIn(["dotnet", "build", "FantasyFootball.Api"], self.calls("dotnet"))
                self.assertIn(self.restart_calls(API_LABEL)[0], self.calls("launchctl"))
                self.assertEqual(self.build_record().read_text().strip(), self.head())
