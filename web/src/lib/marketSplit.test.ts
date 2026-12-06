import { describe, expect, it } from "vitest";
import { splitAdds } from "./crossReference";
import type { OwnershipSummary, TrendingPlayer } from "@/types/dtos";

const ref = (leagueId: string) => ({
  provider: "sleeper",
  leagueId,
  leagueName: leagueId,
});

const own = (
  freeIn: string[],
  ownedIn: string[],
  headline: OwnershipSummary["headline"],
): OwnershipSummary => ({
  headline,
  ownedLeagues: ownedIn.length,
  checkedLeagues: freeIn.length + ownedIn.length,
  unavailableLeagues: 0,
  ownedIn: ownedIn.map((id) => ({ ...ref(id), teamName: null, teamId: null })),
  availableIn: freeIn.map((id) => ({
    ...ref(id),
    state: "freeAgent" as const,
  })),
  asOfUtc: null,
});

const tp = (
  id: string,
  ownership: OwnershipSummary | null,
): TrendingPlayer => ({
  player: { playerId: id, fullName: id, position: "WR", nflTeam: "X" },
  activityCount: 1,
  ownership,
});

const ids = (items: TrendingPlayer[]) => items.map((t) => t.player.playerId);

describe("splitAdds", () => {
  const adds = [
    tp("free", own(["a"], ["b"], "ownedInSome")),
    tp("owned", own([], ["a", "b"], "owned")),
    tp("unknown", null),
  ];

  it("separates worth a look, rostered everywhere and the rest across leagues", () => {
    const s = splitAdds(adds);
    expect(ids(s.worthALook)).toEqual(["free"]);
    expect(ids(s.rostered)).toEqual(["owned"]);
    expect(ids(s.onTheMove)).toEqual(["unknown"]);
  });

  it("scopes to one league: free there, rostered there, otherwise on the move", () => {
    const s = splitAdds(adds, "b");
    expect(ids(s.worthALook)).toEqual([]);
    expect(ids(s.rostered)).toEqual(["free", "owned"]);
    expect(ids(s.onTheMove)).toEqual(["unknown"]);
  });
});
