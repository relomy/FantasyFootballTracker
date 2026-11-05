import { describe, expect, it } from "vitest";
import { freeCount, isMine, leagueStates } from "./ownershipStates";
import type { PlayerOwnership, PlayerOwnershipEntry } from "@/types/dtos";

const entry = (
  leagueId: string,
  over: Partial<PlayerOwnershipEntry> = {},
): PlayerOwnershipEntry => ({
  provider: "sleeper",
  leagueId,
  ownedByMe: false,
  dataIncomplete: false,
  ...over,
});
const refs = [
  { provider: "sleeper", leagueId: "a" },
  { provider: "sleeper", leagueId: "b" },
  { provider: "sleeper", leagueId: "c" },
  { provider: "sleeper", leagueId: "d" },
];
const ownership = (ownerships: PlayerOwnershipEntry[]): PlayerOwnership => ({
  playerId: "1",
  fullName: "P",
  ownerships,
});

describe("leagueStates", () => {
  it("is unknown for every league without ownership data", () => {
    expect(
      leagueStates(refs, undefined).every((s) => s.state === "unknown"),
    ).toBe(true);
  });

  it("distinguishes free, owned, mine and incomplete", () => {
    const states = leagueStates(
      refs,
      ownership([
        entry("a", { teamId: "t", teamName: "Mine", ownedByMe: true }),
        entry("b", { teamId: "t", teamName: "Theirs" }),
        entry("c"),
        entry("d", { dataIncomplete: true }),
      ]),
    );
    expect(states.map((s) => s.state)).toEqual([
      "mine",
      "owned",
      "free",
      "unknown",
    ]);
    expect(states[1].team).toBe("Theirs");
  });

  it("treats a missing league entry as free only when the data was returned", () => {
    expect(leagueStates(refs.slice(0, 1), ownership([]))[0].state).toBe("free");
  });

  it("keeps ownedByMe=false neutral (owned, never 'not mine')", () => {
    const [s] = leagueStates(
      refs.slice(0, 1),
      ownership([entry("a", { teamId: "t" })]),
    );
    expect(s.state).toBe("owned");
  });
});

describe("freeCount", () => {
  it("counts only free leagues", () => {
    const states = leagueStates(refs, ownership([entry("a", { teamId: "t" })]));
    expect(freeCount(states)).toBe(3);
  });
});

describe("isMine", () => {
  it("is true only for an explicit ownedByMe true", () => {
    expect(isMine({ ownedByMe: true })).toBe(true);
    expect(isMine({ ownedByMe: false })).toBe(false);
    expect(isMine({})).toBe(false);
  });
});
