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
import { useOwnershipStandings, useVerdictStandings } from "./useStandings";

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

// Each source, asked about "p1", who is taken in the league, by me unless `by` says otherwise.
const SOURCES = {
  ownership: (by: "me" | "them") => {
    getOwnership.mockResolvedValue(ownedBy(by === "me" ? "t1" : "t2"));
    const result = render(() => useOwnershipStandings([league], ["p1"]));
    return () => result.current("p1", league);
  },
  verdict: (by: "me" | "them") => {
    if (by === "them") getRosters.mockResolvedValue(roster([]));
    const result = render(() => useVerdictStandings([league]));
    return () => result.current(entry("RB1", "p1", [taken]), league);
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
    const result = render(() => useOwnershipStandings([league], ["p1"]));
    expect(result.current("p1", league).state).toBeNull();
  });
});
