import { assert, beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes } from "react-router-dom";
import LeaguePage from "./LeaguePage";
import { closestOrThrow } from "@/test/dom";
import { renderWithProviders } from "@/test/renderWithProviders";
import type {
  ActivityEntry,
  Player,
  TeamWithPlayers,
  WaiverEntry,
} from "@/types/dtos";

const league = vi.fn<() => unknown>();
const rosters = vi.fn<() => unknown>();
const waivers = vi.fn<() => unknown>();
const trending = vi.fn<() => unknown>();
const activity = vi.fn<() => unknown>();
vi.mock("@/queries/activity", () => ({ useActivityQuery: () => activity() }));
vi.mock("@/queries/league", () => ({ useLeagueQuery: () => league() }));
vi.mock("@/queries/roster", () => ({ useRostersQuery: () => rosters() }));
vi.mock("@/queries/waivers", () => ({ useWaiversQuery: () => waivers() }));
vi.mock("@/queries/trending", () => ({ useTrendingPlayers: () => trending() }));

const player = (
  id: string,
  name: string,
  position: string,
  injuryStatus: string | null = null,
): Player => ({
  playerId: id,
  fullName: name,
  position,
  nflTeam: "SF",
  injuryStatus,
});
const team = (
  id: string,
  name: string,
  players: Player[],
  ownedByMe = false,
): TeamWithPlayers => ({
  team: { teamId: id, name, owner: `${name} owner`, ownedByMe },
  players,
});

/** Ownership that is available only in L1, as a free agent or on waivers. */
const inL1 = (
  availability:
    { state: "freeAgent" } | { state: "onWaivers"; waiverClearsAt?: string },
) => ({
  availableIn: [{ provider: "sleeper", leagueId: "L1", ...availability }],
});

/** A free-agent add by a team, as the activity feed lists it. */
const moved = (teamId: string, teamName: string): ActivityEntry => ({
  id: `a-${teamId}`,
  at: "2026-11-03T15:42:00Z",
  type: "freeAgentAdd",
  status: "complete",
  moves: [
    {
      kind: "add",
      player: player(`p-${teamId}`, `Added by ${teamName}`, "WR"),
      teamId,
      teamName,
    },
  ],
});

const DEFAULT_ADDS = [
  { player: player("p2", "Walker", "RB"), activityCount: 5 },
];

function mockData(teams: TeamWithPlayers[], adds: unknown[]) {
  league.mockReturnValue({
    data: { leagueId: "L1", name: "Alpha League", season: 2025 },
  });
  rosters.mockReturnValue({ data: { leagueId: "L1", teams } });
  trending.mockReturnValue({
    data: {
      adds: { items: adds },
      drops: {
        items: [{ player: player("p3", "Kicker Guy", "K"), activityCount: 5 }],
      },
    },
  });
}

function renderLeague() {
  return renderWithProviders(
    <Routes>
      <Route path="league/:provider/:leagueId" element={<LeaguePage />} />
    </Routes>,
    "/league/sleeper/L1",
  );
}

function setup(
  teams: TeamWithPlayers[],
  moves: WaiverEntry[] = [],
  adds: unknown[] = DEFAULT_ADDS,
) {
  mockData(teams, adds);
  waivers.mockReturnValue({ data: moves });
  return renderLeague();
}

const two = () => [
  team("t1", "Team One", [
    player("p1", "Quarter Back", "QB"),
    player("p2", "Walker", "RB"),
    player("p3", "Kicker Guy", "K"),
  ]),
  team("t2", "Team Two", [player("p9", "Other Guy", "WR")]),
];

beforeEach(() => {
  localStorage.clear();
  vi.clearAllMocks();
  activity.mockReturnValue({ data: [] });
});

describe("LeaguePage (My team)", () => {
  it("asks the user to pick a team and never guesses the first one", () => {
    setup(two());
    expect(screen.getByText(/pick your team above/i)).toBeInTheDocument();
    const picker = screen.getByLabelText("Viewing as") as HTMLSelectElement;
    expect(picker.value).toBe("");
    expect(screen.queryByText("Quarter Back")).not.toBeInTheDocument();
    expect(screen.queryByText("Your roster")).not.toBeInTheDocument();
  });

  it("treats ownedByMe=false as neutral (still unselected)", () => {
    setup([
      team("t1", "Team One", [], false),
      team("t2", "Team Two", [], false),
    ]);
    expect(screen.getByText(/pick your team above/i)).toBeInTheDocument();
  });

  it("preselects the single ownedByMe team", () => {
    setup([
      team("t1", "Team One", [player("p1", "Quarter Back", "QB")]),
      team("t2", "Team Two", [], true),
    ]);
    const picker = screen.getByLabelText("Viewing as") as HTMLSelectElement;
    expect(picker.value).toBe("t2");
    expect(screen.getByText("Your roster")).toBeInTheDocument();
  });

  it("shows a position-grouped roster with NFL team and a labelled derived status", async () => {
    setup(two());
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const roster = screen.getByRole("region", { name: "Your roster" });
    expect(within(roster).getByText("Quarter Back")).toBeInTheDocument();
    expect(within(roster).getByText("Running backs")).toBeInTheDocument();
    expect(within(roster).getAllByText("SF").length).toBe(3);
    expect(within(roster).getByText("Trending up")).toBeInTheDocument();
    expect(within(roster).getByText("Dropped widely")).toBeInTheDocument();
    expect(within(roster).getByText(/derived/i)).toBeInTheDocument();
  });

  it("summarises the viewed team in stat cards derived from roster and trending", async () => {
    setup(two());
    expect(screen.queryByLabelText("Team summary")).not.toBeInTheDocument();
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const summary = screen.getByLabelText("Team summary");
    const card = (k: string) => within(summary).getByText(k).parentElement;
    expect(card("Players")).toHaveTextContent("3");
    expect(card("Dropped widely")).toHaveTextContent("1");
    expect(card("Targets")).toHaveTextContent("0");
  });

  it("counts every available target even when the list is limited", async () => {
    const free = {
      availableIn: [
        { provider: "sleeper", leagueId: "L1", state: "freeAgent" },
      ],
    };
    const adds = [1, 2, 3, 4, 5, 6, 7].map((n) => ({
      player: player(`f${n}`, `Free Agent ${n}`, "WR"),
      activityCount: n,
      ownership: free,
    }));
    setup(two(), [], adds);
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const summary = screen.getByLabelText("Team summary");
    expect(
      within(summary).getByText("Targets").parentElement,
    ).toHaveTextContent("7");
    const worth = screen.getByRole("region", { name: "Worth a look" });
    expect(within(worth).getAllByRole("listitem").length).toBe(5);
  });

  it("keeps waiver targets in Worth a look, in trending order, labelled W · day", async () => {
    vi.stubEnv("TZ", "America/Los_Angeles");
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-05T18:00:00Z"));
    try {
      setup(
        two(),
        [],
        [
          {
            player: player("w1", "Waiver Wes", "WR"),
            activityCount: 9,
            ownership: inL1({
              state: "onWaivers",
              waiverClearsAt: "2026-12-07T08:00:00Z",
            }),
          },
          {
            player: player("f1", "Free Fran", "WR"),
            activityCount: 8,
            ownership: inL1({ state: "freeAgent" }),
          },
        ],
      );
      await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
      const worth = screen.getByRole("region", { name: "Worth a look" });
      const rows = within(worth).getAllByRole("listitem");
      expect(rows.map((r) => within(r).getByRole("link").textContent)).toEqual([
        "Waiver Wes",
        "Free Fran",
      ]);
      const [waiverRow, freeRow] = rows;
      assert.isDefined(waiverRow, "Worth a look needs a waiver row");
      assert.isDefined(freeRow, "Worth a look needs a free agent row");
      expect(within(waiverRow).getByText("W · Mon")).toBeVisible();
      expect(
        within(waiverRow).getByText("On waivers until Mon, Dec 7, 00:00"),
      ).toHaveClass("sr-only");
      expect(within(freeRow).queryByText(/On waivers/)).not.toBeInTheDocument();
    } finally {
      vi.useRealTimers();
      vi.unstubAllEnvs();
    }
  });

  it("shows only notable statuses as pills and keeps Active as plain text", async () => {
    setup(two());
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const roster = screen.getByRole("region", { name: "Your roster" });
    expect(within(roster).getByText("Quarter Back")).toBeInTheDocument();
    const active = within(roster).getByText("Active");
    expect(active).not.toHaveClass("rounded-full");
    expect(within(roster).getByText("Dropped widely")).toHaveClass(
      "rounded-full",
    );
  });

  it("collapses other teams until expanded", async () => {
    setup(two());
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    expect(screen.queryByText("Other Guy")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Team One/ })).toBeNull();
    const toggle = screen.getByRole("button", { name: /Team Two/ });
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    await userEvent.click(toggle);
    expect(toggle).toHaveAttribute("aria-expanded", "true");
    expect(screen.getByText("Other Guy")).toBeInTheDocument();
  });

  it.each([
    [{ wins: 7, losses: 3, ties: 1, pointsFor: 1141.5 }, "7-3-1 · 1,142 pts"],
    [{ wins: 7, losses: 3, ties: 0, pointsFor: 1141.49 }, "7-3 · 1,141 pts"],
    [{ wins: 7, losses: 3, ties: null, pointsFor: 1141.5 }, "7-3 · 1,142 pts"],
    [{ pointsFor: 1141.5 }, "1,142 pts"],
    [{ wins: 7, losses: 3 }, "7-3"],
    [{ wins: 7, ties: 2, pointsFor: 10 }, "10 pts"],
    [{ wins: 0, losses: 0, ties: 0, pointsFor: 0 }, "0-0 · 0 pts"],
  ])("shows %j as '%s' on a collapsed rival row", async (standings, text) => {
    const [mine, rival] = [
      team("t1", "Team One", [player("p1", "Quarter Back", "QB")]),
      team("t2", "Team Two", [player("p9", "Other Guy", "WR")]),
    ];
    rival.team = { ...rival.team, ...standings };
    setup([mine, rival]);
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const toggle = screen.getByRole("button", { name: /Team Two/ });
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    expect(toggle).toHaveTextContent(text);
    await userEvent.click(toggle);
    expect(toggle).toHaveTextContent(text);
    expect(screen.getByText("Other Guy")).toBeInTheDocument();
  });

  it("renders no standings text or separator when none are reported", async () => {
    setup(two());
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const toggle = screen.getByRole("button", { name: /Team Two/ });
    expect(toggle).not.toHaveTextContent("·");
    expect(toggle).not.toHaveTextContent("pts");
    expect(toggle).toHaveTextContent("1 players");
  });

  it("lists recent activity in place of League pulse, marking the Viewing as team (you)", async () => {
    activity.mockReturnValue({
      data: [moved("t1", "Team One"), moved("t2", "Team Two")],
    });
    setup(two());
    expect(
      screen.queryByRole("region", { name: "League pulse" }),
    ).not.toBeInTheDocument();
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const feed = screen.getByRole("region", { name: "Recent activity" });
    const mine = closestOrThrow(
      within(feed).getByText("Added by Team One"),
      "li",
    );
    const theirs = closestOrThrow(
      within(feed).getByText("Added by Team Two"),
      "li",
    );
    expect(within(mine).getByText("(you)")).toBeInTheDocument();
    expect(within(theirs).queryByText("(you)")).not.toBeInTheDocument();
  });

  it("shows recent activity before a team is picked, with no (you) mark", () => {
    activity.mockReturnValue({ data: [moved("t2", "Team Two")] });
    setup(two());
    const feed = screen.getByRole("region", { name: "Recent activity" });
    expect(within(feed).getByText("Added by Team Two")).toBeInTheDocument();
    expect(within(feed).queryByText("(you)")).not.toBeInTheDocument();
  });

  it("shows the activity failure rather than an empty feed", () => {
    activity.mockReturnValue({ error: { message: "Provider unavailable" } });
    setup(two());
    const feed = screen.getByRole("region", { name: "Recent activity" });
    expect(within(feed).getByRole("alert")).toHaveTextContent(
      "Provider unavailable",
    );
  });
});

const injured = () => [
  team("t1", "Team One", [
    player("p1", "Quarter Back", "QB", "Q"),
    player("p2", "Walker", "RB"),
  ]),
  team("t2", "Team Two", [player("p9", "Other Guy", "WR", "IR")]),
];
const badges = (el: HTMLElement) =>
  within(el)
    .queryAllByText(/^Injury: /)
    .map((b) => b.textContent);

describe("LeaguePage (waivers failure)", () => {
  it("shows an error instead of a silently empty roster statuses when moves fail to load", () => {
    mockData(two(), DEFAULT_ADDS);
    waivers.mockReturnValue({
      data: undefined,
      error: { message: "Provider unavailable" },
    });
    renderLeague();
    expect(screen.getByRole("alert")).toHaveTextContent(
      /recent activity.*unavailable.*roster statuses such as just added.*incomplete/i,
    );
    expect(screen.getByRole("alert")).not.toHaveTextContent(/league pulse/i);
  });
});

describe("LeaguePage injury badges", () => {
  it("badges injured players on my roster and leaves healthy ones bare", async () => {
    setup(injured());
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const roster = screen.getByRole("region", { name: "Your roster" });
    const qb = closestOrThrow(within(roster).getByText("Quarter Back"), "li");
    const rb = closestOrThrow(within(roster).getByText("Walker"), "li");
    expect(badges(qb)).toEqual(["Injury: Questionable"]);
    expect(badges(rb)).toEqual([]);
  });

  it("badges injured players on other teams", async () => {
    setup(injured());
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    await userEvent.click(screen.getByRole("button", { name: /Team Two/ }));
    const others = screen.getByRole("region", { name: /other teams/i });
    expect(badges(others)).toEqual(["Injury: Injured reserve"]);
  });

  it("badges injured trending targets under Worth a look", async () => {
    const free = {
      availableIn: [
        { provider: "sleeper", leagueId: "L1", state: "freeAgent" },
      ],
    };
    setup(
      injured(),
      [],
      [
        {
          player: player("f1", "Hurt Target", "WR", "O"),
          activityCount: 9,
          ownership: free,
        },
        {
          player: player("f2", "Fit Target", "WR"),
          activityCount: 8,
          ownership: free,
        },
      ],
    );
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const worth = screen.getByRole("region", { name: "Worth a look" });
    expect(badges(worth)).toEqual(["Injury: Out"]);
  });
});

const onBye = (
  id: string,
  name: string,
  byeThisWeek?: Player["byeThisWeek"],
): Player => ({
  ...player(id, name, "WR"),
  byeThisWeek,
});
const byeBadges = (el: HTMLElement) =>
  within(el)
    .queryAllByText(/^Bye week: /)
    .map((b) => b.textContent);

describe("LeaguePage bye badges", () => {
  it("badges only the roster players whose team is on a bye this week", async () => {
    setup([
      team("t1", "Team One", [
        onBye("b1", "Resting Rex", { state: "known", value: true }),
        onBye("b2", "Playing Pat", { state: "known", value: false }),
        onBye("b3", "Unknown Uma", { state: "unknown", reason: "readFailed" }),
      ]),
    ]);
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const roster = screen.getByRole("region", { name: "Your roster" });
    const rex = closestOrThrow(within(roster).getByText("Resting Rex"), "li");
    const pat = closestOrThrow(within(roster).getByText("Playing Pat"), "li");
    const uma = closestOrThrow(within(roster).getByText("Unknown Uma"), "li");
    expect(byeBadges(rex)).toEqual(["Bye week: no game this week"]);
    expect(within(rex).getByText("BYE")).toBeVisible();
    expect(byeBadges(pat)).toEqual([]);
    expect(byeBadges(uma)).toEqual([]);
    expect(within(uma).getByText("?")).toBeVisible();
    expect(within(uma).getByTitle(/couldn't be checked/)).toBeVisible();
    expect(within(pat).queryByText("BYE")).not.toBeInTheDocument();
  });

  it("shows the bye badge beside an injury badge", async () => {
    setup([
      team("t1", "Team One", [
        {
          ...onBye("b1", "Hurt Rex", { state: "known", value: true }),
          injuryStatus: "Q",
        },
      ]),
    ]);
    await userEvent.selectOptions(screen.getByLabelText("Viewing as"), "t1");
    const row = closestOrThrow(screen.getByText("Hurt Rex"), "li");
    expect(badges(row)).toEqual(["Injury: Questionable"]);
    expect(byeBadges(row)).toEqual(["Bye week: no game this week"]);
  });
});
