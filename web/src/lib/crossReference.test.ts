import { describe, expect, it } from "vitest";
import {
  droppedOnRoster,
  rosteredEverywhere,
  worthALook,
} from "./crossReference";
import type { OwnershipSummary, Player, TrendingPlayer } from "@/types/dtos";

const player = (id: string): Player => ({
  playerId: id,
  fullName: `P${id}`,
  position: "WR",
  nflTeam: "X",
});

const own = (freeIn: string[], checked = 3): OwnershipSummary => ({
  headline: freeIn.length === 0 ? "owned" : "ownedInSome",
  ownedLeagues: checked - freeIn.length,
  checkedLeagues: checked,
  unavailableLeagues: 0,
  ownedIn: [],
  availableIn: freeIn.map((leagueId) => ({
    provider: "sleeper",
    leagueId,
    leagueName: leagueId,
    state: "freeAgent" as const,
  })),
  asOfUtc: null,
});

const tp = (
  id: string,
  ownership: OwnershipSummary | null,
): TrendingPlayer => ({
  player: player(id),
  activityCount: 10,
  ownership,
});

describe("worthALook", () => {
  const adds = [
    tp("1", own(["a"])),
    tp("2", own([])),
    tp("3", null),
    tp("4", own(["b"])),
  ];

  it("keeps trending players free in at least one league, in order", () => {
    expect(worthALook(adds).map((t) => t.player.playerId)).toEqual(["1", "4"]);
  });

  it("narrows to one league and respects the limit", () => {
    expect(
      worthALook(adds, { leagueId: "b" }).map((t) => t.player.playerId),
    ).toEqual(["4"]);
    expect(worthALook(adds, { limit: 1 })).toHaveLength(1);
  });
});

describe("rosteredEverywhere", () => {
  it("includes only players known to be owned in every checked league", () => {
    const adds = [tp("1", own(["a"])), tp("2", own([])), tp("3", null)];
    expect(rosteredEverywhere(adds).map((t) => t.player.playerId)).toEqual([
      "2",
    ]);
  });
});

describe("droppedOnRoster", () => {
  it("intersects trending drops with roster ids", () => {
    const drops = [tp("1", null), tp("2", null)];
    expect(
      droppedOnRoster(drops, new Set(["2"])).map((t) => t.player.playerId),
    ).toEqual(["2"]);
  });
});
