import { beforeEach, describe, expect, it } from "vitest";
import { readLastLeague, writeLastLeague } from "./leaguePrefs";

describe("readLastLeague", () => {
  beforeEach(() => localStorage.clear());

  it("reads back what was written", () => {
    writeLastLeague({ provider: "sleeper", leagueId: "L1" });
    expect(readLastLeague()).toEqual({ provider: "sleeper", leagueId: "L1" });
  });

  it.each([
    ["nothing stored", null],
    ["corrupt JSON", "{nope"],
    ["not an object", '"sleeper"'],
    ["a missing field", '{"provider":"sleeper"}'],
    ["an empty field", '{"provider":"","leagueId":"L1"}'],
    ["a non-string field", '{"provider":"sleeper","leagueId":7}'],
  ])("returns null for %s", (_case, stored) => {
    if (stored !== null) localStorage.setItem("fft-last-league", stored);
    expect(readLastLeague()).toBeNull();
  });
});
