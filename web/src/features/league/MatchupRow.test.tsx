import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import type { Player } from "@/types/dtos";
import { MatchupRow } from "./MatchupRow";

const player = (numbers: {
  pointsAllowed: number | null;
  averagePointsAllowed: number | null;
}): Player => ({
  playerId: "p1",
  fullName: "Pat Kicker",
  nflTeam: "SF",
  position: "K",
  opponentDefense: {
    state: "known",
    value: { opponent: "DAL", rank: 28, ...numbers },
  },
});

const openRow = (theirs: Player) =>
  render(
    <ul>
      <MatchupRow
        pair={{ position: "K", mine: null, theirs }}
        open
        detailsId="d"
        onChoose={() => {}}
      />
    </ul>,
  ).container.querySelector("#d")?.textContent;

describe("MatchupRow details", () => {
  it("name who the points were scored by", () => {
    expect(
      openRow(player({ pointsAllowed: 8, averagePointsAllowed: 7.25 })),
    ).toContain("DAL allows 8.0 points a game to kickers: 28th of 32.");
    expect(screen.getByRole("button")).toHaveAccessibleName(/P\. Kicker/);
  });

  it("keep the rank and drop only what a missing number needs", () => {
    const text = openRow(
      player({ pointsAllowed: null, averagePointsAllowed: null }),
    );
    expect(text).toContain("DAL against kickers: 28th of 32.");
    expect(text).toContain("32nd allows the most");
    expect(text).not.toMatch(/average|points a game|0\.0/);
  });
});
