import { describe, expect, it } from "vitest";
import {
  availableCount,
  availableState,
  countedCount,
  isAvailable,
  LEAGUE_STATE,
  leagueState,
  leagueStates,
  ownedByViewingAsTeam,
  textOf,
  type ViewingAsTeams,
} from "./ownershipStates";
import type {
  LeagueAvailability,
  PlayerOwnership,
  PlayerOwnershipEntry,
} from "@/types/dtos";

const FREE: LeagueAvailability = { state: "freeAgent" };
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
  it("carries the owning slot into an owned league's state", () => {
    expect(stateIn(ownedBy("a", "t1", { slot: "reserve" })).slot).toBe(
      "reserve",
    );
  });

  it("is unknown for every league without ownership data", () => {
    const states = leagueStates([ref("a"), ref("b")], undefined, NONE);
    expect(states.every((s) => s.state === "unknown")).toBe(true);
  });

  it.each([
    "unavailableLeague",
    "incompleteRoster",
    "waiverStatusUnavailable",
  ] as const)(
    "is unknown when the server's verdict is unknown (%s)",
    (reason) => {
      const s = stateIn(
        entry("a", { leagueAvailability: { state: "unknown", reason } }),
      );
      expect(s.state).toBe("unknown");
      expect(s.reason).toBe(reason);
    },
  );

  it.each([
    ["waiverStatusUnavailable", "Unknown · waiver status"],
    ["unavailableLeague", "Unknown · league unavailable"],
    ["incompleteRoster", "Unknown · incomplete roster"],
  ] as const)(
    "names the %s reason in its row; the chip is a plain ?",
    (reason, row) => {
      const s = stateIn(
        entry("a", { leagueAvailability: { state: "unknown", reason } }),
      );
      expect(textOf(s)).toEqual({ chip: "?", row });
    },
  );

  it("is a plain Unknown when no reason is known", () => {
    const s = leagueState(ref("a"), undefined, NONE);
    expect(textOf(s)).toEqual({ chip: "?", row: "Unknown" });
  });

  it("is a free agent when the server's verdict is freeAgent", () => {
    expect(stateIn(entry("a")).state).toBe("freeAgent");
  });

  it("is on waivers, carrying the clear time, when the verdict is onWaivers", () => {
    const s = stateIn(
      entry("a", {
        leagueAvailability: {
          state: "onWaivers",
          waiverClearsAt: "2026-12-07T08:00:00+00:00",
        },
      }),
    );
    expect(s).toMatchObject({
      state: "waivers",
      clearsAt: "2026-12-07T08:00:00+00:00",
    });
  });

  it("is on waivers with no clear time when the server does not know it", () => {
    const s = stateIn(
      entry("a", { leagueAvailability: { state: "onWaivers" } }),
    );
    expect(s.state).toBe("waivers");
    expect(s.clearsAt).toBeUndefined();
  });

  it("is No roster slot when the league's lineup does not use the position", () => {
    const s = stateIn(
      entry("a", { leagueAvailability: { state: "noRosterSlot" } }),
    );
    expect(s.state).toBe("noRosterSlot");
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

describe("availableCount", () => {
  it("counts free agent and waiver leagues, never owned, unknown or no slot", () => {
    const states = leagueStates(
      [ref("a"), ref("b"), ref("c"), ref("d"), ref("e")],
      ownership([
        ownedBy("a", "t"),
        entry("b"),
        entry("c", { leagueAvailability: { state: "onWaivers" } }),
        entry("d", { leagueAvailability: { state: "noRosterSlot" } }),
      ]),
      NONE,
    );
    expect(availableCount(states)).toBe(2);
  });
});

describe("countedCount", () => {
  it("counts every league that can use the player, leaving out no roster slot", () => {
    const states = leagueStates(
      [ref("a"), ref("b"), ref("c")],
      ownership([
        ownedBy("a", "t"),
        entry("b", { leagueAvailability: { state: "noRosterSlot" } }),
      ]),
      NONE,
    );
    expect(countedCount(states)).toBe(2);
  });
});

describe("LEAGUE_STATE", () => {
  it("marks only free agent and waivers available", () => {
    const available = (
      Object.keys(LEAGUE_STATE) as (keyof typeof LEAGUE_STATE)[]
    ).filter(isAvailable);
    expect(available.toSorted()).toEqual(["freeAgent", "waivers"]);
  });
});

describe("availableState", () => {
  it("maps a trending Available in entry through the same verdict table", () => {
    const base = { provider: "sleeper", leagueId: "a", leagueName: "A" };
    expect(availableState({ ...base, state: "freeAgent" }).state).toBe(
      "freeAgent",
    );
    expect(
      availableState({
        ...base,
        state: "onWaivers",
        waiverClearsAt: "2026-12-07T08:00:00Z",
      }),
    ).toMatchObject({ state: "waivers", clearsAt: "2026-12-07T08:00:00Z" });
  });
});
