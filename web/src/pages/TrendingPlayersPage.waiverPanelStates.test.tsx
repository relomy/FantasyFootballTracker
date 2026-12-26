// What each Expert panel says in Market's Waiver ranks view when it has no fresh list, and that
// one panel's problem never reaches the other.
import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "./TrendingPlayersPage";
import { makeData, makeSection } from "@/test/marketFixtures";
import type * as apiClient from "@/lib/apiClient";
import type {
  ExpertPanel,
  WaiverRankEntry,
  WaiverRanking,
  WaiverRanks,
} from "@/types/dtos";

// A panel with no answer set returns undefined, which the real client never does.
const getWaiverRanks =
  vi.fn<
    (
      ...a: Parameters<typeof apiClient.getWaiverRanks>
    ) => ReturnType<typeof apiClient.getWaiverRanks> | undefined
  >();
vi.mock("@/lib/apiClient", () => ({
  getWaiverRanks: (...a: Parameters<typeof apiClient.getWaiverRanks>) =>
    getWaiverRanks(...a),
  getLeagues: () => Promise.resolve([]),
  getTrendingPlayers: () =>
    Promise.resolve(makeData(makeSection("add", []), makeSection("drop", []))),
  getRosters: () => new Promise(() => {}),
}));

const entry = (waiverRank: string, fullName: string): WaiverRankEntry => ({
  player: { playerId: fullName, fullName, position: "RB", nflTeam: "SF" },
  waiverRank,
  leagues: [],
  ownershipHeadline: "unowned",
});

const ranking = (
  position: string,
  names: string[],
  extra: { isStale?: boolean; totalRanked?: number } = {},
): WaiverRanking => ({
  position,
  state: "ready",
  isStale: extra.isStale ?? false,
  totalRanked: extra.totalRanked ?? names.length,
  entries: names.map((n, i) => entry(`${position}${i + 1}`, n)),
});

const ready = (
  panel: ExpertPanel,
  positions: WaiverRanking[],
  isStale = false,
): WaiverRanks => ({
  panel,
  state: "ready",
  week: 13,
  lastUpdatedUtc: "2026-12-05T20:00:00Z",
  isStale,
  positions,
});

const FPROS = ready("fantasyPros", [ranking("RB", ["Pia Pros"])]);
const FFBS = ready("fantasyFootballers", [ranking("RB", ["Fay Footballer"])]);

const answers: Partial<Record<ExpertPanel, () => Promise<WaiverRanks>>> = {};
const answer = (panel: ExpertPanel, ranks: WaiverRanks | Promise<never>) => {
  answers[panel] = () => Promise.resolve(ranks);
};

async function openWaiverRanks() {
  render(
    <QueryClientProvider
      client={
        new QueryClient({ defaultOptions: { queries: { retry: false } } })
      }
    >
      <MemoryRouter>
        <TrendingPlayersPage />
      </MemoryRouter>
    </QueryClientProvider>,
  );
  await userEvent.click(screen.getByRole("button", { name: "Waiver ranks" }));
}

const choose = (name: string) =>
  userEvent.click(
    within(screen.getByRole("group", { name: "Expert panel" })).getByRole(
      "button",
      { name },
    ),
  );

beforeEach(() => {
  window.scrollTo = vi.fn();
  for (const key of Object.keys(answers)) delete answers[key as ExpertPanel];
  answer("fantasyPros", FPROS);
  answer("fantasyFootballers", FFBS);
  getWaiverRanks
    .mockReset()
    .mockImplementation((panel: ExpertPanel) => answers[panel]?.());
});

describe("Market Waiver ranks: the cap note", () => {
  it("states 'Top N of M' for FPros only, never for FFBs", async () => {
    // FFBs sends its whole list; whatever its count says, it is not described as cut.
    answer(
      "fantasyPros",
      ready("fantasyPros", [ranking("RB", ["Pia Pros"], { totalRanked: 42 })]),
    );
    answer(
      "fantasyFootballers",
      ready("fantasyFootballers", [
        ranking("RB", ["Fay Footballer"], { totalRanked: 42 }),
      ]),
    );
    await openWaiverRanks();
    expect(await screen.findByRole("region", { name: "RB" })).toHaveTextContent(
      "Top 1 of 42",
    );

    await choose("FFBs");

    expect(await screen.findByText("Fay Footballer")).toBeInTheDocument();
    expect(screen.queryByText(/Top \d/)).not.toBeInTheDocument();
  });
});

describe("Market Waiver ranks: not configured is FPros only", () => {
  it("names the FantasyPros key for FPros, and FFBs still shows its list", async () => {
    answer("fantasyPros", {
      panel: "fantasyPros",
      state: "notConfigured",
    } as never);
    await openWaiverRanks();
    expect(
      await screen.findByText(
        "Waiver ranks are not configured. Set FantasyPros:ApiKey to turn them on.",
      ),
    ).toBeInTheDocument();

    await choose("FFBs");

    expect(await screen.findByText("Fay Footballer")).toBeInTheDocument();
    expect(screen.queryByText(/not configured/)).not.toBeInTheDocument();
  });

  it("never blames the FantasyPros key for FFBs", async () => {
    answer("fantasyFootballers", {
      panel: "fantasyFootballers",
      state: "notConfigured",
    } as never);
    await openWaiverRanks();
    await screen.findByText("Pia Pros");

    await choose("FFBs");

    expect(
      await screen.findByText("Waiver ranks unavailable right now"),
    ).toBeInTheDocument();
    expect(screen.queryByText(/FantasyPros:ApiKey/)).not.toBeInTheDocument();
  });
});

const subtitle = (subject: string) =>
  screen.getByText(
    `${subject} ranks from The Fantasy Footballers, seen through your leagues.`,
  );

describe("Market Waiver ranks: FFBs states", () => {
  it.each<[string, WaiverRanks, string, string]>([
    [
      "not out yet (the whole view)",
      { panel: "fantasyFootballers", state: "notPublished", week: 14 },
      "Week 14 rankings aren't out yet",
      "Week 14 waiver",
    ],
    [
      "offseason (the whole view)",
      { panel: "fantasyFootballers", state: "offseason" },
      "No waiver ranks until the season starts",
      "Waiver",
    ],
    [
      "unavailable (the whole view), never an empty list",
      { panel: "fantasyFootballers", state: "unavailable" },
      "Waiver ranks unavailable right now",
      "Waiver",
    ],
  ])(
    "says why there are no FFBs ranks when %s",
    async (_, ranks, said, subject) => {
      answer("fantasyFootballers", ranks);
      await openWaiverRanks();
      await screen.findByText("Pia Pros");

      await choose("FFBs");

      expect(await screen.findByText(said)).toBeInTheDocument();
      expect(subtitle(subject)).toBeInTheDocument();
      expect(screen.queryByRole("region")).not.toBeInTheDocument();
      expect(screen.queryByText("Pia Pros")).not.toBeInTheDocument();
    },
  );

  it("marks the FFBs list stale, naming the positions served from the last good copy", async () => {
    answer(
      "fantasyFootballers",
      ready(
        "fantasyFootballers",
        [
          ranking("RB", ["Fay Footballer"], { isStale: true }),
          ranking("WR", ["Wes Receiver"], { isStale: true }),
        ],
        true,
      ),
    );
    await openWaiverRanks();
    await screen.findByText("Pia Pros");

    await choose("FFBs");

    expect(
      await screen.findByText(
        /^The latest refresh failed for RB, WR\. The oldest waiver ranks shown were last updated .*Dec 5/,
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "RB" })).toHaveTextContent(
      "Stale: the latest RB refresh failed.",
    );
    expect(screen.getByText("Fay Footballer")).toBeInTheDocument();
  });

  it("shows no stale marker on a fresh FFBs list, nor one carried over from FPros", async () => {
    answer(
      "fantasyPros",
      ready(
        "fantasyPros",
        [ranking("RB", ["Pia Pros"], { isStale: true })],
        true,
      ),
    );
    await openWaiverRanks();
    expect(await screen.findAllByText(/refresh failed/)).not.toHaveLength(0);

    await choose("FFBs");

    expect(await screen.findByText("Fay Footballer")).toBeInTheDocument();
    expect(screen.queryByText(/refresh failed|Stale/)).not.toBeInTheDocument();
  });
});

const key = (label: string): ExpertPanel =>
  label === "FPros" ? "fantasyPros" : "fantasyFootballers";

describe("Market Waiver ranks: one panel's failure never reaches the other", () => {
  it("shows loading while the chosen panel is pending, and FPros' list is back untouched", async () => {
    answers.fantasyFootballers = () => new Promise(() => {});
    await openWaiverRanks();
    await screen.findByText("Pia Pros");

    await choose("FFBs");

    expect(screen.getByText(/loading waiver ranks/i)).toBeInTheDocument();
    expect(screen.queryByText("Pia Pros")).not.toBeInTheDocument();
    await choose("FPros");
    expect(await screen.findByText("Pia Pros")).toBeInTheDocument();
  });

  it.each<[string, string, string]>([
    ["FFBs", "FPros", "Pia Pros"],
    ["FPros", "FFBs", "Fay Footballer"],
  ])(
    "shows an error when %s cannot be read, and %s still lists its players",
    async (failing, other, name) => {
      answers[key(failing)] = () => Promise.reject(new Error("502"));
      if (failing === "FPros") {
        // Open on FPros fails; FFBs is chosen next.
        await openWaiverRanks();
        expect(await screen.findByRole("alert")).toHaveTextContent(
          "Could not load waiver ranks. Please try again.",
        );
        await choose(other);
      } else {
        await openWaiverRanks();
        await screen.findByText(name);
        await choose(failing);
        expect(await screen.findByRole("alert")).toHaveTextContent(
          "Could not load waiver ranks. Please try again.",
        );
        await choose(other);
      }

      expect(await screen.findByText(name)).toBeInTheDocument();
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    },
  );
});
