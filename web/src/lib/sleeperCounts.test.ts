import { describe, expect, it } from "vitest";
import { sleeperCounts } from "./sleeperCounts";
import type { TrendingPlayers, TrendingSection } from "@/types/dtos";

const section = (
  activityType: "add" | "drop",
  counts: Record<string, number>,
  isUnavailable = false,
): TrendingSection => ({
  activityType,
  lookbackHours: 24,
  limit: 100,
  items: Object.entries(counts).map(([playerId, activityCount]) => ({
    player: { playerId, fullName: playerId, position: "WR", nflTeam: "SF" },
    activityCount,
    ownership: null,
  })),
  fetchedAtUtc: "2026-11-04T15:00:00Z",
  isStale: false,
  isUnavailable,
  isPartial: false,
  omittedCount: 0,
  message: null,
});
const trending = (
  adds: Record<string, number>,
  drops: Record<string, number>,
  unavailable = false,
): TrendingPlayers => ({
  query: { lookbackHours: 24, limit: 100 },
  adds: section("add", adds, unavailable),
  drops: section("drop", drops),
});

describe("sleeperCounts", () => {
  it("shows the day's count, and the week's only where the day has none", () => {
    const counts = sleeperCounts(
      trending({ a: 5 }, {}),
      trending({ a: 50, b: 70 }, {}),
    );
    expect(counts.of("a")).toEqual([{ kind: "add", count: 5, week: false }]);
    expect(counts.of("b")).toEqual([{ kind: "add", count: 70, week: true }]);
    expect(counts.of("c")).toEqual([]);
  });

  it("never nets adds against drops", () => {
    const counts = sleeperCounts(trending({ a: 5 }, { a: 3 }), undefined);
    expect(counts.of("a")).toEqual([
      { kind: "add", count: 5, week: false },
      { kind: "drop", count: 3, week: false },
    ]);
  });

  it("says when counts are stale, each message once", () => {
    const old = trending({}, {});
    old.adds.isStale = true;
    old.drops.isStale = true;
    expect(sleeperCounts(old, old).stale).toEqual(["Showing stale data."]);
    expect(sleeperCounts(trending({}, {}), undefined).stale).toEqual([]);
  });

  it("says when a read is unavailable", () => {
    expect(sleeperCounts(trending({}, {}, true), undefined).failed).toBe(true);
    expect(sleeperCounts(trending({}, {}), undefined).failed).toBe(false);
  });
});
