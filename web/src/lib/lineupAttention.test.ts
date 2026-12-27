import { describe, expect, it } from "vitest";
import type { RosterPlayer } from "@/types/dtos";
import { beingDropped, lineupAttention } from "./lineupAttention";

const player = (
  name: string,
  extra: Partial<RosterPlayer> = {},
): RosterPlayer => ({
  playerId: name,
  fullName: name,
  position: "WR",
  nflTeam: "SF",
  slot: "starter",
  injuryStatus: { state: "known", value: null },
  byeThisWeek: { state: "known", value: false },
  ...extra,
});
const hurt = (name: string, value: string, extra = {}) =>
  player(name, { injuryStatus: { state: "known", value }, ...extra });
const onBye = { byeThisWeek: { state: "known" as const, value: true } };
const noInjuryRead = {
  injuryStatus: { state: "unknown" as const, reason: "readFailed" as const },
};
const noByeRead = {
  byeThisWeek: { state: "unknown" as const, reason: "readFailed" as const },
};
const bench = { slot: "bench" as const };

const summary = (players: RosterPlayer[]) => {
  const { verdict, starters } = lineupAttention(players);
  return [verdict, ...starters.map((s) => `${s.player.fullName} ${s.problem}`)];
};

describe("lineupAttention", () => {
  it("is clear only when every starter was read and is fine", () => {
    expect(summary([player("Al"), hurt("Bo", "O", bench)])).toEqual(["clear"]);
  });

  it("lists starters worst first", () => {
    expect(
      summary([
        player("Unread", noInjuryRead),
        hurt("Quest", "Q"),
        hurt("Doubt", "D"),
        player("Rest", onBye),
        hurt("Hurt", "O"),
      ]),
    ).toEqual([
      "fix",
      "Hurt cantPlay",
      "Rest bye",
      "Doubt doubtful",
      "Quest questionable",
      "Unread unchecked",
    ]);
  });

  it("asks to fix a bye, and only to check a doubt", () => {
    expect(summary([player("Rest", onBye)])[0]).toBe("fix");
    expect(summary([hurt("Doubt", "D")])[0]).toBe("check");
  });

  it.each([noInjuryRead, noByeRead])(
    "never calls a lineup clear when a starter wasn't read",
    (failed) => {
      expect(summary([player("Al", failed)])).toEqual([
        "check",
        "Al unchecked",
      ]);
    },
  );

  it("keeps what couldn't be read beside a worse problem", () => {
    const [flagged] = lineupAttention([
      player("Al", { ...onBye, ...noInjuryRead }),
    ]).starters;
    expect(flagged).toMatchObject({
      problem: "bye",
      notRead: { injury: "readFailed" },
    });
  });

  it("never calls a lineup clear when a player's spot is unknown", () => {
    const { verdict, unplaced } = lineupAttention([
      player("Al", { slot: "unknown" }),
    ]);
    expect(verdict).toBe("check");
    expect(unplaced).toHaveLength(1);
  });

  it("offers bench players at the position who are known to be fine", () => {
    const [flagged] = lineupAttention([
      hurt("Hurt", "O"),
      player("Fine", bench),
      hurt("Sore", "Q", bench),
      player("Resting", { ...bench, ...onBye }),
      player("Mystery", { ...bench, ...noInjuryRead }),
      player("Unscheduled", { ...bench, ...noByeRead }),
      player("Runner", { ...bench, position: "RB" }),
      player("Stashed", { slot: "reserve" }),
    ]).starters;
    expect(flagged?.cover.healthy.map((p) => p.fullName)).toEqual(["Fine"]);
    expect(flagged?.cover.unchecked.map((p) => p.fullName)).toEqual([
      "Mystery",
      "Unscheduled",
    ]);
  });
});

describe("beingDropped", () => {
  it("takes any slot but IR spots, 24h counts biggest first, then 7d ones", () => {
    const counts: Record<string, [number, boolean]> = {
      Small: [10, false],
      Big: [80, false],
      Weekly: [900, true],
      Stashed: [999, false],
    };
    const dropped = beingDropped(
      [
        player("Small"),
        player("Weekly", bench),
        player("Big", { slot: "unknown" }),
        player("Stashed", { slot: "reserve" }),
        player("Kept"),
      ],
      (id) => {
        const found = counts[id];
        return found
          ? [{ kind: "drop", count: found[0], week: found[1] }]
          : [{ kind: "add", count: 5, week: false }];
      },
    );
    expect(dropped.map((d) => d.player.fullName)).toEqual([
      "Big",
      "Small",
      "Weekly",
    ]);
  });
});
