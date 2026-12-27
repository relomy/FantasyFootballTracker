import { describe, expect, it } from "vitest";
import { pairStarters } from "./weekPairing";
import type { Player, RosterPlayer } from "@/types/dtos";

const player = (
  playerId: string,
  position: string,
  slot: RosterPlayer["slot"] = "starter",
): RosterPlayer => ({
  playerId,
  position,
  slot,
  fullName: playerId,
  nflTeam: "SF",
});

const opponent = (playerId: string, position: string): Player => ({
  playerId,
  position,
  fullName: playerId,
  nflTeam: "SF",
});

describe("pairStarters", () => {
  it("pairs starters by position in roster order, blank where a side has fewer", () => {
    const rows = pairStarters(
      [
        player("wr2", "WR"),
        player("qb", "QB"),
        player("wr1", "WR"),
        player("benched", "QB", "bench"),
        player("lb", "LB"),
      ],
      [opponent("z", "WR"), opponent("te", "TE"), opponent("q", "QB")],
    );
    expect(
      rows.map((r) => [
        r.position,
        r.mine?.playerId ?? null,
        r.theirs?.playerId ?? null,
      ]),
    ).toEqual([
      ["QB", "qb", "q"],
      ["WR", "wr2", "z"],
      ["WR", "wr1", null],
      ["TE", null, "te"],
      ["LB", "lb", null],
    ]);
  });
});
