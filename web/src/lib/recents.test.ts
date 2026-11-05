import { beforeEach, describe, expect, it } from "vitest";
import { addRecent, clearRecents, readRecents } from "./recents";

const p = (id: string) => ({ playerId: id, fullName: `Player ${id}` });

describe("recents", () => {
  beforeEach(() => localStorage.clear());

  it("starts empty and tolerates corrupt storage", () => {
    expect(readRecents()).toEqual([]);
    localStorage.setItem("fft:recentPlayers", "{nope");
    expect(readRecents()).toEqual([]);
  });

  it("drops malformed entries instead of trusting storage", () => {
    localStorage.setItem(
      "fft:recentPlayers",
      JSON.stringify([
        { playerId: "1", fullName: "Good" },
        { playerId: 2, fullName: "Bad id" },
        null,
        "x",
        { playerId: "3" },
      ]),
    );
    expect(readRecents()).toEqual([{ playerId: "1", fullName: "Good" }]);
  });

  it("puts the newest first, de-duplicates and caps at five", () => {
    for (const id of ["1", "2", "3", "4", "5", "6"]) addRecent(p(id));
    addRecent(p("3"));
    expect(readRecents().map((r) => r.playerId)).toEqual([
      "3",
      "6",
      "5",
      "4",
      "2",
    ]);
  });

  it("clears", () => {
    addRecent(p("1"));
    clearRecents();
    expect(readRecents()).toEqual([]);
  });
});
