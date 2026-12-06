import { describe, expect, it } from "vitest";
import {
  DERIVED_NOTE,
  buildStatusLookup,
  droppedOnRoster,
  availableInLabel,
  groupMovesByTeam,
  rosteredEverywhere,
  worthALook,
} from "./crossReference";
import type {
  OwnershipSummary,
  Player,
  TrendingPlayer,
  WaiverEntry,
} from "@/types/dtos";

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

const waiver = (teamId: string, added: string): WaiverEntry => ({
  playerAdded: player(added),
  playerDropped: null,
  status: "claimed",
  addedByTeamId: teamId,
});

/** A claim whose team id and name are both `team`. */
const namedClaim = (team: string | null, id: string): WaiverEntry => ({
  playerAdded: player(id),
  playerDropped: null,
  status: "claimed",
  addedByTeamId: team,
  addedByTeamName: team,
});

describe("buildStatusLookup", () => {
  const lookup = buildStatusLookup({
    drops: [tp("1", null), tp("2", null)],
    adds: [tp("2", null), tp("3", null), tp("4", null)],
    waivers: [waiver("t1", "3"), waiver("t2", "5")],
    teamId: "t1",
  });

  it.each([
    ["1", "Dropped widely"],
    ["2", "Dropped widely"],
    ["3", "Just added"],
    ["4", "Trending up"],
    ["9", "Active"],
    ["5", "Active"],
  ])("labels player %s as %s", (id, label) => {
    expect(lookup(id).label).toBe(label);
  });

  it("marks every status as derived and exposes a note", () => {
    expect(lookup("9").derived).toBe(true);
    expect(DERIVED_NOTE).toMatch(/derived/i);
  });

  it("does not attribute waiver adds when no team is selected", () => {
    const none = buildStatusLookup({
      drops: [],
      adds: [],
      waivers: [waiver("t1", "3")],
      teamId: null,
    });
    expect(none("3").label).toBe("Active");
  });
});

describe("groupMovesByTeam", () => {
  it("groups consecutive moves by team name", () => {
    const groups = groupMovesByTeam([
      namedClaim("A", "1"),
      namedClaim("A", "2"),
      namedClaim("B", "3"),
      namedClaim("A", "4"),
    ]);
    expect(groups.map((g) => [g.team, g.moves.length])).toEqual([
      ["A", 2],
      ["B", 1],
      ["A", 1],
    ]);
  });
});
