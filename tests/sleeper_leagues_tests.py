"""Behavior tests for scripts/sleeper_leagues.py, using synthetic data and no network."""

import contextlib
import importlib.util
import io
import unittest
import urllib.error
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "sleeper_leagues.py"
spec = importlib.util.spec_from_file_location("sleeper_leagues", SCRIPT)
sleeper_leagues = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sleeper_leagues)

USER_ID = "1" + "0" * 15 + "901"
LEAGUES = [
    {"league_id": "1" + "0" * 15 + "902", "name": "Alpha"},
    {"league_id": "1" + "0" * 15 + "903", "name": "Beta"},
]


def fake_fetch(user_leagues=None, fail=None):
    """Build a fetch(path) that serves synthetic Sleeper responses and records paths."""
    calls = []

    def fetch(path):
        calls.append(path)
        if fail:
            raise fail
        if path == "/v1/state/nfl":
            return {"league_season": "2026"}
        if path in ("/v1/user/someone", f"/v1/user/{USER_ID}"):
            return {"user_id": USER_ID}
        if path == f"/v1/user/{USER_ID}/leagues/nfl/2026":
            return LEAGUES if user_leagues is None else user_leagues
        return None

    fetch.calls = calls
    return fetch


def run(argv, fetch):
    out, err = io.StringIO(), io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
        code = sleeper_leagues.main(argv, fetch)
    return code, out.getvalue(), err.getvalue()


class SleeperLeaguesTests(unittest.TestCase):
    def test_username_and_user_id_print_the_same_leagues(self):
        by_name = run(["someone"], fake_fetch())
        by_id = run([USER_ID], fake_fetch())
        self.assertEqual(by_name, by_id)
        self.assertEqual(by_name[0], 0)
        self.assertEqual(
            by_name[1], f"{LEAGUES[0]['league_id']}\tAlpha\n{LEAGUES[1]['league_id']}\tBeta\n"
        )

    def test_username_is_resolved_before_listing_leagues(self):
        fetch = fake_fetch()
        run(["someone"], fetch)
        self.assertEqual(fetch.calls[0], "/v1/user/someone")
        self.assertIn(f"/v1/user/{USER_ID}/leagues/nfl/2026", fetch.calls)

    def test_unknown_user_is_an_error(self):
        code, out, err = run(["nobody"], fake_fetch())
        self.assertNotEqual(code, 0)
        self.assertEqual(out, "")
        self.assertIn("nobody", err)

    def test_no_leagues_says_so(self):
        code, out, err = run(["someone"], fake_fetch(user_leagues=[]))
        self.assertEqual(code, 0)
        self.assertIn("no leagues", err.lower())
        self.assertIn("2026", err)
        self.assertEqual(out, "")

    def test_network_failure_is_an_error(self):
        code, out, err = run(["someone"], fake_fetch(fail=urllib.error.URLError("down")))
        self.assertNotEqual(code, 0)
        self.assertEqual(out, "")
        self.assertIn("down", err)


if __name__ == "__main__":
    unittest.main()
