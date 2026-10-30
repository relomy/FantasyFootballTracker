import { beforeEach, describe, expect, it } from "vitest";
import {
  clearViewingAs,
  readViewingAs,
  resolveViewingAs,
  writeViewingAs,
} from "./viewingAs";

const league = { provider: "sleeper", leagueId: "L1" };
const teams = ["t1", "t2", "t3"].map((teamId) => ({ teamId }));

beforeEach(() => localStorage.clear());

describe("viewingAs storage", () => {
  it("is null by default", () => {
    expect(readViewingAs(league)).toBeNull();
  });

  it("persists per league", () => {
    writeViewingAs(league, "t2");
    expect(readViewingAs(league)).toBe("t2");
    expect(readViewingAs({ ...league, leagueId: "L2" })).toBeNull();
  });

  it("clears", () => {
    writeViewingAs(league, "t2");
    clearViewingAs(league);
    expect(readViewingAs(league)).toBeNull();
  });
});

describe("resolveViewingAs", () => {
  it("never falls back to the first team", () => {
    expect(resolveViewingAs({ teams, stored: null })).toBeNull();
    expect(resolveViewingAs({ teams: [], stored: null })).toBeNull();
  });

  it("uses the stored team when it still exists", () => {
    expect(resolveViewingAs({ teams, stored: "t3" })).toBe("t3");
    expect(resolveViewingAs({ teams, stored: "gone" })).toBeNull();
  });

  it("prefers a single ownedByMe signal over nothing but not over an explicit choice", () => {
    expect(
      resolveViewingAs({ teams, stored: null, ownedByMeTeamIds: ["t2"] }),
    ).toBe("t2");
    expect(
      resolveViewingAs({ teams, stored: "t3", ownedByMeTeamIds: ["t2"] }),
    ).toBe("t3");
  });

  it("ignores ambiguous or unknown ownedByMe signals", () => {
    expect(
      resolveViewingAs({ teams, stored: null, ownedByMeTeamIds: ["t1", "t2"] }),
    ).toBeNull();
    expect(
      resolveViewingAs({ teams, stored: null, ownedByMeTeamIds: ["zz"] }),
    ).toBeNull();
  });
});
