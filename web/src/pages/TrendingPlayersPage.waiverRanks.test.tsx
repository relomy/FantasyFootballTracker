import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "./TrendingPlayersPage";
import { makeData, makeSection } from "@/test/marketFixtures";
import type {
  LeagueAvailability,
  WaiverRankEntry,
  ReadyWaiverRanks,
} from "@/types/dtos";

const getWaiverRanks = vi.fn();
const getLeagues = vi.fn();
vi.mock("@/lib/apiClient", () => ({
  getWaiverRanks: (...a: unknown[]) => getWaiverRanks(...a),
  getLeagues: (...a: unknown[]) => getLeagues(...a),
  getTrendingPlayers: () =>
    Promise.resolve(makeData(makeSection("add", []), makeSection("drop", []))),
  getRosters: () => new Promise(() => {}),
}));

const league = (leagueId: string, name: string) => ({
  provider: "sleeper",
  leagueId,
  name,
  season: 2026,
});
const LEAGUES = [
  league("L1", "Alpha League"),
  league("L2", "Beta Bros"),
  league("L3", "Cedar Club"),
];

const verdict = (leagueId: string, leagueAvailability: LeagueAvailability) => ({
  provider: "sleeper",
  leagueId,
  leagueName: leagueId,
  leagueAvailability,
});

const entry = (
  rank: number,
  fullName: string,
  leagues: WaiverRankEntry["leagues"],
): WaiverRankEntry => ({
  player: {
    playerId: `r${rank}`,
    fullName,
    position: "RB",
    nflTeam: "SF",
  },
  waiverRank: `RB${rank}`,
  playerPageUrl: `https://www.fantasypros.com/nfl/players/invented-${rank}.php`,
  leagues,
  ownershipHeadline: "unowned",
});

const ranks = (entries: WaiverRankEntry[]): ReadyWaiverRanks => ({
  state: "ready",
  week: 13,
  lastUpdatedUtc: "2026-12-05T20:00:00Z",
  isStale: false,
  positions: [{ position: "RB", totalRanked: entries.length, entries }],
});

const WEEK = ranks([
  entry(1, "Ada Invented", [
    verdict("L1", { state: "freeAgent" }),
    verdict("L2", {
      state: "onWaivers",
      waiverClearsAt: "2026-12-09T12:00:00Z",
    }),
    verdict("L3", { state: "owned" }),
  ]),
  // L2 is Unknown and L3 sent no verdict.
  entry(3, "Bo Madeup", [
    verdict("L1", { state: "noRosterSlot" }),
    verdict("L2", { state: "unknown", reason: "unavailableLeague" }),
  ]),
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

// The ranked rows, not the league chips listed inside each.
const rows = async () =>
  within(await screen.findByRole("region", { name: "RB" }))
    .getAllByRole("listitem")
    .filter((li) => li.parentElement?.tagName === "OL");

const chips = (name: string) =>
  within(screen.getByRole("list", { name: `${name} by league` }))
    .getAllByRole("listitem")
    .map((chip) => chip.textContent);

beforeEach(() => {
  localStorage.clear();
  getWaiverRanks.mockReset().mockResolvedValue(WEEK);
  getLeagues.mockReset().mockResolvedValue(LEAGUES);
});

const allPositions = (): ReadyWaiverRanks => ({
  ...WEEK,
  positions: ["QB", "RB", "WR", "TE", "DST"].map((position) => ({
    position,
    totalRanked: 1,
    entries: [entry(1, `${position} Invented`, [])],
  })),
});

const ranked = (
  rank: number,
  fullName: string,
  extra: Partial<Pick<WaiverRankEntry, "expertNote" | "ownershipHeadline">>,
) => ({ ...entry(rank, fullName, []), ...extra });

const region = (position: string) =>
  screen.findByRole("region", { name: position });

describe("Market Waiver ranks view", () => {
  it("names the week in the subtitle and drops the trending controls", async () => {
    await openWaiverRanks();

    expect(
      await screen.findByText(
        "Week 13 waiver ranks from FantasyPros experts, seen through your leagues.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByText(/sleeper crowd/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/top 25/i)).not.toBeInTheDocument();
    expect(
      screen.queryByRole("group", { name: "Lookback" }),
    ).not.toBeInTheDocument();
    expect(screen.queryByRole("textbox")).not.toBeInTheDocument();
  });

  it("lists each player's waiver rank, name, team and FantasyPros page", async () => {
    await openWaiverRanks();

    const [first, second] = await rows();
    expect(first).toHaveTextContent(/RB1.*Ada Invented.*SF/);
    expect(second).toHaveTextContent(/RB3.*Bo Madeup/);
    expect(
      within(first ?? document.body).getByRole("link", { name: /FantasyPros/ }),
    ).toHaveAttribute(
      "href",
      "https://www.fantasypros.com/nfl/players/invented-1.php",
    );
  });

  it("shows one chip per configured league with its League availability", async () => {
    await openWaiverRanks();
    await screen.findByRole("region", { name: "RB" });

    const waivers = screen.getByTitle(/^On waivers until /);
    expect(waivers).toHaveTextContent("W · Wed");
    expect(chips("Ada Invented")).toEqual([
      "ALFree agent",
      expect.stringMatching(/^BBW · Wed/),
      "CCRostered",
    ]);
    // Neither an Unknown verdict nor a missing one reads as Free agent.
    expect(chips("Bo Madeup")).toEqual([
      "ALNo roster slot",
      "BBUnknown",
      "CCUnknown",
    ]);
    expect(screen.getByTitle("Cedar Club: Rostered")).toHaveClass(
      "text-muted-foreground",
    );
    expect(
      screen.getByTitle("Beta Bros: Unknown · league unavailable"),
    ).toBeInTheDocument();
  });

  it("keeps an unmatched player, labelled not matched, with every league Unknown", async () => {
    const unknown: LeagueAvailability = {
      state: "unknown",
      reason: "unmatchedPlayer",
    };
    getWaiverRanks.mockResolvedValue(
      ranks([
        entry(1, "Ada Invented", [verdict("L1", { state: "freeAgent" })]),
        {
          unmatched: { fullName: "Nix Atall", position: "RB", nflTeam: "SF" },
          waiverRank: "RB2",
          playerPageUrl:
            "https://www.fantasypros.com/nfl/players/invented-2.php",
          leagues: [
            verdict("L1", unknown),
            verdict("L2", unknown),
            verdict("L3", unknown),
          ],
          ownershipHeadline: "unknown",
        },
      ]),
    );
    await openWaiverRanks();

    const [matched, unmatched] = await rows();
    expect(unmatched).toHaveTextContent(/RB2.*Nix Atall.*not matched.*SF/);
    expect(matched).not.toHaveTextContent("not matched");
    expect(chips("Nix Atall")).toEqual(["ALUnknown", "BBUnknown", "CCUnknown"]);
    expect(
      screen.getByTitle("Alpha League: Unknown · not matched"),
    ).toBeInTheDocument();
  });

  it("says when there is no ranked player to show", async () => {
    getWaiverRanks.mockResolvedValue(ranks([]));
    await openWaiverRanks();

    expect(
      await screen.findByText("No RB waiver ranks to show for week 13."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("list")).not.toBeInTheDocument();
  });

  it("shows a loading state while the ranks are pending", async () => {
    getWaiverRanks.mockReturnValue(new Promise(() => {}));
    await openWaiverRanks();

    expect(screen.getByText(/loading waiver ranks/i)).toBeInTheDocument();
    expect(
      screen.getByText(
        "Waiver ranks from FantasyPros experts, seen through your leagues.",
      ),
    ).toBeInTheDocument();
  });

  it.each([
    ["ranks", getWaiverRanks],
    ["configured leagues", getLeagues],
  ])("shows an error when the %s cannot be read", async (_, read) => {
    read.mockRejectedValue(new Error("502"));
    await openWaiverRanks();

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Could not load waiver ranks. Please try again.",
    );
  });

  it("groups all positions in one list, in order, with a jump bar", async () => {
    const scrolled: Element[] = [];
    Element.prototype.scrollIntoView = function (this: Element) {
      scrolled.push(this);
    };
    getWaiverRanks.mockResolvedValue(allPositions());
    await openWaiverRanks();

    const bar = await screen.findByRole("navigation", { name: "Position" });
    expect(
      within(bar)
        .getAllByRole("button")
        .map((b) => b.textContent),
    ).toEqual(["QB", "RB", "WR", "TE", "DST"]);
    expect(
      screen.getAllByRole("heading", { level: 2 }).map((h) => h.textContent),
    ).toEqual(["QB", "RB", "WR", "TE", "DST"]);

    await userEvent.click(within(bar).getByRole("button", { name: "TE" }));
    expect(scrolled).toEqual([await region("TE")]);
  });

  it("expands an Expert note in place, with no control when there is none", async () => {
    getWaiverRanks.mockResolvedValue(
      ranks([
        ranked(1, "Ada Invented", { expertNote: "An invented reason." }),
        ranked(2, "Bo Madeup", {}),
      ]),
    );
    await openWaiverRanks();

    const [ada, bo] = await rows();
    expect(screen.getAllByRole("button", { name: "Expert note" })).toHaveLength(
      1,
    );
    expect(bo).not.toHaveTextContent("Expert note");
    const toggle = within(ada ?? document.body).getByRole("button", {
      name: "Expert note",
    });
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByText("An invented reason.")).not.toBeInTheDocument();

    await userEvent.click(toggle);
    expect(toggle).toHaveAttribute("aria-expanded", "true");
    expect(ada).toHaveTextContent("An invented reason.");
  });

  it("collapses each position's rostered-everywhere players, keeping Waiver ranks", async () => {
    const owned = { ownershipHeadline: "owned" } as const;
    getWaiverRanks.mockResolvedValue({
      ...WEEK,
      positions: [
        {
          position: "QB",
          totalRanked: 2,
          entries: [
            ranked(1, "Cy Fabricated", {}),
            ranked(2, "Di Fabricated", owned),
          ],
        },
        {
          position: "RB",
          totalRanked: 3,
          entries: [
            ranked(1, "Ada Invented", owned),
            // Owned in every league that answered, one Unknown: stays listed.
            ranked(2, "Bo Madeup", { ownershipHeadline: "ownedInSome" }),
            ranked(3, "Em Invented", owned),
          ],
        },
        { position: "WR", totalRanked: 1, entries: [ranked(1, "Fi", {})] },
      ],
    });
    await openWaiverRanks();

    const rb = within(await region("RB"));
    const toggle = rb.getByRole("button", {
      name: "Rostered in every league (2)",
    });
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    expect(rb.queryByText("Ada Invented")).not.toBeInTheDocument();
    expect((await rows()).map((r) => r.textContent)).toEqual([
      expect.stringContaining("RB2Bo Madeup"),
    ]);
    expect(
      within(await region("QB")).getByRole("button", {
        name: "Rostered in every league (1)",
      }),
    ).toBeInTheDocument();
    expect(
      within(await region("WR")).queryByRole("button", {
        name: /Rostered in every league/,
      }),
    ).not.toBeInTheDocument();

    await userEvent.click(toggle);
    expect((await rows()).map((r) => r.textContent)).toEqual([
      expect.stringContaining("RB2Bo Madeup"),
      expect.stringContaining("RB1Ada Invented"),
      expect.stringContaining("RB3Em Invented"),
    ]);

    // Not remembered between visits.
    await userEvent.click(screen.getByRole("button", { name: "Rising" }));
    await userEvent.click(screen.getByRole("button", { name: "Waiver ranks" }));
    expect(
      within(await region("RB")).queryByText("Ada Invented"),
    ).not.toBeInTheDocument();
    expect(
      within(await region("RB")).getByRole("button", {
        name: "Rostered in every league (2)",
      }),
    ).toHaveAttribute("aria-expanded", "false");
  });

  it("says so when every ranked player at a position is rostered everywhere", async () => {
    getWaiverRanks.mockResolvedValue(
      ranks([ranked(1, "Ada Invented", { ownershipHeadline: "owned" })]),
    );
    await openWaiverRanks();

    expect(
      await screen.findByText(
        "Every RB waiver rank shown is rostered in every league.",
      ),
    ).toBeInTheDocument();
  });

  it("states the cut when FantasyPros ranked more players than are listed", async () => {
    getWaiverRanks.mockResolvedValue({
      ...WEEK,
      positions: [
        {
          position: "RB",
          totalRanked: 42,
          // Players rostered in every league are still listed, so they count.
          entries: [
            ranked(1, "Ada Invented", { ownershipHeadline: "owned" }),
            ranked(2, "Bo Madeup", {}),
          ],
        },
        { position: "WR", totalRanked: 1, entries: [ranked(1, "Fi", {})] },
        { position: "DST", totalRanked: 32, entries: [] },
      ],
    });
    await openWaiverRanks();

    expect(await region("RB")).toHaveTextContent("Top 2 of 42");
    expect(await region("WR")).not.toHaveTextContent(/Top \d/);
    // Nothing listed is not a "Top 0".
    expect(await region("DST")).not.toHaveTextContent(/Top \d/);
    expect(await region("DST")).toHaveTextContent(
      "No DST waiver ranks to show for week 13.",
    );
  });
});
