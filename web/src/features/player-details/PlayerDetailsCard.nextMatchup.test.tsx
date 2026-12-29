import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen } from "@testing-library/react";
import * as api from "@/lib/apiClient";
import { renderWithProviders } from "@/test/renderWithProviders";
import type { NextMatchup, NextMatchupAnswer } from "@/types/dtos";
import { PlayerDetailsCard } from "./PlayerDetailsCard";

vi.mock("@/lib/apiClient");
const getNextMatchup = vi.mocked(api.getNextMatchup);

const game = (over: Partial<NextMatchup> = {}): NextMatchup => ({
  week: 16,
  weeksAway: 0,
  afterBye: false,
  defense: {
    opponent: "DAL",
    rank: 28,
    pointsAllowed: 27.4,
    averagePointsAllowed: 22.9,
  },
  ...over,
});

const answers = (nextMatchup: NextMatchupAnswer["nextMatchup"]) =>
  getNextMatchup.mockResolvedValue({ nextMatchup });
const found = (matchup: NextMatchup | null) =>
  answers({ state: "known", value: matchup });

const card = (playerId: string | undefined = "p1") =>
  renderWithProviders(
    <PlayerDetailsCard
      player={{ playerId, fullName: "Pat Back", position: "RB", nflTeam: "SF" }}
      leagues={[]}
      faab="5–8%"
    />,
  ).container;

const row = async (label: string) =>
  (await screen.findByText(label, { selector: "dt" })).nextElementSibling;

describe("PlayerDetailsCard next matchup", () => {
  beforeEach(() => vi.resetAllMocks());

  it("says this week's opponent, its ease and what it allows", async () => {
    found(game());
    card();
    const cell = await row("This week");
    expect(cell?.firstElementChild?.textContent).toBe("vs DAL · Easy");
    expect(cell?.lastElementChild?.textContent).toBe(
      "Allows 27.4 points a game to RBs: 28th of 32. The average defense allows 22.9. 32nd allows the most. From ESPN.",
    );
    expect(getNextMatchup).toHaveBeenCalledWith("p1", expect.anything());
  });

  it.each([
    [{ weeksAway: 1 }, "Next week", "From ESPN."],
    [
      { week: 9, weeksAway: 2, afterBye: true },
      "Week 9",
      "On a bye next week.",
    ],
    [
      { week: 9, weeksAway: 1, afterBye: true },
      "Week 9",
      "On a bye this week.",
    ],
  ])("labels %o as %s", async (over, label, ending) => {
    found(game(over));
    card();
    const text = (await row(label))?.textContent;
    expect(text?.endsWith(ending)).toBe(true);
    if (!ending.startsWith("On")) expect(text).not.toContain("bye");
  });

  it("drops only a missing number's own words", async () => {
    found(
      game({
        defense: {
          opponent: "DAL",
          rank: 5,
          pointsAllowed: null,
          averagePointsAllowed: null,
        },
      }),
    );
    card();
    expect((await row("This week"))?.textContent).toBe(
      "vs DAL · ToughAgainst RBs: 5th of 32. 32nd allows the most. From ESPN.",
    );
  });

  it.each([
    [
      "an unknown answer",
      () => answers({ state: "unknown", reason: "teamUnmatched" }),
    ],
    [
      "a failed request",
      () => getNextMatchup.mockRejectedValue(new Error("down")),
    ],
  ])("says it couldn't check after %s", async (_, arrange) => {
    arrange();
    card();
    expect(
      await screen.findByText("Couldn't check the matchup"),
    ).toBeInTheDocument();
  });

  it.each([
    ["no game to show", () => found(null)],
    ["not offered", () => answers(null)],
  ])("has no row with %s", async (_, arrange) => {
    arrange();
    const container = card();
    await vi.waitFor(() => expect(getNextMatchup).toHaveBeenCalled());
    await Promise.resolve();
    expect(container.querySelectorAll("dt")).toHaveLength(1);
  });

  it("asks nothing for an Unmatched player", () => {
    const container = card("");
    expect(getNextMatchup).not.toHaveBeenCalled();
    expect(container.querySelectorAll("dt")).toHaveLength(1);
  });

  it("shows the rest of the card while the read is out", () => {
    getNextMatchup.mockReturnValue(new Promise(() => {}));
    card();
    expect(screen.getByText("5–8%")).toBeInTheDocument();
    expect(screen.queryByText(/This week|matchup/)).not.toBeInTheDocument();
  });
});
