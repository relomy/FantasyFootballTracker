import { describe, expect, it } from "vitest";
import {
  freeCount,
  leagueState,
  leagueStates,
  ownedByViewingAsTeam,
  type ViewingAsTeams,
} from "./ownershipStates";
import type {
  LeagueAvailability,
  PlayerOwnership,
  PlayerOwnershipEntry,
} from "@/types/dtos";

const FREE: LeagueAvailability = { state: "free" };
const OWNED: LeagueAvailability = { state: "owned" };

const entry = (
  leagueId: string,
  over: Partial<PlayerOwnershipEntry> = {},
): PlayerOwnershipEntry => ({
  provider: "sleeper",
  leagueId,
  ownedByMe: false,
  leagueAvailability: FREE,
  ...over,
});
const ownedBy = (
  leagueId: string,
  teamId: string,
  over: Partial<PlayerOwnershipEntry> = {},
) =>
  entry(leagueId, {
    leagueAvailability: OWNED,
    teamId,
    teamName: teamId,
    ...over,
  });

const ref = (leagueId: string) => ({ provider: "sleeper", leagueId });
const ownership = (ownerships: PlayerOwnershipEntry[]): PlayerOwnership => ({
  playerId: "1",
  fullName: "P",
  ownerships,
});
/** The Viewing-as team per league key; a league absent from it has none. */
const viewingAs = (teams: Record<string, string>) =>
  new Map(Object.entries(teams).map(([l, t]) => [`sleeper:${l}`, t]));
const NONE = viewingAs({});

const stateIn = (e: PlayerOwnershipEntry, teams: ViewingAsTeams = NONE) =>
  leagueState(ref(e.leagueId), ownership([e]), teams);

describe("leagueStates", () => {
  it("is unknown for every league without ownership data", () => {
    const states = leagueStates([ref("a"), ref("b")], undefined, NONE);
    expect(states.every((s) => s.state === "unknown")).toBe(true);
  });

  it.each(["unavailableLeague", "incompleteRoster"] as const)(
    "is unknown when the server's verdict is unknown (%s)",
    (reason) => {
      const s = stateIn(
        entry("a", { leagueAvailability: { state: "unknown", reason } }),
      );
      expect(s.state).toBe("unknown");
    },
  );

  it("is free when the server's verdict is free", () => {
    expect(stateIn(entry("a")).state).toBe("free");
  });

  it("is owned, naming the team, when the verdict is owned by a team not Viewing as", () => {
    const s = stateIn(
      ownedBy("a", "t1", { teamName: "Theirs", ownerName: "Bob" }),
      viewingAs({ a: "t2" }),
    );
    expect(s).toMatchObject({ state: "owned", team: "Theirs", owner: "Bob" });
  });

  it("is mine when the owning team is the Viewing-as team", () => {
    expect(stateIn(ownedBy("a", "t1"), viewingAs({ a: "t1" })).state).toBe(
      "mine",
    );
  });

  it.each([true, false])(
    "stays owned for a team that is not the Viewing-as team, whatever ownedByMe (%s) says",
    (ownedByMe) => {
      const e = ownedBy("a", "t1", { ownedByMe });
      expect(stateIn(e, viewingAs({ a: "t2" })).state).toBe("owned");
      expect(stateIn(e, NONE).state).toBe("owned");
    },
  );

  it("compares against each league's own Viewing-as team", () => {
    const states = leagueStates(
      [ref("a"), ref("b")],
      ownership([ownedBy("a", "t1"), ownedBy("b", "t1")]),
      viewingAs({ b: "t1" }),
    );
    expect(states.map((s) => s.state)).toEqual(["owned", "mine"]);
  });

  it("is unknown, never free, for a configured league with no entry (ADR-0004)", () => {
    const states = leagueStates([ref("a")], ownership([]), NONE);
    expect(states.map((s) => s.state)).toEqual(["unknown"]);
  });
});

describe("ownedByViewingAsTeam", () => {
  it("counts an owned verdict only on that league's Viewing-as team", () => {
    const e = ownedBy("a", "t1");
    expect(ownedByViewingAsTeam(e, viewingAs({ a: "t1" }))).toBe(true);
    expect(ownedByViewingAsTeam(e, viewingAs({ a: "t2" }))).toBe(false);
    expect(ownedByViewingAsTeam(e, NONE)).toBe(false);
  });

  it("never counts a team id without an owned verdict", () => {
    const e = entry("a", {
      teamId: "t1",
      leagueAvailability: { state: "unknown", reason: "incompleteRoster" },
    });
    expect(ownedByViewingAsTeam(e, viewingAs({ a: "t1" }))).toBe(false);
  });
});

describe("freeCount", () => {
  it("counts only free leagues", () => {
    const states = leagueStates(
      [ref("a"), ref("b"), ref("c")],
      ownership([ownedBy("a", "t"), entry("b")]),
      NONE,
    );
    expect(freeCount(states)).toBe(1);
  });
});
