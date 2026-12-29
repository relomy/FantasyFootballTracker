import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import * as api from "@/lib/apiClient";
import {
  championDecided,
  finalSet,
  semifinalsLive,
} from "@/mock/fixtures/playoffs";
import LeaguePage from "@/pages/LeaguePage";
import { renderWithProviders } from "@/test/renderWithProviders";
import type { Playoffs, TeamWithPlayers } from "@/types/dtos";

vi.mock("@/lib/apiClient");

const team = (teamId: string, name: string): TeamWithPlayers => ({
  team: { teamId, name, owner: "o", ownedByMe: teamId === "e1" },
  players: [],
});

const around = () => screen.findByRole("region", { name: "Around the league" });
const tab = async (name: string) =>
  within(await around()).queryByRole("button", { name });

async function open(playoffs: Playoffs = semifinalsLive) {
  vi.mocked(api.getPlayoffs).mockResolvedValue(playoffs);
  show();
  const section = await around();
  await userEvent.click(
    await within(section).findByRole("button", { name: "Playoffs" }),
  );
  await within(section).findByRole("button", { name: "Refresh" });
  return section;
}

const page = (
  <Routes>
    <Route path="league/:provider/:leagueId" element={<LeaguePage />} />
  </Routes>
);
const AT = "/league/espn/L1";

function show() {
  renderWithProviders(page, AT);
}

/** Each game of a round, as read in order. */
const games = (section: HTMLElement, round: string) =>
  within(within(section).getByRole("list", { name: round }))
    .getAllByRole("listitem")
    .map((li) => li.textContent);

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  window.scrollTo = vi.fn();
  vi.mocked(api.getLeagues).mockResolvedValue([]);
  vi.mocked(api.getLeague).mockResolvedValue({
    leagueId: "L1",
    name: "Office Gridiron",
    season: 2026,
    platform: "espn",
    sport: "nfl",
  });
  vi.mocked(api.getRosters).mockResolvedValue({
    leagueId: "L1",
    teams: [team("e1", "Cubicle Kings"), team("e3", "Spreadsheet Squad")],
  });
  vi.mocked(api.getTrendingPlayers).mockRejectedValue(new Error("down"));
  vi.mocked(api.getMatchup).mockResolvedValue({
    week: 16,
    opponent: team("e3", "Spreadsheet Squad").team,
    starters: [],
  });
});

describe("the Playoffs tab", () => {
  it("is not there before the playoffs", async () => {
    vi.mocked(api.getPlayoffs).mockResolvedValue({ bracket: null });
    show();
    await around();
    await vi.waitFor(() => expect(api.getPlayoffs).toHaveBeenCalled());
    expect(await tab("Playoffs")).toBeNull();
  });

  it("reads again when opened and on Refresh", async () => {
    const section = await open();
    expect(api.getPlayoffs).toHaveBeenCalledTimes(2);
    expect(section).toHaveTextContent(/Scores from \d{1,2}:\d{2}/);

    await userEvent.click(
      within(section).getByRole("button", { name: "Refresh" }),
    );

    expect(api.getPlayoffs).toHaveBeenCalledTimes(3);
  });

  it("reads the rounds and games in order, byes and winners in words", async () => {
    const section = await open();

    expect(
      within(section)
        .getAllByRole("heading", { level: 3 })
        .map((h) => h.textContent),
    ).toEqual(["Round 1", "Semifinals", "Final", "Other playoff games"]);
    expect(games(section, "Round 1, week 15, final")).toEqual([
      "Seed 1Spreadsheet SquadBye",
      "Seed 4Reply All Raiders107.34Seed 5 YouCubicle Kings141.02, winner",
      "Seed 3Break Room Ballers118.60Seed 6Printer Jam Legends132.48, winner",
      "Seed 2Standup SkippersBye",
    ]);
    expect(games(section, "Semifinals, week 16, live")).toEqual([
      "Seed 1Spreadsheet Squad78.94Seed 5 YouCubicle Kings96.50",
      "Seed 6Printer Jam Legends104.30Seed 2Standup Skippers88.72",
    ]);
    expect(games(section, "Final, week 17")).toEqual([
      "Winner of 1\u00a0vs\u00a05Winner of 2\u00a0vs\u00a06",
    ]);
  });

  it("lists the placement games with their weeks", async () => {
    const section = await open();

    expect(
      within(section).getByRole("group", {
        name: "Placement game, week 16, live",
      }),
    ).toHaveTextContent("Seed 3Break Room Ballers101.90");
    expect(
      within(section).getByRole("group", { name: "3rd place, week 17" }),
    ).toHaveTextContent("Loser of 1 seed vs 5 seedLoser of 2 seed vs 6 seed");
  });

  it("names the champion only once the final has a winner", async () => {
    const section = await open(championDecided);

    expect(games(section, "Final, week 17, final")).toEqual([
      "Seed 5 YouCubicle Kings151.88, winnerSeed 2Standup Skippers127.40",
    ]);
  });

  it("says who won the championship once the final has a winner", async () => {
    const section = await open(championDecided);

    expect(
      within(section).getByText("Cubicle Kings won the championship."),
    ).toHaveClass("text-yours");
  });

  it("names another team's championship in the heading colour", async () => {
    const decided = structuredClone(championDecided);
    const final = decided.bracket?.rounds.at(-1)?.games[0];
    if (!final) throw new Error("fixture");
    final.winnerTeamId = "e4";
    const section = await open(decided);

    expect(
      within(section).getByText("Standup Skippers won the championship."),
    ).toHaveClass("text-heading");
  });

  it("names no champion while the final has no winner", async () => {
    const section = await open(finalSet);

    expect(section).not.toHaveTextContent("won the championship");
  });

  it.each([
    [semifinalsLive, "See both lineups in your semifinal"],
    [finalSet, "See both lineups in your final"],
  ])("opens This week from your game", async (playoffs, label) => {
    const section = await open(playoffs);

    await userEvent.click(within(section).getByRole("button", { name: label }));

    expect(await tab("This week")).toHaveAttribute("aria-pressed", "true");
    expect(await tab("This week")).toHaveFocus();
  });

  it("has no lineups button once your games are over", async () => {
    const section = await open(championDecided);

    expect(
      within(section).queryByRole("button", { name: /See both lineups/ }),
    ).toBeNull();
  });

  it("leaves seeds out when they are not known, and keeps the You mark", async () => {
    const unseeded = structuredClone(semifinalsLive);
    for (const g of unseeded.bracket?.rounds.flatMap((r) => r.games) ?? [])
      for (const s of g.spots) if (s.kind === "team") s.seed = null;
    const section = await open(unseeded);

    expect(games(section, "Semifinals, week 16, live")[0]).toBe(
      "Spreadsheet Squad78.94 YouCubicle Kings96.50",
    );
    expect(games(section, "Final, week 17")).toEqual([
      "To be decidedTo be decided",
    ]);
  });

  it("shows To be decided for a spot that can't be worked out", async () => {
    const bracket = semifinalsLive.bracket;
    const [first, semis, final] = bracket?.rounds ?? [];
    if (!bracket || !first || !semis || !final) throw new Error("fixture");
    const unknown = structuredClone(final);
    for (const g of unknown.games) {
      g.spots = [{ kind: "open" }, { kind: "open" }];
      g.from = [];
    }
    const section = await open({
      bracket: { rounds: [first, semis, unknown], placementGames: [] },
    });

    expect(games(section, "Final, week 17")).toEqual([
      "To be decidedTo be decided",
    ]);
    expect(section).not.toHaveTextContent("Other playoff games");
  });

  it("scrolls a bracket longer than three rounds inside its own box", async () => {
    const [first, semis, final] = semifinalsLive.bracket?.rounds ?? [];
    if (!first || !semis || !final) throw new Error("fixture");
    const earlier = { ...first, weeks: [14], games: [] };
    const section = await open({
      bracket: {
        rounds: [earlier, first, semis, final],
        placementGames: [],
      },
    });

    expect(
      within(section).getByRole("region", { name: "Playoff bracket" }),
    ).toContainElement(
      within(section).getByRole("list", { name: "Final, week 17" }),
    );
  });

  it("can't be refreshed while it is reading", async () => {
    const section = await open();
    vi.mocked(api.getPlayoffs).mockReturnValue(new Promise<Playoffs>(() => {}));

    await userEvent.click(
      within(section).getByRole("button", { name: "Refresh" }),
    );

    expect(
      await within(section).findByRole("button", { name: "Refreshing…" }),
    ).toBeDisabled();
  });

  it("shows when a later read fails after a not-started answer", async () => {
    vi.mocked(api.getPlayoffs)
      .mockResolvedValueOnce({ bracket: null })
      .mockRejectedValue(new Error("boom"));
    const client = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={[AT]}>{page}</MemoryRouter>
      </QueryClientProvider>,
    );
    await around();
    await vi.waitFor(() => expect(api.getPlayoffs).toHaveBeenCalled());

    await client.refetchQueries({ queryKey: ["playoffs"] });

    expect(await tab("Playoffs")).not.toBeNull();
  });

  it("says it is loading before the first answer", async () => {
    vi.mocked(api.getPlayoffs)
      .mockRejectedValueOnce(new Error("boom"))
      .mockReturnValue(new Promise<Playoffs>(() => {}));
    show();
    const section = await around();
    await userEvent.click(
      await within(section).findByRole("button", { name: "Playoffs" }),
    );

    expect(
      await within(section).findByText("Loading playoffs…"),
    ).toBeInTheDocument();
  });

  it("says a failed read and tries again, never an empty bracket", async () => {
    vi.mocked(api.getPlayoffs).mockRejectedValue(new Error("boom"));
    show();
    const section = await around();
    await userEvent.click(
      await within(section).findByRole("button", { name: "Playoffs" }),
    );
    await within(section).findByText("Couldn't load the playoffs.");
    expect(within(section).queryByRole("list", { name: /week/ })).toBeNull();

    vi.mocked(api.getPlayoffs).mockResolvedValue(semifinalsLive);
    await userEvent.click(
      within(section).getByRole("button", { name: "Try again" }),
    );

    expect(
      await within(section).findByRole("list", { name: "Final, week 17" }),
    ).toBeInTheDocument();
  });

  it("keeps the last scores and says so when a refresh fails", async () => {
    const section = await open();
    vi.mocked(api.getPlayoffs).mockRejectedValue(new Error("boom"));

    await userEvent.click(
      within(section).getByRole("button", { name: "Refresh" }),
    );

    await within(section).findByText("Couldn't refresh the scores.");
    expect(section).toHaveTextContent("Cubicle Kings");
  });
});
