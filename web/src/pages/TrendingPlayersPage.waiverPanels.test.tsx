// Market's Waiver ranks view per Expert panel: the "FPros | FFBs" switcher and what each panel shows.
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
      {
        provider: "sleeper",
        leagueId: "L1",
        name: "Alpha League",
        season: 2026,
      },
    ]),
  getTrendingPlayers: () =>
    Promise.resolve(makeData(makeSection("add", []), makeSection("drop", []))),
  getRosters: () => new Promise(() => {}),
}));

const entry = (
  waiverRank: string,
  fullName: string,
  extra: Partial<
    Pick<WaiverRankEntry, "playerPageUrl" | "expertNote" | "ownershipHeadline">
  > = {},
): WaiverRankEntry => ({
  player: { playerId: fullName, fullName, position: "RB", nflTeam: "SF" },
  waiverRank,
  leagues: [
    {
      provider: "sleeper",
      leagueId: "L1",
      leagueName: "L1",
      leagueAvailability: { state: "freeAgent" },
    },
  ],
  ownershipHeadline: "unowned",
  ...extra,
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

const FPROS = answer("fantasyPros", [
  entry("RB1", "Pia Pros", {
    playerPageUrl: "https://www.fantasypros.com/nfl/players/invented-1.php",
    expertNote: "An invented FantasyPros note.",
  }),
  entry("RB2", "Rolf Rostered", { ownershipHeadline: "owned" }),
]);
const FFBS = answer("fantasyFootballers", [
  entry("RB1", "Fay Footballer"),
  {
    unmatched: { fullName: "Nix Atall", position: "RB", nflTeam: "SF" },
    waiverRank: "RB2",
    leagues: [
      {
        provider: "sleeper",
        leagueId: "L1",
        leagueName: "L1",
        leagueAvailability: { state: "unknown", reason: "unmatchedPlayer" },
      },
    ],
    ownershipHeadline: "unknown",
  },
]);

async function openWaiverRanks() {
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

const panelsAsked = () => getWaiverRanks.mock.calls.map(([panel]) => panel);
const switcher = () => screen.getByRole("group", { name: "Expert panel" });
const choose = (name: string) =>
  userEvent.click(within(switcher()).getByRole("button", { name }));

beforeEach(() => {
  window.scrollTo = vi.fn();
  getWaiverRanks
    .mockReset()
    .mockImplementation((panel: ExpertPanel) =>
      Promise.resolve(panel === "fantasyPros" ? FPROS : FFBS),
    );
});

describe("Market Waiver ranks Expert panels", () => {
  it("opens on FPros, names it in full, and has not asked for FFBs", async () => {
    await openWaiverRanks();

    expect(
      await screen.findByText(
        "Week 13 waiver ranks from FantasyPros, seen through your leagues.",
      ),
    ).toBeInTheDocument();
    expect(
      within(switcher())
        .getAllByRole("button")
        .map((b) => [b.textContent, b.getAttribute("aria-pressed")]),
    ).toEqual([
      ["FPros", "true"],
      ["FFBs", "false"],
    ]);
    expect(panelsAsked()).toEqual(["fantasyPros"]);
  });

  it("shows the FFBs list on its own when FFBs is chosen, named in full", async () => {
    await openWaiverRanks();
    await screen.findByText("Pia Pros");

    await choose("FFBs");

    expect(
      await screen.findByText(
        "Week 13 waiver ranks from The Fantasy Footballers, seen through your leagues.",
      ),
    ).toBeInTheDocument();
    expect(await screen.findByText("Fay Footballer")).toBeInTheDocument();
    expect(screen.queryByText("Pia Pros")).not.toBeInTheDocument();
    expect(panelsAsked()).toEqual(["fantasyPros", "fantasyFootballers"]);
    expect(
      within(switcher()).getByRole("button", { name: "FFBs" }),
    ).toHaveAttribute("aria-pressed", "true");
  });

  it("shows no player link and no note control where the entry has none, and keeps not matched", async () => {
    await openWaiverRanks();
    await screen.findByText("Pia Pros");
    // FPros rows still link to FantasyPros, with their note.
    expect(screen.getByRole("link", { name: /FantasyPros/ })).toHaveAttribute(
      "href",
      "https://www.fantasypros.com/nfl/players/invented-1.php",
    );
    expect(screen.getByRole("button", { name: "Expert note" })).toBeVisible();

    await choose("FFBs");
    await screen.findByText("Fay Footballer");

    expect(screen.queryByRole("link")).not.toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Expert note" }),
    ).not.toBeInTheDocument();
    expect(screen.getByText("Nix Atall").closest("li")).toHaveTextContent(
      /RB2.*Nix Atall.*not matched/,
    );
  });

  it("resets scroll and the open rostered section on switching, and does not remember the panel", async () => {
    await openWaiverRanks();
    await userEvent.click(
      await screen.findByRole("button", {
        name: "Rostered in every league (1)",
      }),
    );
    expect(screen.getByText("Rolf Rostered")).toBeInTheDocument();

    await choose("FFBs");
    await screen.findByText("Fay Footballer");
    expect(window.scrollTo).toHaveBeenCalledWith(0, 0);
    await choose("FPros");

    expect(
      await screen.findByRole("button", {
        name: "Rostered in every league (1)",
      }),
    ).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByText("Rolf Rostered")).not.toBeInTheDocument();

    // Leave and come back: FPros again.
    await choose("FFBs");
    await userEvent.click(screen.getByRole("button", { name: "Rising" }));
    await userEvent.click(screen.getByRole("button", { name: "Waiver ranks" }));
    expect(
      within(switcher()).getByRole("button", { name: "FPros" }),
    ).toHaveAttribute("aria-pressed", "true");
  });

  it("keeps the FPros list when FFBs cannot be read, and the reverse", async () => {
    getWaiverRanks.mockImplementation((panel: ExpertPanel) =>
      panel === "fantasyPros"
        ? Promise.resolve(FPROS)
        : Promise.resolve({ panel, state: "unavailable" }),
    );
    await openWaiverRanks();
    await screen.findByText("Pia Pros");

    await choose("FFBs");
    expect(
      await screen.findByText("Waiver ranks unavailable right now"),
    ).toBeInTheDocument();

    await choose("FPros");
    expect(await screen.findByText("Pia Pros")).toBeInTheDocument();
  });
});
