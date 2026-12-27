import { describe, expect, it } from "vitest";
import {
  makeData,
  makePlayer,
  makeSection,
  makeTrendingPlayer,
} from "@/test/marketFixtures";
import type { RosterPlayer, TrendingSection } from "@/types/dtos";
import { dropHint } from "./dropHint";

const player = (
  playerId: string,
  o: Partial<RosterPlayer> = {},
): RosterPlayer => ({
  ...makePlayer({ playerId, fullName: playerId }),
  injuryStatus: { state: "known", value: null },
  slot: "bench",
  ...o,
});

const drops = (
  counts: Record<string, number>,
  o: Partial<TrendingSection> = {},
) =>
  makeData(
    makeSection("add", []),
    makeSection(
      "drop",
      Object.entries(counts).map(([playerId, activityCount]) =>
        makeTrendingPlayer({
          player: makePlayer({ playerId }),
          activityCount,
        }),
      ),
      o,
    ),
  );

const none = drops({});

describe("dropHint", () => {
  it("names the most dropped bench player, by 24h count", () => {
    const team = [player("a"), player("b"), player("c")];
    expect(
      dropHint(team, drops({ a: 10, b: 30 }), drops({ c: 900 })),
    ).toMatchObject({
      state: "candidate",
      player: { playerId: "b" },
      count: 30,
      week: false,
    });
  });

  it("falls back to the 7d list", () => {
    expect(dropHint([player("c")], none, drops({ c: 900 }))).toMatchObject({
      count: 900,
      week: true,
    });
  });

  it.each([
    ["a starter", { slot: "starter" as const }],
    ["a player in an IR spot", { slot: "reserve" as const }],
    [
      "a player with an IR status",
      { injuryStatus: { state: "known" as const, value: "IR" } },
    ],
  ])("never names %s", (_, o) => {
    expect(dropHint([player("a", o)], drops({ a: 10 }), none)).toEqual({
      state: "none",
    });
  });

  it.each([
    ["slot", { slot: "unknown" as const }],
    [
      "injury status",
      {
        injuryStatus: {
          state: "unknown" as const,
          reason: "readFailed" as const,
        },
      },
    ],
  ])("can't tell when a dropped player's %s is unknown", (_, o) => {
    expect(dropHint([player("a", o)], drops({ a: 10 }), none)).toEqual({
      state: "unchecked",
    });
  });

  it("can't tell when a drop list failed and nothing else names one", () => {
    const failed = drops({}, { isUnavailable: true });
    expect(dropHint([player("a")], failed, none)).toEqual({
      state: "unchecked",
    });
    expect(dropHint([player("a")], failed, drops({ a: 5 }))).toMatchObject({
      state: "candidate",
    });
  });
});
