import { beforeEach, describe, expect, it, vi } from "vitest";
import { renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import * as api from "@/lib/apiClient";
import {
  LEAGUES,
  entry,
  free,
  rosterWith,
  taken,
  unmatched,
} from "@/test/waiverRanksPage";
import type { PlayerOwnership, Roster } from "@/types/dtos";
import {
  useOwnershipStandings,
  useTrendingStandings,
  useVerdictStandings,
} from "./useStandings";
import {
  freeIn,
  makeOwnership,
  makeTrendingPlayer,
  onWaiversIn,
  ownedIn,
} from "@/test/marketFixtures";

vi.mock("@/lib/apiClient");
const getRosters = vi.mocked(api.getRosters);
const getOwnership = vi.mocked(api.getOwnership);

const [league] = LEAGUES as [(typeof LEAGUES)[number]];

/** "p1" is on my team (t1); the server's ownership says team `teamId` owns them. */
const ownedBy = (teamId: string): PlayerOwnership => ({
  playerId: "p1",
  fullName: "p1",
  ownerships: [
    {
      provider: "sleeper",
      leagueId: "L1",
      teamId,
      ownedByMe: true,
      leagueAvailability: taken,
    },
  ],
});

function render<T>(hook: () => T) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>{children}</QueryClientProvider>
  );
  return renderHook(hook, { wrapper }).result;
}

const roster = (mine: string[]): Roster => rosterWith("L1", mine);

const trendingItem = (o: Parameters<typeof makeOwnership>[0]) =>
  makeTrendingPlayer({ ownership: makeOwnership(o) });

// Each source, asked about "p1", who is taken in the league, by me unless `by` says otherwise.
const SOURCES = {
  ownership: (by: "me" | "them") => {
    getOwnership.mockResolvedValue(ownedBy(by === "me" ? "t1" : "t2"));
    const result = render(
      () => useOwnershipStandings([league], ["p1"]).standingOf,
    );
    return () => result.current("p1", league);
  },
  verdict: (by: "me" | "them") => {
    if (by === "them") getRosters.mockResolvedValue(roster([]));
    const result = render(() => useVerdictStandings([league]));
    return () => result.current(entry("RB1", "p1", [taken]), league);
  },
  trending: (by: "me" | "them") => {
    if (by === "them") getRosters.mockResolvedValue(roster([]));
    const item = trendingItem({
      ownedIn: [ownedIn("L1", "Alpha", by === "me" ? "t1" : "t2")],
    });
    const result = render(() => useTrendingStandings([league]));
    return () => result.current(item, league);
  },
};

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  getRosters.mockResolvedValue(roster(["p1"]));
});

const says = (standing: () => unknown, state: string, mineUnchecked = false) =>
  waitFor(() =>
    expect(standing()).toMatchObject({ state: { state }, mineUnchecked }),
  );

describe.each(Object.entries(SOURCES))("standings from %s", (_, source) => {
  it("says mine for a player on the Viewing-as team", async () => {
    await says(source("me"), "mine");
  });

  it("says owned for a player on another team", async () => {
    await says(source("them"), "owned");
  });

  it("is still checking a taken player until the roster is read", async () => {
    getRosters.mockReturnValue(new Promise(() => {}));
    const standing = source("me");
    await waitFor(() => expect(getRosters).toHaveBeenCalled());
    // Long enough for an ownership read to have answered.
    await new Promise((r) => setTimeout(r, 20));
    expect(standing()).toEqual({ state: null, mineUnchecked: false });
  });

  it("couldn't check whether it is mine when the roster fails", async () => {
    getRosters.mockRejectedValue(new Error("down"));
    await says(source("me"), "owned", true);
  });
});

describe("standings", () => {
  it("never waits on a roster for a player who isn't taken", () => {
    getRosters.mockReturnValue(new Promise(() => {}));
    const result = render(() => useVerdictStandings([league]));
    expect(
      result.current(entry("RB1", "p1", [free]), league).state?.state,
    ).toBe("freeAgent");
  });

  it("has nothing to check for an Unmatched player", () => {
    const result = render(() => useVerdictStandings([league]));
    expect(
      result.current(unmatched("RB1", "Nobody"), league).state?.state,
    ).toBe("unknown");
  });

  it("is still checking until ownership is read", () => {
    getOwnership.mockReturnValue(new Promise(() => {}));
    const result = render(
      () => useOwnershipStandings([league], ["p1"]).standingOf,
    );
    expect(result.current("p1", league).state).toBeNull();
  });
});

const inLeague = (leagueId: string) => ({
  provider: "sleeper",
  leagueId,
  name: leagueId,
  season: 2026,
});

describe("standings from a trending item's ownership summary", () => {
  const [first, second, third] = ["L1", "L2", "L3"].map(inLeague) as [
    typeof league,
    typeof league,
    typeof league,
  ];
  const three = [first, second, third];
  const states = (item: ReturnType<typeof trendingItem>) => {
    const result = render(() => useTrendingStandings(three));
    return three.map((l) => result.current(item, l).state?.state);
  };

  it("reads free agent and waivers, with the clear time", () => {
    const item = trendingItem({
      checkedLeagues: 2,
      availableIn: [
        freeIn("L1", "A"),
        onWaiversIn("L2", "B", "2026-12-30T08:00:00Z"),
      ],
    });
    const result = render(() => useTrendingStandings(three));
    expect(result.current(item, first).state?.state).toBe("freeAgent");
    expect(result.current(item, second).state).toMatchObject({
      state: "waivers",
      clearsAt: "2026-12-30T08:00:00Z",
    });
  });

  it("says no roster slot for an unlisted league when none was unavailable", () => {
    const item = trendingItem({
      checkedLeagues: 1,
      availableIn: [freeIn("L1", "A")],
    });
    expect(states(item)).toEqual(["freeAgent", "noRosterSlot", "noRosterSlot"]);
  });

  // The summary only counts them, so it cannot say which is which.
  it("couldn't check any unlisted league when one was unavailable", () => {
    const item = trendingItem({
      checkedLeagues: 1,
      unavailableLeagues: 1,
      availableIn: [freeIn("L1", "A")],
    });
    expect(states(item)).toEqual(["freeAgent", "unknown", "unknown"]);
  });

  it("couldn't check any league without a summary", () => {
    const item = makeTrendingPlayer({ ownership: null });
    expect(states(item)).toEqual(["unknown", "unknown", "unknown"]);
  });

  it("couldn't check whether it is mine when the summary names no team", async () => {
    const item = trendingItem({ ownedIn: [ownedIn("L1", "Alpha")] });
    const result = render(() => useTrendingStandings([league]));
    await says(() => result.current(item, league), "owned", true);
  });
});
