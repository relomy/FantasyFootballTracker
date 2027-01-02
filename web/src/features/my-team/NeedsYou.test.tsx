import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes } from "react-router-dom";
import * as api from "@/lib/apiClient";
import LeaguePage from "@/pages/LeaguePage";
import { renderWithProviders } from "@/test/renderWithProviders";
import { entry, ranking, ready } from "@/test/waiverRanksPage";
import type {
  RosterPlayer,
  TrendingPlayers,
  TrendingSection,
} from "@/types/dtos";

vi.mock("@/lib/apiClient");

const player = (
  id: string,
  name: string,
  extra: Partial<RosterPlayer> = {},
): RosterPlayer => ({
  playerId: id,
  fullName: name,
  position: "WR",
  nflTeam: "SF",
  slot: "starter",
  injuryStatus: { state: "known", value: null },
  byeThisWeek: { state: "known", value: false },
  ...extra,
});

const section = (
  activityType: "add" | "drop",
  items: [string, number][],
): TrendingSection => ({
  activityType,
  lookbackHours: 24,
  limit: 100,
  items: items.map(([id, activityCount]) => ({
    player: { ...player(id, id), injuryStatus: null, age: 24 },
    activityCount,
    ownership: null,
  })),
  fetchedAtUtc: null,
  isStale: false,
  isUnavailable: false,
  isPartial: false,
  omittedCount: 0,
  message: null,
});

const trending = (drops: [string, number][]): TrendingPlayers => ({
  query: { lookbackHours: 24, limit: 100 },
  adds: section("add", []),
  drops: section("drop", drops),
});

function show(players: RosterPlayer[], drops: [string, number][] = []) {
  vi.mocked(api.getRosters).mockResolvedValue({
    leagueId: "L1",
    teams: [
      {
        team: { teamId: "t1", name: "Mine", owner: "me", ownedByMe: true },
        players,
      },
    ],
  });
  vi.mocked(api.getTrendingPlayers).mockResolvedValue(trending(drops));
  return renderWithProviders(
    <Routes>
      <Route path="league/:provider/:leagueId" element={<LeaguePage />} />
    </Routes>,
    "/league/sleeper/L1",
  );
}

const region = (name: string) => screen.findByRole("region", { name });

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  vi.mocked(api.getLeagues).mockResolvedValue([]);
  vi.mocked(api.getLeague).mockResolvedValue({
    leagueId: "L1",
    name: "Alpha League",
    season: 2025,
    platform: "sleeper",
    sport: "nfl",
  });
  vi.mocked(api.getActivity).mockResolvedValue([]);
  vi.mocked(api.getWaiverRanks).mockImplementation(async (panel) =>
    ready([
      ranking("WR", [entry(panel === "fantasyPros" ? "WR9" : "WR7", "d1")]),
    ]),
  );
});

describe("what needs you", () => {
  it("asks you to fix the lineup, with a card that says why and who can cover", async () => {
    show([
      player("h", "Hank Hurt", {
        injuryStatus: { state: "known", value: "O" },
      }),
      player("r", "Ray Rest", { byeThisWeek: { state: "known", value: true } }),
      player("b", "Ben Spare", { slot: "bench" }),
    ]);
    const cards = within(await region("Fix your lineup")).getAllByRole("link");
    expect(cards[0]).toHaveTextContent("Hank HurtOut");
    expect(cards[0]).toHaveTextContent("Healthy on your bench: Spare");
    expect(cards[0]).toHaveAttribute("href", "/player?playerId=h");
    expect(cards[1]).toHaveTextContent("Ray RestOn bye");
    expect(
      screen.getByRole("link", { name: "Open in Sleeper" }),
    ).toHaveAttribute("href", "https://sleeper.com/leagues/L1/team");
  });

  it("never says there are no injuries when one couldn't be read", async () => {
    show([
      player("u", "Una Known", {
        injuryStatus: { state: "unknown", reason: "readFailed" },
      }),
    ]);
    const lineup = await region("Check your lineup");
    expect(lineup).toHaveTextContent("Couldn't check");
    expect(lineup).toHaveTextContent("Injury catalog couldn't be read");
    expect(lineup).toHaveTextContent("No healthy WR on your bench");
  });

  it("says so in one line when every starter is fine", async () => {
    show([player("a", "Al Fine")]);
    const lineup = await region("No injuries in your lineup");
    expect(within(lineup).queryByRole("list")).toBeNull();
  });

  it("shows three dropped players with age and each panel's rank, the rest on request", async () => {
    const ids = ["d1", "d2", "d3", "d4"];
    show(
      ids.map((id) => player(id, `Player ${id}`, { slot: "bench" })),
      ids.map((id, i) => [id, 9_000 - i * 1_000]),
    );
    const drops = await region("Others are dropping");
    const cards = () => within(drops).getAllByRole("link");
    expect(cards()).toHaveLength(3);
    expect(cards()[0]).toHaveTextContent("age 24");
    expect(cards()[0]).toHaveTextContent("−9k");
    await vi.waitFor(() =>
      expect(cards()[0]).toHaveTextContent(
        "Still ranked: FantasyPros WR9, Footballers WR7",
      ),
    );
    expect(cards()[1]).not.toHaveTextContent("Still ranked");
    await userEvent.click(
      within(drops).getByRole("button", { name: "Show all 4" }),
    );
    expect(cards()).toHaveLength(4);
  });

  it("marks a dropped player's rank when it is stale", async () => {
    vi.mocked(api.getWaiverRanks).mockImplementation(async (panel) =>
      ready([
        ranking("WR", [entry("WR9", "d1")], {
          isStale: panel === "fantasyPros",
        }),
      ]),
    );
    show([player("d1", "Player d1", { slot: "bench" })], [["d1", 100]]);
    const card = within(await region("Others are dropping")).getByRole("link");
    await vi.waitFor(() =>
      expect(card).toHaveTextContent(
        "Still ranked: FantasyPros WR9 (may be out of date), Footballers WR9",
      ),
    );
  });

  it("shows a panel it couldn't check, without calling the player still ranked", async () => {
    show([player("d1", "Player d1", { slot: "bench" })], [["d1", 100]]);
    vi.mocked(api.getWaiverRanks).mockRejectedValue(new Error("down"));
    const card = within(await region("Others are dropping")).getByRole("link");
    await vi.waitFor(
      () =>
        expect(card).toHaveTextContent(
          "Couldn't check FantasyPros or Footballers",
        ),
      { timeout: 3000 },
    );
    expect(card).not.toHaveTextContent("Still ranked");
  });

  it("says when the drop counts couldn't be read", async () => {
    show([player("a", "Al Fine")]);
    vi.mocked(api.getTrendingPlayers).mockRejectedValue(new Error("down"));
    expect(await region("Others are dropping")).toHaveTextContent(
      "Couldn't check everything others are dropping",
    );
  });

  it("hides the section when nobody is being dropped", async () => {
    show([player("a", "Al Fine")]);
    await region("No injuries in your lineup");
    expect(
      screen.queryByRole("region", { name: "Others are dropping" }),
    ).toBeNull();
  });
});
