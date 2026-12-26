#!/usr/bin/env python3
"""Print the league id and name of each NFL league a Sleeper user is in this season.

Usage: python3 scripts/sleeper_leagues.py <username-or-user-id>

Reads Sleeper's public API only. Paste the ids into Leagues:sleeper or LEAGUE_IDS_SLEEPER.
"""

import json
import sys
import urllib.error
import urllib.parse
import urllib.request

BASE_URL = "https://api.sleeper.app"


def http_fetch(path):
    """GET a Sleeper path and return its JSON, or None on 404."""
    try:
        with urllib.request.urlopen(BASE_URL + path, timeout=15) as response:
            return json.load(response)
    except urllib.error.HTTPError as error:
        if error.code == 404:
            return None
        raise


def main(argv, fetch=http_fetch):
    if len(argv) != 1 or argv[0].startswith("-"):
        print("usage: sleeper_leagues.py <username-or-user-id>", file=sys.stderr)
        return 2
    who = argv[0]
    try:
        # The leagues endpoint takes only the numeric user id, so resolve first.
        user = fetch("/v1/user/" + urllib.parse.quote(who, safe=""))
        if not isinstance(user, dict) or not user.get("user_id"):
            print(f"error: Sleeper has no user '{who}'.", file=sys.stderr)
            return 1
        state = fetch("/v1/state/nfl")
        season = state.get("league_season") if isinstance(state, dict) else None
        if not season:
            print("error: Sleeper's NFL state has no league_season.", file=sys.stderr)
            return 1
        leagues = fetch(f"/v1/user/{user['user_id']}/leagues/nfl/{season}")
        if leagues is None:
            leagues = []
    except (urllib.error.URLError, OSError, ValueError) as error:
        print(f"error: Sleeper API request failed: {error}", file=sys.stderr)
        return 1
    if not leagues:
        print(f"'{who}' has no leagues for the {season} season.", file=sys.stderr)
        return 0
    for league in leagues:
        print(f"{league['league_id']}\t{league['name']}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
