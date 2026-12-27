import {
  afterEach,
  assert,
  beforeEach,
  describe,
  expect,
  it,
  vi,
} from "vitest";
import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "./TrendingPlayersPage";
import {
  makeData,
  makeOwnership,
  makePlayer,
  makeSection,
  makeTrendingPlayer,
  ownedIn,
  freeIn,
  onWaiversIn,
} from "@/test/marketFixtures";
import { closestOrThrow } from "@/test/dom";
import type { Roster } from "@/types/dtos";

// Mock the query seam to drive visible states directly; assert user-visible behaviour.
const useTrendingPlayers = vi.fn<(...args: unknown[]) => unknown>();
const useLeaguesQuery = vi.fn<(...args: unknown[]) => unknown>();
const rostersQuery = vi.fn<(...args: unknown[]) => unknown>();
vi.mock("@/queries/trending", () => ({
  useTrendingPlayers: (...a: unknown[]) => useTrendingPlayers(...a),
}));
vi.mock("@/queries/leagues", () => ({
  useLeaguesQuery: (...a: unknown[]) => useLeaguesQuery(...a),
}));
// The page opens on Waiver ranks; these tests are about the trending tabs.
vi.mock("@/queries/waiverRanks", () => ({
  useWaiverRanks: () => ({ isPending: true, isError: false }),
}));
vi.mock("@/queries/roster", () => ({
  useRostersQuery: (...a: unknown[]) => rostersQuery(...a),
  useRostersFor: (leagues: { provider: string; leagueId: string }[]) =>
    leagues.map((l) => rostersQuery(l.provider, l.leagueId)),
}));

const LEAGUES = [
  { provider: "sleeper", leagueId: "L1", name: "Alpha League", season: 2026 },
  { provider: "sleeper", leagueId: "L2", name: "Beta Bros", season: 2026 },
];

function mockTrending(
  result: Partial<{ data: unknown; isPending: boolean; isError: boolean }>,
) {
  useTrendingPlayers.mockReturnValue({
    data: undefined,
    isPending: false,
    isError: false,
    ...result,
  });
}

const renderPage = () => {
  render(
    <MemoryRouter>
      <TrendingPlayersPage />
    </MemoryRouter>,
  );
  fireEvent.click(screen.getByRole("button", { name: "Rising" }));
};

const noDrops = () => makeSection("drop", []);

beforeEach(() => {
  localStorage.clear();
  useTrendingPlayers.mockReset();
  useLeaguesQuery.mockReturnValue({ data: LEAGUES });
  rostersQuery.mockReturnValue({ data: undefined });
});

afterEach(() => vi.clearAllMocks());

describe("TrendingPlayersPage states", () => {
  it("shows a loading state while trending activity is pending", () => {
    mockTrending({ isPending: true });
    renderPage();
    expect(screen.getByText(/loading the market/i)).toBeInTheDocument();
  });

  it("shows an error state when the query fails", () => {
    mockTrending({ isError: true });
    renderPage();
    expect(screen.getByRole("alert")).toHaveTextContent(
      /could not load the market/i,
    );
  });

  it("explains the top 25 over the lookback window", () => {
    mockTrending({ data: makeData(makeSection("add", []), noDrops()) });
    renderPage();
    expect(screen.getByText(/top 25 players/i)).toHaveTextContent(
      /last 24 hours/i,
    );
  });

  it("shows an empty state when nothing is worth a look", () => {
    mockTrending({ data: makeData(makeSection("add", []), noDrops()) });
    renderPage();
    expect(screen.getByText(/nothing worth a look/i)).toBeInTheDocument();
  });

  it("surfaces stale, unavailable and partial signal notices", () => {
    const adds = makeSection("add", [makeTrendingPlayer()], {
      isStale: true,
      message: "Showing stale data.",
      isPartial: true,
      omittedCount: 3,
    });
    mockTrending({ data: makeData(adds, noDrops()) });
    renderPage();
    expect(screen.getByText(/showing stale data/i)).toBeInTheDocument();
    expect(screen.getByText(/3 result/i)).toHaveTextContent(/omitted/i);
  });

  it("surfaces an unavailable message on the Falling tab", async () => {
    const drops = makeSection("drop", [], {
      isUnavailable: true,
      message: "Drops signal unavailable.",
    });
    mockTrending({ data: makeData(makeSection("add", []), drops) });
    renderPage();
    await userEvent.click(screen.getByRole("button", { name: /falling/i }));
    expect(screen.getByText(/drops signal unavailable/i)).toBeInTheDocument();
  });

  it("re-queries when the lookback window changes", async () => {
    mockTrending({ data: makeData(makeSection("add", []), noDrops()) });
    renderPage();
    expect(useTrendingPlayers).toHaveBeenCalledWith(24);
    await userEvent.click(screen.getByRole("button", { name: "7d" }));
    expect(useTrendingPlayers).toHaveBeenLastCalledWith(168);
  });
});

const risingAdds = () =>
  makeSection("add", [
    makeTrendingPlayer({
      player: makePlayer({ playerId: "a1", fullName: "Free Guy" }),
      activityCount: 4200,
      ownership: makeOwnership({
        headline: "ownedInSome",
        availableIn: [freeIn("L1", "Alpha League")],
        ownedIn: [ownedIn("L2", "Beta Bros")],
      }),
    }),
    makeTrendingPlayer({
      player: makePlayer({ playerId: "a2", fullName: "Taken Guy" }),
      ownership: makeOwnership({
        headline: "owned",
        ownedIn: [ownedIn("L1", "Alpha League"), ownedIn("L2", "Beta Bros")],
      }),
    }),
    makeTrendingPlayer({
      player: makePlayer({ playerId: "a3", fullName: "Mystery Guy" }),
      ownership: null,
    }),
  ]);

describe("TrendingPlayersPage rising", () => {
  it("lists free players under Worth a look with league tags and counts", () => {
    mockTrending({ data: makeData(risingAdds(), noDrops()) });
    renderPage();
    const worth = screen.getByRole("region", { name: /worth a look/i });
    expect(within(worth).getByText("Free Guy")).toBeInTheDocument();
    expect(within(worth).getByText("+4k")).toBeInTheDocument();
    expect(within(worth).getByText("AL")).toBeInTheDocument();
    expect(within(worth).queryByText("Taken Guy")).not.toBeInTheDocument();
  });

  it("labels each player's leagues Available in, marking waiver leagues W · day", () => {
    vi.stubEnv("TZ", "America/Los_Angeles");
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-05T18:00:00Z"));
    try {
      mockTrending({
        data: makeData(
          makeSection("add", [
            makeTrendingPlayer({
              player: makePlayer({ playerId: "w1", fullName: "Claim Carl" }),
              ownership: makeOwnership({
                availableIn: [
                  freeIn("L1", "Alpha League"),
                  onWaiversIn("L2", "Beta Bros", "2026-12-07T08:00:00Z"),
                ],
              }),
            }),
          ]),
          noDrops(),
        ),
      });
      renderPage();
      const row = closestOrThrow(screen.getByText("Claim Carl"), "li");
      expect(within(row).getByText("Available in")).toBeVisible();
      expect(within(row).queryByText("Free in")).not.toBeInTheDocument();
      expect(within(row).getByText("W · Mon")).toBeVisible();
      expect(
        within(row).getByText("On waivers until Mon, Dec 7, 00:00"),
      ).toHaveClass("sr-only");
    } finally {
      vi.useRealTimers();
      vi.unstubAllEnvs();
    }
  });

  it("keeps players with unknown ownership under On the move", () => {
    mockTrending({ data: makeData(risingAdds(), noDrops()) });
    renderPage();
    const move = screen.getByRole("region", { name: /on the move/i });
    expect(within(move).getByText("Mystery Guy")).toBeInTheDocument();
  });

  it("collapses Rostered in every league by default and expands on click", async () => {
    mockTrending({ data: makeData(risingAdds(), noDrops()) });
    renderPage();
    expect(screen.queryByText("Taken Guy")).not.toBeInTheDocument();
    const toggle = screen.getByRole("button", {
      name: /rostered in every league \(1\)/i,
    });
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    await userEvent.click(toggle);
    expect(screen.getByText("Taken Guy")).toBeInTheDocument();
  });

  it("links each player to its detail view", () => {
    mockTrending({ data: makeData(risingAdds(), noDrops()) });
    renderPage();
    expect(screen.getByRole("link", { name: "Free Guy" })).toHaveAttribute(
      "href",
      "/player?playerId=a1",
    );
  });

  it("scopes to a league: free there only", async () => {
    mockTrending({ data: makeData(risingAdds(), noDrops()) });
    renderPage();
    await userEvent.click(screen.getByRole("button", { name: /beta bros/i }));
    expect(screen.queryByText("Free Guy")).not.toBeInTheDocument();
    await userEvent.click(
      screen.getByRole("button", { name: /alpha league/i }),
    );
    expect(screen.getByText("Free Guy")).toBeInTheDocument();
  });

  it("filters by player name and position", async () => {
    mockTrending({
      data: makeData(
        makeSection("add", [
          makeTrendingPlayer({
            player: makePlayer({ playerId: "x", fullName: "Josh Jacobs" }),
            ownership: makeOwnership({ availableIn: [freeIn("L1", "A")] }),
          }),
          makeTrendingPlayer({
            player: makePlayer({
              playerId: "y",
              fullName: "Bijan Robinson",
              position: "WR",
            }),
            ownership: makeOwnership({ availableIn: [freeIn("L1", "A")] }),
          }),
        ]),
        noDrops(),
      ),
    });
    renderPage();
    await userEvent.type(
      screen.getByPlaceholderText(/find a player/i),
      "bijan",
    );
    expect(screen.getByText("Bijan Robinson")).toBeInTheDocument();
    expect(screen.queryByText("Josh Jacobs")).not.toBeInTheDocument();
  });
});

const fallingDrops = () =>
  makeSection("drop", [
    makeTrendingPlayer({
      player: makePlayer({ playerId: "d1", fullName: "Mine Guy" }),
      activityCount: 1500,
    }),
    makeTrendingPlayer({
      player: makePlayer({ playerId: "d2", fullName: "Other Guy" }),
    }),
  ]);

describe("TrendingPlayersPage falling", () => {
  const roster: { data: Roster } = {
    data: {
      leagueId: "L1",
      teams: [
        {
          team: {
            teamId: "t1",
            name: "First Team",
            owner: "A",
            ownedByMe: false,
          },
          players: [makePlayer({ playerId: "d2", fullName: "Other Guy" })],
        },
        {
          team: {
            teamId: "t2",
            name: "Second Team",
            owner: "B",
            ownedByMe: false,
          },
          players: [makePlayer({ playerId: "d1", fullName: "Mine Guy" })],
        },
      ],
    },
  };

  async function openFalling(leagueName?: RegExp) {
    mockTrending({ data: makeData(makeSection("add", []), fallingDrops()) });
    rostersQuery.mockReturnValue(roster);
    renderPage();
    if (leagueName) {
      await userEvent.click(screen.getByRole("button", { name: leagueName }));
    }
    await userEvent.click(screen.getByRole("button", { name: /falling/i }));
  }

  it("lists all drops across leagues with counts", async () => {
    await openFalling();
    expect(screen.getByText("Mine Guy")).toBeInTheDocument();
    expect(screen.getByText("Other Guy")).toBeInTheDocument();
    expect(screen.getByText("−2k")).toBeInTheDocument();
  });

  it("asks to pick a team in a league and never assumes the first team", async () => {
    await openFalling(/alpha league/i);
    expect(screen.getByLabelText(/viewing as/i)).toHaveValue("");
    expect(screen.getByText(/pick your team in alpha/i)).toBeInTheDocument();
    expect(screen.queryByText("On your roster")).not.toBeInTheDocument();
  });

  it("shows the market-wide list under the roster section in a league", async () => {
    await openFalling(/alpha league/i);
    expect(screen.getByText("Being dropped")).toBeInTheDocument();
    expect(screen.getByText("Other Guy")).toBeInTheDocument();
    await userEvent.selectOptions(screen.getByLabelText(/viewing as/i), "t2");
    const mineHeading = screen.getByText("On your roster");
    const market = screen.getByText("Being dropped");
    expect(
      mineHeading.compareDocumentPosition(market) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.getAllByText("Mine Guy")).toHaveLength(2);
    expect(screen.getAllByText("Other Guy")).toHaveLength(1);
  });

  it("filters drops to the explicitly selected team's roster", async () => {
    await openFalling(/alpha league/i);
    await userEvent.selectOptions(screen.getByLabelText(/viewing as/i), "t2");
    expect(screen.getAllByText("Mine Guy")).toHaveLength(2);
    expect(screen.getAllByText("Other Guy")).toHaveLength(1);
  });

  it("uses the team flagged ownedByMe without asking", async () => {
    const flagged = structuredClone(roster);
    const second = flagged.data.teams[1];
    assert.isDefined(second, "roster fixture needs a second team");
    second.team = { ...second.team, ownedByMe: true };
    mockTrending({ data: makeData(makeSection("add", []), fallingDrops()) });
    rostersQuery.mockReturnValue(flagged);
    renderPage();
    await userEvent.click(
      screen.getByRole("button", { name: /alpha league/i }),
    );
    await userEvent.click(screen.getByRole("button", { name: /falling/i }));
    expect(screen.getByLabelText(/viewing as/i)).toHaveValue("t2");
    expect(screen.getAllByText("Mine Guy")).toHaveLength(2);
    expect(screen.getAllByText("Other Guy")).toHaveLength(1);
  });

  it("does not guess when two teams are flagged ownedByMe", async () => {
    const both = structuredClone(roster);
    both.data.teams.forEach((t) => (t.team = { ...t.team, ownedByMe: true }));
    mockTrending({ data: makeData(makeSection("add", []), fallingDrops()) });
    rostersQuery.mockReturnValue(both);
    renderPage();
    await userEvent.click(
      screen.getByRole("button", { name: /alpha league/i }),
    );
    await userEvent.click(screen.getByRole("button", { name: /falling/i }));
    expect(screen.getByLabelText(/viewing as/i)).toHaveValue("");
  });

  it("says nothing is trending down on the chosen roster", async () => {
    mockTrending({
      data: makeData(
        makeSection("add", []),
        makeSection("drop", [
          makeTrendingPlayer({
            player: makePlayer({ playerId: "d1", fullName: "Mine Guy" }),
          }),
        ]),
      ),
    });
    rostersQuery.mockReturnValue(roster);
    renderPage();
    await userEvent.click(
      screen.getByRole("button", { name: /alpha league/i }),
    );
    await userEvent.click(screen.getByRole("button", { name: /falling/i }));
    await userEvent.selectOptions(screen.getByLabelText(/viewing as/i), "t1");
    expect(
      screen.getByText(/none of your players are trending down/i),
    ).toBeInTheDocument();
  });
});

describe("TrendingPlayersPage on the move", () => {
  it("describes the group as ownership we could not confirm", () => {
    mockTrending({
      data: makeData(
        makeSection("add", [
          makeTrendingPlayer({
            player: makePlayer({ fullName: "Mystery" }),
            ownership: null,
          }),
        ]),
        noDrops(),
      ),
    });
    renderPage();
    expect(
      screen.getByText(
        /could not confirm whether they are available or rostered/i,
      ),
    ).toBeInTheDocument();
  });
});

const injuryBadges = (name: string) =>
  within(closestOrThrow(screen.getByText(name), "li"))
    .queryAllByText(/^Injury: /)
    .map((b) => b.textContent);

describe("TrendingPlayersPage injury badges", () => {
  it("badges injured players in market rows and leaves healthy ones bare", () => {
    const free = makeOwnership({ availableIn: [freeIn("L1", "Alpha League")] });
    const row = (id: string, fullName: string, injuryStatus?: string) =>
      makeTrendingPlayer({
        player: makePlayer({ playerId: id, fullName, injuryStatus }),
        ownership: free,
      });
    mockTrending({
      data: makeData(
        makeSection("add", [row("h1", "Hurt Hal", "D"), row("f1", "Fit Fred")]),
        noDrops(),
      ),
    });
    renderPage();
    expect(injuryBadges("Hurt Hal")).toEqual(["Injury: Doubtful"]);
    expect(injuryBadges("Fit Fred")).toEqual([]);
  });
});

const team = (teamId: string, ownedByMe: boolean) => ({
  team: { teamId, name: `Team ${teamId}`, owner: "Owner", ownedByMe },
  players: [],
});
const rosterWith = (mineId: string | null): { data: Roster } => ({
  data: {
    leagueId: "L1",
    teams: [team("t1", mineId === "t1"), team("t2", mineId === "t2")],
  },
});

// A player rostered in Alpha League by `ownerTeamId` and free in Beta Bros.
const renderRostered = (ownerTeamId: string, roster: { data: Roster }) => {
  rostersQuery.mockReturnValue(roster);
  mockTrending({
    data: makeData(
      makeSection("add", [
        makeTrendingPlayer({
          player: makePlayer({ fullName: "Kept Kyle" }),
          ownership: makeOwnership({
            ownedIn: [ownedIn("L1", "Alpha League", ownerTeamId)],
            availableIn: [freeIn("L2", "Beta Bros")],
          }),
        }),
      ]),
      noDrops(),
    ),
  });
  renderPage();
  return closestOrThrow(screen.getByText("Kept Kyle"), "li");
};

describe("TrendingPlayersPage yours marker", () => {
  it("marks the league chip when the owning team is the Viewing-as team", () => {
    const row = renderRostered("t2", rosterWith("t2"));
    expect(within(row).getByText("Rostered in")).toBeVisible();
    expect(within(row).getByText("Yours: on your team")).toBeInTheDocument();
    expect(within(row).getByText("Yours")).toBeVisible();
  });

  it("does not mark it when another team owns the player", () => {
    const row = renderRostered("t1", rosterWith("t2"));
    expect(within(row).getByText("Rostered in")).toBeVisible();
    expect(
      within(row).queryByText("Yours: on your team"),
    ).not.toBeInTheDocument();
  });

  it("does not mark it when no Viewing-as team applies", () => {
    const row = renderRostered("t2", rosterWith(null));
    expect(within(row).getByText("Rostered in")).toBeVisible();
    expect(
      within(row).queryByText("Yours: on your team"),
    ).not.toBeInTheDocument();
  });

  it("lets a stored pick override the identity default", () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t1");
    const picked = renderRostered("t1", rosterWith("t2"));
    expect(within(picked).getByText("Yours: on your team")).toBeInTheDocument();
  });

  it("marks Falling rows on the picked team too", async () => {
    rostersQuery.mockReturnValue(rosterWith("t2"));
    mockTrending({
      data: makeData(
        makeSection("add", []),
        makeSection("drop", [
          makeTrendingPlayer({
            player: makePlayer({ fullName: "Cut Carl" }),
            ownership: makeOwnership({
              ownedIn: [ownedIn("L1", "Alpha League", "t2")],
            }),
          }),
        ]),
      ),
    });
    renderPage();
    await userEvent.click(screen.getByRole("button", { name: /falling/i }));
    const row = closestOrThrow(screen.getByText("Cut Carl"), "li");
    expect(within(row).getByText("Yours: on your team")).toBeInTheDocument();
  });
});
