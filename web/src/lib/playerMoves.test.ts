import { describe, expect, it } from "vitest";
import { playerMoves, moveSummary, moveDetail } from "./playerMoves";
import type { ActivityEntry, ActivityMove } from "@/types/dtos";

const mv = (
  kind: "add" | "drop",
  playerId: string,
  teamId: string,
  teamName: string,
  fromTeamId: string | null = null,
): ActivityMove => ({
  kind,
  player: {
    playerId,
    fullName: `P ${playerId}`,
    position: "WR",
    nflTeam: "SF",
  },
  teamId,
  teamName,
  fromTeamId,
});

const entry = (id: string, over: Partial<ActivityEntry>): ActivityEntry => ({
  id,
  at: "2026-11-03T15:00:00Z",
  type: "freeAgentAdd",
  status: "complete",
  moves: [],
  ...over,
});

describe("playerMoves", () => {
  it("keeps only entries that move the player, in feed order", () => {
    const rows = playerMoves(
      [
        entry("first", { moves: [mv("add", "p1", "t1", "One")] }),
        entry("other", { moves: [mv("add", "p2", "t1", "One")] }),
        entry("second", {
          type: "drop",
          moves: [mv("drop", "p1", "t1", "One")],
        }),
      ],
      "p1",
    );
    expect(rows.map((r) => r.entry.id)).toEqual(["first", "second"]);
  });
});

const sum = (e: ActivityEntry) => {
  const move = playerMoves([e], "p1")[0]?.move;
  if (!move) throw new Error("no p1 move");
  return [moveSummary(e, move), moveDetail(e)].filter(Boolean).join(" · ");
};

describe("moveSummary and moveDetail", () => {
  it("reads a free agent add", () => {
    expect(sum(entry("a", { moves: [mv("add", "p1", "t1", "One")] }))).toBe(
      "Added by One",
    );
  });
  it("reads a waiver claim with its bid", () => {
    expect(
      sum(
        entry("a", {
          type: "waiverClaim",
          bidAmount: 12,
          moves: [mv("add", "p1", "t1", "One")],
        }),
      ),
    ).toBe("Added by One · waiver ($12)");
  });
  it("reads a waiver claim with no bid", () => {
    expect(
      sum(
        entry("a", {
          type: "waiverClaim",
          moves: [mv("add", "p1", "t1", "One")],
        }),
      ),
    ).toBe("Added by One · waiver");
  });
  it("reads a drop", () => {
    expect(
      sum(entry("a", { type: "drop", moves: [mv("drop", "p1", "t1", "One")] })),
    ).toBe("Dropped by One");
  });
  it("reads a trade with both team names", () => {
    const e = entry("a", {
      type: "trade",
      moves: [
        mv("add", "p1", "t2", "Two", "t1"),
        mv("add", "p9", "t1", "One", "t2"),
      ],
    });
    expect(sum(e)).toBe("Traded from One to Two");
  });
  it("reads a trade whose giver is unnamed", () => {
    const e = entry("a", {
      type: "trade",
      moves: [mv("add", "p1", "t2", "Two", "t1")],
    });
    expect(sum(e)).toBe("Traded to Two");
  });
  it("reads a commissioner move", () => {
    expect(
      sum(
        entry("a", {
          type: "commissioner",
          moves: [mv("add", "p1", "t1", "One")],
        }),
      ),
    ).toBe("Added by One · commissioner");
  });
});
