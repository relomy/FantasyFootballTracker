import { describe, expect, it } from "vitest";
import { addPlayersLink, teamLink } from "./leagueLinks";

const espn = { provider: "espn", leagueId: "123" };
const sleeper = { provider: "sleeper", leagueId: "456" };

describe("league links", () => {
  it("open a league's add-player page on its provider", () => {
    expect(addPlayersLink(espn)).toBe(
      "https://fantasy.espn.com/football/players/add?leagueId=123",
    );
    expect(addPlayersLink(sleeper)).toBe(
      "https://sleeper.com/leagues/456/players",
    );
  });

  it("open a team's page", () => {
    expect(teamLink(espn, "7")).toBe(
      "https://fantasy.espn.com/football/team?leagueId=123&teamId=7",
    );
    expect(teamLink(sleeper, "7")).toBe("https://sleeper.com/leagues/456/team");
  });
});
