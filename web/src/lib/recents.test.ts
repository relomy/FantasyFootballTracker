import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  addRecent,
  clearRecents,
  readRecents,
  recentsSnapshot,
  subscribeRecents,
} from "./recents";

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
        { playerId: "4", fullName: "Bad position", position: 7 },
        { playerId: "5", fullName: "Bad team", nflTeam: null },
        { playerId: "6", fullName: "Full", position: "WR", nflTeam: "MIA" },
      ]),
    );
    expect(readRecents()).toEqual([
      { playerId: "1", fullName: "Good" },
      { playerId: "6", fullName: "Full", position: "WR", nflTeam: "MIA" },
    ]);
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

describe("recents store", () => {
  beforeEach(() => localStorage.clear());

  it("returns the same snapshot until storage changes", () => {
    const first = recentsSnapshot();
    expect(recentsSnapshot()).toBe(first);
    addRecent(p("1"));
    const second = recentsSnapshot();
    expect(second).not.toBe(first);
    expect(second.map((r) => r.playerId)).toEqual(["1"]);
    expect(recentsSnapshot()).toBe(second);
  });

  it("notifies subscribers on add and clear, until they unsubscribe", () => {
    const listener = vi.fn();
    const unsubscribe = subscribeRecents(listener);
    addRecent(p("1"));
    clearRecents();
    expect(listener).toHaveBeenCalledTimes(2);
    unsubscribe();
    addRecent(p("2"));
    expect(listener).toHaveBeenCalledTimes(2);
  });
});
