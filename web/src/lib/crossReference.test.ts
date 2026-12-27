import { describe, expect, it } from "vitest";
import {
  droppedOnRoster,
  availableInLabel,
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

describe("availableInLabel", () => {
  it("reports available-in-N-of-M", () => {
    expect(availableInLabel(own(["a", "b"], 3))).toBe("Available in 2 of 3");
    expect(availableInLabel(own([], 3))).toBe("Available in 0 of 3");
  });
  it("is null without ownership data", () => {
    expect(availableInLabel(null)).toBeNull();
  });
  it("names the cause, never 0 of 0, when no league was counted", () => {
    expect(availableInLabel({ ...own([], 0), unavailableLeagues: 2 })).toBe(
      "Availability unknown",
    );
    expect(availableInLabel({ ...own([], 0), unavailableLeagues: 0 })).toBe(
      "No roster slot in your leagues",
    );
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
