// Market's Waiver ranks view in every state other than a fresh "ready".
import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "./TrendingPlayersPage";
import { makeData, makeSection } from "@/test/marketFixtures";
import type * as apiClient from "@/lib/apiClient";
import type { WaiverRankEntry, WaiverRanking, WaiverRanks } from "@/types/dtos";

const getWaiverRanks = vi.fn<typeof apiClient.getWaiverRanks>();
const getLeagues = vi.fn<typeof apiClient.getLeagues>();
vi.mock("@/lib/apiClient", () => ({
  getWaiverRanks: (...a: Parameters<typeof apiClient.getWaiverRanks>) =>
    getWaiverRanks(...a),
  getLeagues: (...a: Parameters<typeof apiClient.getLeagues>) =>
    getLeagues(...a),
  getTrendingPlayers: () =>
    Promise.resolve(makeData(makeSection("add", []), makeSection("drop", []))),
  getRosters: () => new Promise(() => {}),
}));

const entry: WaiverRankEntry = {
  unmatched: { fullName: "Ada Invented", position: "RB", nflTeam: "SF" },
  waiverRank: "RB1",
  playerPageUrl: "https://www.fantasypros.com/nfl/players/invented-1.php",
  leagues: [],
  ownershipHeadline: "unknown",
};

const ranking = (position: string, isStale: boolean): WaiverRanking => ({
  position,
  state: "ready",
  isStale,
  totalRanked: 1,
  entries: [entry],
});

const ready = (
  isStale: boolean,
  positions = [ranking("RB", isStale)],
): WaiverRanks => ({
  panel: "fantasyPros",
  state: "ready",
  week: 13,
  lastUpdatedUtc: "2026-12-05T20:00:00Z",
  isStale,
  positions,
});

async function openWaiverRanks(ranks: WaiverRanks) {
  getWaiverRanks.mockResolvedValue(ranks);
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <TrendingPlayersPage />
      </MemoryRouter>
    </QueryClientProvider>,
  );
  await userEvent.click(screen.getByRole("button", { name: "Waiver ranks" }));
}

const subtitle = (subject: string) =>
  screen.getByText(
    `${subject} ranks from FantasyPros, seen through your leagues.`,
  );

const region = (name: string) => screen.getByRole("region", { name });

beforeEach(() => {
  localStorage.clear();
  getWaiverRanks.mockReset();
  getLeagues.mockReset().mockResolvedValue([]);
});

describe("Market Waiver ranks states", () => {
  it.each<[string, WaiverRanks, string, string]>([
    [
      "not configured",
      { panel: "fantasyPros", state: "notConfigured" },
      "Waiver ranks are not configured. Set FantasyPros:ApiKey to turn them on.",
      "Waiver",
    ],
    [
      "not published",
      { panel: "fantasyPros", state: "notPublished", week: 14 },
      "Week 14 rankings aren't out yet",
      "Week 14 waiver",
    ],
    [
      "offseason",
      { panel: "fantasyPros", state: "offseason" },
      "No waiver ranks until the season starts",
      "Waiver",
    ],
    [
      "unavailable",
      { panel: "fantasyPros", state: "unavailable" },
      "Waiver ranks unavailable right now",
      "Waiver",
    ],
  ])("says why there are no ranks when %s", async (_, ranks, said, subject) => {
    // The message needs no configured league, so a failed league read leaves it.
    getLeagues.mockRejectedValue(new Error("502"));
    await openWaiverRanks(ranks);

    expect(await screen.findByText(said)).toBeInTheDocument();
    expect(subtitle(subject)).toBeInTheDocument();
    expect(screen.queryByRole("region")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("names the stale positions with the oldest update time shown", async () => {
    await openWaiverRanks(
      ready(true, [
        ranking("RB", true),
        ranking("WR", false),
        ranking("TE", true),
      ]),
    );

    expect(
      await screen.findByText(
        /^The latest refresh failed for RB, TE\. The oldest waiver ranks shown were last updated .*Dec 5/,
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "WR" })).toBeInTheDocument();
  });

  it("gives each position its own message, keeping the others' ranks", async () => {
    await openWaiverRanks(
      ready(true, [
        { position: "QB", state: "notPublished" },
        { position: "RB", state: "unavailable" },
        ranking("WR", true),
        ranking("TE", false),
      ]),
    );

    expect(
      await screen.findByText("Week 13 QB rankings aren't out yet"),
    ).toBeInTheDocument();
    expect(region("RB")).toHaveTextContent(
      "RB waiver ranks unavailable right now",
    );
    expect(region("WR")).toHaveTextContent(
      "Stale: the latest WR refresh failed.",
    );
    expect(region("WR")).toHaveTextContent("Ada Invented");
    expect(region("TE")).toHaveTextContent("Ada Invented");
    expect(region("TE")).not.toHaveTextContent("Stale");
  });

  it("shows no stale marker on fresh ranks", async () => {
    await openWaiverRanks(ready(false));

    expect(
      await screen.findByRole("region", { name: "RB" }),
    ).toBeInTheDocument();
    expect(screen.queryByText(/refresh failed|Stale/)).not.toBeInTheDocument();
  });
});
