"""Behavior tests for scripts/deploy-local.sh: it refuses, before the checkout moves, a commit
whose global.json no installed .NET SDK satisfies (#340)."""

import subprocess
import unittest
from pathlib import Path

from tests.deploy_local_harness import DeployLocalHarness

GLOBAL_JSON = '{\n  "sdk": {\n    "version": "11.0.101",\n    "rollForward": "latestPatch"\n  }\n}\n'
SIGNER = "Developer ID Installer: Microsoft Corporation (UBF8T346G9)"
PKG = '"$d/dotnet-sdk-11.0.101-osx-arm64.pkg"'


class DeployLocalSdkTests(DeployLocalHarness):
    def test_sdk_missing_for_the_incoming_commit_refuses_before_changing_the_checkout(self):
        head = self.head()
        self.push_change({"global.json": GLOBAL_JSON}, "raise the SDK pin")
        self.fake("dotnet --version", stderr="A compatible .NET SDK was not found.\n", exit=155)
        self.fake("dotnet --list-sdks", stdout="10.0.405 [/usr/local/share/dotnet/sdk]\n")

        self.git(self.live, "fetch", "-q")
        for args in ((), ("--dry-run",)):
            with self.subTest(args=args):
                self.forget_calls()

                result = self.deploy(*args)

                self.assertEqual(result.returncode, 1)
                self.assertEqual(
                    result.stderr.splitlines(),
                    [
                        "Refusing to deploy: no installed .NET SDK satisfies the incoming"
                        " global.json, which requires 11.0.101.",
                        f"SDKs installed for {self.fakes / 'dotnet'}:",
                        "  10.0.405 [/usr/local/share/dotnet/sdk]",
                        "Install it on this host (macOS arm64), then re-run this script."
                        " Paste all of these lines;",
                        f"they install only a package signed by {SIGNER}:",
                        "  d=$(mktemp -d) &&",
                        f"  curl -fLo {PKG} https://builds.dotnet.microsoft.com/dotnet/Sdk/"
                        "11.0.101/dotnet-sdk-11.0.101-osx-arm64.pkg &&",
                        f"  pkgutil --check-signature {PKG} &&",
                        f"  pkgutil --check-signature {PKG} | grep -F '{SIGNER}' &&",
                        f"  sudo installer -pkg {PKG} -target /",
                    ],
                )
                self.assertEqual(
                    self.calls(), [["dotnet", "--version"], ["dotnet", "--list-sdks"]]
                )
                self.assertEqual(self.head(), head)

    def test_printed_commands_install_only_a_downloaded_package_microsoft_signed(self):
        self.push_change({"global.json": GLOBAL_JSON}, "raise the SDK pin")
        self.fake("dotnet --version", exit=155)
        lines = self.deploy().stderr.splitlines()
        commands = "\n".join(lines[lines.index("  d=$(mktemp -d) &&") :])
        signed = f"    1. {SIGNER}\n"
        cases = (
            ("all steps pass", 0, 0, signed, True),
            ("download fails", 22, 0, signed, False),
            ("signature check fails", 0, 1, signed, False),
            ("another signer", 0, 0, "    1. Developer ID Installer: Someone Else\n", False),
        )

        for name, curl_exit, pkgutil_exit, signature, installs in cases:
            with self.subTest(name):
                self.forget_calls()
                self.fake("curl", exit=curl_exit)
                self.fake("pkgutil", stdout=signature, exit=pkgutil_exit)

                subprocess.run(["sh", "-c", commands], env=self.env, capture_output=True)

                self.assertEqual(bool(self.calls("sudo")), installs)

    def test_other_dotnet_failures_show_what_dotnet_said(self):
        self.push_change({"global.json": GLOBAL_JSON}, "raise the SDK pin")
        self.fake("dotnet --version", stderr="hostfxr could not be loaded\n", exit=131)

        result = self.deploy()

        self.assertEqual(result.returncode, 1)
        self.assertIn("dotnet --version said:\n  hostfxr could not be loaded\n", result.stderr)

    def test_dry_run_with_a_matching_sdk_passes_without_moving_the_checkout(self):
        head = self.head()
        upstream = self.push_change({"global.json": GLOBAL_JSON}, "raise the SDK pin")
        self.git(self.live, "fetch", "-q")

        result = self.deploy("--dry-run")

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(f"with upstream {upstream[:7]}", result.stdout)
        self.assertEqual(self.calls("dotnet")[0], ["dotnet", "--version"])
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
