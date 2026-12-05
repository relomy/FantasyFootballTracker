"""Deploy tests for building and serving the web app (#134); see tests/deploy_local_tests.py."""

import unittest
from pathlib import Path

from tests.deploy_local_harness import (
    ASSET,
    HEALTH,
    SITE,
    WEB_BUILD,
    WEB_LABEL,
    DeployLocalHarness,
)


class DeployLocalWebBuildTests(DeployLocalHarness):
    def test_deploy_builds_the_web_app_with_an_empty_api_base_before_restarting_it(self):
        # A VITE_API_BASE in the deploying shell must not reach the build: /api stays same-origin.
        self.env["VITE_API_BASE"] = "http://localhost:5231"
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(
            self.calls("launchctl", "npm"),
            [WEB_BUILD, self.api_check_call(), *self.restart_calls(WEB_LABEL)],
        )
        build = next(e for e in self.call_entries() if e["tool"] == "npm")
        self.assertEqual(Path(build["cwd"]), self.live / "web")
        self.assertEqual(build["env"], {"VITE_API_BASE": ""})

    def test_failed_web_build_stops_deploy_before_any_restart(self):
        # Backend changes too, so the API would restart first if the build didn't stop deploy.
        self.push_change({"FantasyFootball.Api/Program.cs": "// v2\n"}, "api and web change")
        self.fake("npm", stdout="error TS2322: type mismatch\n", exit=1)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertIn("error TS2322", result.stdout)
        self.assertEqual(self.calls("launchctl", "curl"), [])

    def test_web_job_serves_the_build_with_vite_preview_on_a_strict_port(self):
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        web = self.job_file(WEB_LABEL)
        self.assertEqual(
            web["ProgramArguments"],
            [
                str(self.fakes / "node"),
                str(self.live / "web/node_modules/vite/bin/vite.js"),
                "preview",
                *("--host", "127.0.0.1", "--port", "5173", "--strictPort"),
            ],
        )
        self.assertEqual(web["WorkingDirectory"], str(self.live / "web"))

    def test_smoke_check_fetches_a_hashed_asset_the_served_page_references(self):
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        status = ["curl", "-s", "-o", "/dev/null", "-w", "%{http_code}"]
        self.assertEqual(
            self.calls("curl"),
            [
                [*status, SITE],
                ["curl", "-fsS", SITE],
                [*status, ASSET],
                [*status, HEALTH],
            ],
        )
        self.assertIn(f"OK 200 {ASSET}", result.stdout)

    def test_served_page_without_a_hashed_asset_fails_deploy_diagnosing_the_web_job(self):
        # The dev server's page loads /src/main.tsx, not a built asset.
        self.fake("curl -fsS", stdout='<script type="module" src="/src/main.tsx"></script>\n')
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertEqual(
            result.stderr.splitlines()[:2],
            [
                f"FAILED {SITE} references no hashed asset under /assets/; is it serving the build?",
                f"Diagnostics for {WEB_LABEL} (launchctl print {self.uid_target(WEB_LABEL)}):",
            ],
        )
        self.assertNotIn(HEALTH, " ".join(map(" ".join, self.calls("curl"))))


if __name__ == "__main__":
    unittest.main()
