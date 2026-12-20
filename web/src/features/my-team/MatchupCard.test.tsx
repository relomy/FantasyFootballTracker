import { describe, expect, it } from "vitest";
import { render, screen, within } from "@testing-library/react";
import { MatchupCard } from "./MatchupCard";
import type { Matchup, Player } from "@/types/dtos";

const player = (id: string, name: string, position: string): Player => ({
  playerId: id,
  fullName: name,
  position,
  nflTeam: "SF",
});

const paired: Matchup = {
  week: 9,
  opponent: {
    teamId: "t2",
    name: "Fourth and Long",
    owner: "jordan_k",
    ownedByMe: false,
  },
  starters: [
    player("p1", "Theo Vance", "QB"),
    player("p2", "Jalen Brooks", "WR"),
  ],
};

const card = () => screen.getByRole("region", { name: "This week's opponent" });

describe("MatchupCard", () => {
  it("shows the opponent's team name, owner, week and starters", () => {
    render(<MatchupCard matchup={paired} error={null} />);

    expect(within(card()).getByText("Fourth and Long")).toBeInTheDocument();
    expect(within(card()).getByText(/jordan_k/)).toHaveTextContent("Week 9");
    const starters = within(
      within(card()).getByRole("list", { name: "Opponent starters" }),
    ).getAllByRole("listitem");
    expect(starters.map((s) => s.textContent)).toEqual([
      "QBTheo VanceSF",
      "WRJalen BrooksSF",
    ]);
  });

  it("shows a neutral state, not an error, when the provider has no pairing", () => {
    render(
      <MatchupCard
        matchup={{ week: null, opponent: null, starters: [] }}
        error={null}
      />,
    );

    expect(card()).toHaveTextContent("No opponent found for this week yet");
    expect(within(card()).queryByRole("list")).toBeNull();
  });

  it("says the opponent is unavailable when the read failed, never that there is none", () => {
    render(<MatchupCard matchup={undefined} error="Bad gateway" />);

    expect(card()).toHaveTextContent("opponent is unavailable");
    expect(card()).not.toHaveTextContent("No opponent found");
  });

  it("shows a loading line until the matchup arrives", () => {
    render(<MatchupCard matchup={undefined} error={null} />);

    expect(card()).toHaveTextContent("Loading opponent");
  });

  it("says so when the opponent has no starters set", () => {
    render(<MatchupCard matchup={{ ...paired, starters: [] }} error={null} />);

    expect(card()).toHaveTextContent("No starters set for this week.");
  });

  it("lists starters in roster position order", () => {
    const mixed: Matchup = {
      ...paired,
      starters: [
        player("a", "Kai K", "K"),
        player("b", "Wes WR", "WR"),
        player("c", "Dee DEF", "DEF"),
        player("d", "Quinn QB", "QB"),
        player("e", "Rex RB", "RB"),
        player("f", "Ida IDP", "LB"),
        player("g", "Tom TE", "TE"),
        player("h", "Ann WR", "WR"),
      ],
    };
    render(<MatchupCard matchup={mixed} error={null} />);
    const names = within(
      screen.getByRole("list", { name: "Opponent starters" }),
    )
      .getAllByRole("listitem")
      .map((li) => li.textContent);
    expect(
      names.map(
        (t) =>
          t?.match(
            /(Kai K|Wes WR|Dee DEF|Quinn QB|Rex RB|Ida IDP|Tom TE|Ann WR)/,
          )?.[0],
      ),
    ).toEqual([
      "Quinn QB",
      "Rex RB",
      "Ann WR",
      "Wes WR",
      "Tom TE",
      "Kai K",
      "Dee DEF",
      "Ida IDP",
    ]);
  });
});
