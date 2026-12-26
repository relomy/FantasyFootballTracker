// Market's Waiver ranks view: the FAAB range an Expert panel gives beside the Waiver rank.
import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "./TrendingPlayersPage";
import { makeData, makeSection } from "@/test/marketFixtures";
import type * as apiClient from "@/lib/apiClient";
import type { ExpertPanel, WaiverRankEntry, WaiverRanks } from "@/types/dtos";

const getWaiverRanks = vi.fn<typeof apiClient.getWaiverRanks>();
vi.mock("@/lib/apiClient", () => ({
  getWaiverRanks: (...a: Parameters<typeof apiClient.getWaiverRanks>) =>
    getWaiverRanks(...a),
  getLeagues: () =>
    Promise.resolve([
      { provider: "sleeper", leagueId: "L1", name: "Alpha", season: 2026 },
    ]),
  getTrendingPlayers: () =>
    Promise.resolve(makeData(makeSection("add", []), makeSection("drop", []))),
  getRosters: () => new Promise(() => {}),
}));

const entry = (
  rank: number,
  fullName: string,
  faabRange?: WaiverRankEntry["faabRange"],
): WaiverRankEntry => ({
  player: { playerId: fullName, fullName, position: "RB", nflTeam: "SF" },
  waiverRank: `RB${rank}`,
  faabRange,
  leagues: [
    {
      provider: "sleeper",
      leagueId: "L1",
      leagueName: "L1",
      leagueAvailability: { state: "freeAgent" },
    },
  ],
  ownershipHeadline: "unowned",
});

const answer = (
  panel: ExpertPanel,
  entries: WaiverRankEntry[],
): WaiverRanks => ({
  panel,
  state: "ready",
  week: 13,
  lastUpdatedUtc: "2026-12-05T20:00:00Z",
  isStale: false,
  positions: [
    {
      position: "RB",
      state: "ready",
      isStale: false,
      totalRanked: entries.length,
      entries,
    },
  ],
});

const FPROS = answer("fantasyPros", [entry(1, "Pia Pros")]);
const FFBS = answer("fantasyFootballers", [
  entry(1, "Ann Range", { low: 0, high: 10 }),
  entry(2, "Bo Zero", { low: 0, high: 0 }),
  entry(3, "Cy None"),
]);

const rowOf = (name: string) =>
  screen.getByText(name).closest("li") as HTMLElement;

beforeEach(() => {
  window.scrollTo = vi.fn();
  getWaiverRanks
    .mockReset()
    .mockImplementation((panel: ExpertPanel) =>
      Promise.resolve(panel === "fantasyPros" ? FPROS : FFBS),
    );
});

async function openFfbs() {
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
  await screen.findByText("Pia Pros");
  await userEvent.click(
    within(screen.getByRole("group", { name: "Expert panel" })).getByRole(
      "button",
      { name: "FFBs" },
    ),
  );
  await screen.findByText("Ann Range");
}

describe("Waiver ranks FAAB range", () => {
  it("reads 'FAAB 0–10' under RB1, 'FAAB 0' under RB2 for 0–0 and just the rank for none, as bare numbers", async () => {
    await openFfbs();

    expect(rowOf("Ann Range")).toHaveTextContent(/^RB1FAAB 0–10Ann Range/);
    expect(rowOf("Bo Zero")).toHaveTextContent(/^RB2FAAB 0Bo Zero/);
    expect(rowOf("Bo Zero")).not.toHaveTextContent("0–0");
    expect(rowOf("Cy None")).not.toHaveTextContent("FAAB");
    expect(rowOf("Cy None")).toHaveTextContent(/^RB3Cy None/);
    expect(screen.queryByText(/[$%]/)).not.toBeInTheDocument();
  });

  it("shows no FAAB on FPros rows", async () => {
    await openFfbs();
    await userEvent.click(
      within(screen.getByRole("group", { name: "Expert panel" })).getByRole(
        "button",
        { name: "FPros" },
      ),
    );

    expect(await screen.findByText("Pia Pros")).toBeInTheDocument();
    expect(rowOf("Pia Pros")).not.toHaveTextContent("FAAB");
  });
});
