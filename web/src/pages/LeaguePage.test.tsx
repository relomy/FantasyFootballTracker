import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes } from "react-router-dom";
import LeaguePage from "./LeaguePage";
import { renderWithProviders } from "@/test/renderWithProviders";
import type { Player, TeamWithPlayers } from "@/types/dtos";

const league = vi.fn<() => unknown>();
const rosters = vi.fn<() => unknown>();
const trending = vi.fn<() => unknown>();
vi.mock("@/queries/league", () => ({ useLeagueQuery: () => league() }));
vi.mock("@/queries/roster", () => ({ useRostersQuery: () => rosters() }));
vi.mock("@/queries/leagues", () => ({ useLeaguesQuery: () => ({ data: [] }) }));
vi.mock("@/queries/trending", () => ({ useTrendingPlayers: () => trending() }));
vi.mock("@/queries/waiverRanks", () => ({
  useWaiverRanks: () => ({ data: undefined, isError: false }),
}));
vi.mock("@/queries/playerSearch", () => ({
  useGetPlayer: () => ({ data: { age: 27 } }),
}));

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
  slot: "starter",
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

function mockData(teams: TeamWithPlayers[]) {
  league.mockReturnValue({
    data: { leagueId: "L1", name: "Alpha League", season: 2025 },
  });
  rosters.mockReturnValue({ data: { leagueId: "L1", teams } });
  trending.mockReturnValue({
    data: {
      adds: { items: [{ player: { playerId: "p2" }, activityCount: 26_000 }] },
      drops: { items: [{ player: { playerId: "p3" }, activityCount: 83_000 }] },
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

function setup(teams: TeamWithPlayers[]) {
  mockData(teams);
  return renderLeague();
}

const teamButton = (name: RegExp) =>
  within(screen.getByRole("region", { name: "Your team" })).getByRole(
    "button",
    { name },
  );
const chooser = () =>
  screen.getByRole("region", { name: "Which team is yours?" });
const yourTeam = () => screen.getByRole("region", { name: "Your team" });
const queryYourTeam = () => screen.queryByRole("region", { name: "Your team" });
const pickTeam = (name: string) =>
  userEvent.click(
    within(chooser()).getByRole("button", { name: new RegExp(name) }),
  );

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
});

const slotted = (
  id: string,
  name: string,
  position: string,
  slot: Player["slot"],
  extra: Partial<Player> = {},
): Player => ({ ...player(id, name, position), slot, ...extra });

describe("LeaguePage (My team)", () => {
  it("asks the user to pick from a list with owners and records, never guessing", () => {
    const [mine, rival] = [
      team("t1", "Team One", [player("p1", "Quarter Back", "QB")]),
      team("t2", "Team Two", []),
    ];
    rival.team = { ...rival.team, wins: 5, losses: 9 };
    setup([mine, rival]);
    const rows = within(chooser()).getAllByRole("button");
    expect(rows.map((r) => r.textContent)).toEqual([
      "Team OneTeam One owner",
      "Team TwoTeam Two owner5–9",
    ]);
    expect(chooser()).toHaveTextContent("your Sleeper account");
    expect(queryYourTeam()).not.toBeInTheDocument();
    expect(screen.queryByText("Quarter Back")).not.toBeInTheDocument();
  });

  it("preselects the single ownedByMe team", () => {
    setup([
      team("t1", "Team One", [player("p1", "Quarter Back", "QB")]),
      team("t2", "Team Two", [], true),
    ]);
    expect(yourTeam()).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: /Which team/ })).toBeNull();
  });

  it("changes team only through Not your team?, and can keep the current one", async () => {
    setup(two());
    await pickTeam("Team One");
    await userEvent.click(
      screen.getByRole("button", { name: "Not your team?" }),
    );
    expect(queryYourTeam()).not.toBeInTheDocument();
    expect(
      screen.getByRole("heading", { name: "Which team is yours?" }),
    ).toHaveFocus();
    await userEvent.click(
      screen.getByRole("button", { name: "Keep current team" }),
    );
    expect(yourTeam()).toHaveTextContent("Quarter Back");
    expect(teamButton(/Not your team/)).toHaveFocus();
    await userEvent.click(
      screen.getByRole("button", { name: "Not your team?" }),
    );
    await pickTeam("Team Two");
    expect(yourTeam()).toHaveTextContent("Other Guy");
    expect(localStorage.getItem("fft-viewing-as:sleeper:L1")).toBe("t2");
  });

  it("lists starters by name, the bench on one line, IR spots and unknown slots apart", async () => {
    setup([
      team("t1", "Team One", [
        slotted("p1", "Quarter Back", "QB", "starter"),
        slotted("p2", "Run Walker", "RB", "starter", { nflTeam: "" }),
        slotted("p3", "Ben Runner", "RB", "bench"),
        slotted("p4", "Cy Spot", "RB", "reserve"),
        slotted("p6", "Ed Other", "RB", "reserve"),
        slotted("p5", "Di Mystery", "RB", "unknown", {
          injuryStatus: "O",
        }),
      ]),
    ]);
    await pickTeam("Team One");
    const starters = within(yourTeam()).getByRole("list", {
      name: "RB starters",
    });
    expect(starters).toHaveTextContent("Run Walker");
    expect(starters).toHaveTextContent("no NFL team");
    expect(starters).toHaveTextContent("+26k");
    expect(starters).not.toHaveTextContent(/Di|Cy|Ben/);
    const bench = within(yourTeam()).getByRole("button", { name: /^Bench:/ });
    expect(bench).toHaveTextContent("Bench: Runner");
    expect(bench).toHaveTextContent("−83k");
    expect(bench).not.toHaveTextContent(/Mystery|Spot/);
    expect(yourTeam()).toHaveTextContent("IR spots Spot, Other");
    expect(yourTeam()).toHaveTextContent("Lineup spot unknown Mystery (Out)");
    expect(yourTeam()).not.toHaveTextContent(/Active|Just added/);
  });

  it("opens one line of details at a time, with a link to the player", async () => {
    setup([
      team("t1", "Team One", [
        slotted("p1", "Quarter Back", "QB", "starter"),
        slotted("p3", "Ben Runner", "RB", "bench"),
      ]),
    ]);
    await pickTeam("Team One");
    const starter = within(yourTeam()).getByRole("button", {
      name: /Quarter Back/,
    });
    const bench = within(yourTeam()).getByRole("button", { name: /^Bench:/ });
    expect(within(yourTeam()).queryByRole("link")).toBeNull();
    await userEvent.click(bench);
    expect(bench).toHaveAttribute("aria-expanded", "true");
    expect(
      within(yourTeam()).getByRole("link", { name: "Ben Runner" }),
    ).toHaveAttribute("href", "/player?playerId=p3");
    await userEvent.click(starter);
    expect(bench).toHaveAttribute("aria-expanded", "false");
    expect(starter).toHaveAttribute("aria-expanded", "true");
    expect(within(yourTeam()).getByRole("link").textContent).toBe(
      "Quarter Back",
    );
  });

  it("says when add and drop counts couldn't be loaded", async () => {
    mockData(two());
    trending.mockReturnValue({ error: { message: "down" } });
    renderLeague();
    await pickTeam("Team One");
    expect(yourTeam()).toHaveTextContent(
      "add and drop counts couldn't be loaded",
    );
  });

  it("keeps the page's shape while loading", () => {
    mockData(two());
    rosters.mockReturnValue({ data: undefined });
    renderLeague();
    expect(screen.getByRole("status")).toHaveTextContent("Loading your team");
    expect(screen.getByText("Your team")).toBeInTheDocument();
  });

  it("says a league is down and offers to try again", async () => {
    mockData(two());
    const refetch = vi.fn();
    rosters.mockReturnValue({ error: { message: "boom" }, refetch });
    renderLeague();
    expect(screen.getByRole("alert")).toHaveTextContent(
      "Couldn't load this league from Sleeper",
    );
    expect(queryYourTeam()).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(refetch).toHaveBeenCalledOnce();
  });
});

describe("LeaguePage injury badges", () => {
  it("writes injuries beside my starters and leaves healthy ones bare", async () => {
    setup([
      team("t1", "Team One", [
        slotted("p1", "Quarter Back", "QB", "starter", { injuryStatus: "Q" }),
        slotted("p2", "Walker", "RB", "starter"),
      ]),
    ]);
    await pickTeam("Team One");
    const qb = within(yourTeam()).getByRole("button", {
      name: /Quarter Back/,
    });
    const rb = within(yourTeam()).getByRole("button", { name: /Walker/ });
    expect(qb).toHaveTextContent("Questionable");
    expect(rb).not.toHaveTextContent(/Questionable|not known/);
  });
});

describe("LeaguePage bye weeks", () => {
  it("marks a bye, and says when bye or injury couldn't be checked", async () => {
    setup([
      team("t1", "Team One", [
        slotted("b1", "Resting Rex", "WR", "starter", {
          byeThisWeek: { state: "known", value: true },
        }),
        slotted("b2", "Playing Pat", "WR", "starter", {
          byeThisWeek: { state: "known", value: false },
        }),
        slotted("b3", "Unknown Uma", "WR", "starter", {
          byeThisWeek: { state: "unknown", reason: "readFailed" },
        }),
      ]),
    ]);
    await pickTeam("Team One");
    expect(teamButton(/Rex/)).toHaveTextContent("Bye");
    expect(teamButton(/Pat/)).not.toHaveTextContent("Bye");
    expect(teamButton(/Uma/)).toHaveTextContent("Bye not known");
  });
});
