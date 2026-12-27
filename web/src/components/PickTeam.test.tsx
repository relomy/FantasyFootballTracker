import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { labelLeagues } from "@/lib/leagueMeta";
import { PickTeam } from "./PickTeam";

describe("PickTeam", () => {
  it("links each league to its own page, even when two share a name", () => {
    const leagues = labelLeagues(
      ["L1", "L2"].map((leagueId) => ({
        provider: "sleeper",
        leagueId,
        name: "Alpha League",
        season: 2026,
      })),
    );
    render(
      <MemoryRouter>
        <PickTeam leagues={leagues} to="to see them." />
      </MemoryRouter>,
    );
    expect(
      screen.getAllByRole("link").map((a) => a.getAttribute("href")),
    ).toEqual(["/league/sleeper/L1", "/league/sleeper/L2"]);
  });
});
