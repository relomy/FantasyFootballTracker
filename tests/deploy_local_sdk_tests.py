"""Behavior tests for scripts/deploy-local.sh: it refuses, before the checkout moves, a commit
whose global.json no installed .NET SDK satisfies (#340)."""

import unittest
from pathlib import Path

from tests.deploy_local_harness import DeployLocalHarness

GLOBAL_JSON = '{\n  "sdk": {\n    "version": "11.0.101",\n    "rollForward": "latestPatch"\n  }\n}\n'


class DeployLocalSdkTests(DeployLocalHarness):
    def test_sdk_missing_for_the_incoming_commit_refuses_before_changing_the_checkout(self):
        head = self.head()
        self.push_change({"global.json": GLOBAL_JSON}, "raise the SDK pin")
        self.fake("dotnet --version", stderr="A compatible .NET SDK was not found.\n", exit=155)
        self.fake("dotnet --list-sdks", stdout="10.0.405 [/usr/local/share/dotnet/sdk]\n")
        pkg = "dotnet-sdk-11.0.101-osx-arm64.pkg"

        for args in ((), ("--dry-run",)):
            with self.subTest(args=args):
                self.forget_calls()

                result = self.deploy(*args)

                self.assertEqual(result.returncode, 1)
                self.assertEqual(
                    result.stderr.splitlines(),
                    [
                        "Refusing to deploy: no installed .NET SDK satisfies the incoming"
                        " global.json, which requires 11.0.101. dotnet --version said:",
                        "  A compatible .NET SDK was not found.",
                        "Installed SDKs:",
                        "  10.0.405 [/usr/local/share/dotnet/sdk]",
                        "Install it on this host (macOS arm64), then re-run this script:",
                        "  curl -fLO https://builds.dotnet.microsoft.com/dotnet/Sdk/11.0.101/" + pkg,
                        f"  sudo installer -pkg {pkg} -target /",
                    ],
                )
                self.assertEqual(
                    self.calls(), [["dotnet", "--version"], ["dotnet", "--list-sdks"]]
                )
                self.assertEqual(self.head(), head)

    def test_matching_sdk_for_the_incoming_commit_deploys_it(self):
        upstream = self.push_change({"global.json": GLOBAL_JSON}, "raise the SDK pin")
        self.fake("curl", stdout="200")

        result = self.deploy()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.head(), upstream)
        check = self.call_entries()[0]
        self.assertEqual([check["tool"], *check["args"]], ["dotnet", "--version"])
        # Checked outside the checkout, against the incoming pin.
        self.assertNotEqual(Path(check["cwd"]), self.live)
        self.assertEqual(check["global_json"], GLOBAL_JSON)
        self.assertFalse(Path(check["cwd"]).exists())
        self.assertIn(["dotnet", "build", "FantasyFootball.Api"], self.calls("dotnet"))

    def test_dry_run_checks_the_already_fetched_upstream_without_fetching(self):
        self.push_change({"global.json": GLOBAL_JSON}, "raise the SDK pin")
        self.fake("dotnet --version", exit=155)
        fetched = self.git(self.live, "rev-parse", "@{u}")

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.calls("dotnet"), [])
        self.assertEqual(self.git(self.live, "rev-parse", "@{u}"), fetched)


if __name__ == "__main__":
    unittest.main()
