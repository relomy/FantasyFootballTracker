// Home's own-team parts: the new injuries under the date and your players on the move.
import { StrictMode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import HomePage from "./HomePage";
import {
  makeData,
  unknownIn,
  makePlayer,
  makeSection,
  makeTrendingPlayer,
} from "@/test/marketFixtures";
import type { TrendingSection } from "@/types/dtos";

type Read = { data?: unknown; isPending: boolean; isError: boolean };

const useTrendingPlayers = vi.fn<() => Read>();
const rosterRead = vi.fn<(leagueId: string) => Partial<Read>>();
vi.mock("@/queries/trending", () => ({
  useTrendingPlayers: () => useTrendingPlayers(),
}));
vi.mock("@/queries/leagues", () => ({
  useLeaguesQuery: () => ({
    data: [
      {
        provider: "sleeper",
        leagueId: "L1",
        name: "Alpha League",
        season: 2026,
      },
      { provider: "sleeper", leagueId: "L2", name: "Beta Bros", season: 2026 },
    ],
    isPending: false,
    isError: false,
  }),
}));
vi.mock("@/queries/waiverRanks", () => ({
  useWaiverRanks: () => ({ isPending: true, isError: false }),
}));
vi.mock("@/queries/roster", () => ({
  useRostersFor: (leagues: { leagueId: string }[]) =>
    leagues.map((l) => rosterRead(l.leagueId)),
}));

const read = (data: unknown): Read => ({
  data,
  isPending: false,
  isError: false,
});

const renderHome = () =>
  render(
    <MemoryRouter>
      <HomePage />
    </MemoryRouter>,
  );

const region = (name: RegExp) => screen.getByRole("region", { name });
const names = (scope: HTMLElement) =>
  within(scope)
    .queryAllByRole("button", { expanded: false })
    .map((b) => b.querySelector(".type-name")?.firstChild?.textContent)
    .filter(Boolean);
const choose = (name: string) =>
  userEvent.click(screen.getByRole("button", { name }));

beforeEach(() => {
  localStorage.clear();
  rosterRead.mockReturnValue({ data: undefined });
  useTrendingPlayers.mockReturnValue(
    read(makeData(makeSection("add", []), makeSection("drop", []))),
  );
});

afterEach(() => {
  vi.resetAllMocks();
});

const starter = (
  fullName: string,
  injuryStatus: string | null = null,
  slot = "starter",
) => ({
  playerId: fullName,
  fullName,
  position: "RB",
  nflTeam: "SF",
  injuryStatus,
  slot,
});

const rosterOf = (
  players: ReturnType<typeof starter>[],
  ownedByMe = true,
): Partial<Read> => ({
  data: {
    teams: [
      {
        team: { teamId: "t1", name: "Mine", owner: "me", ownedByMe },
        players,
      },
    ],
  },
  isPending: false,
  isError: false,
});

function teams(
  alpha: ReturnType<typeof starter>[] | Partial<Read>,
  beta: ReturnType<typeof starter>[] | Partial<Read> = [],
) {
  rosterRead.mockImplementation((id) => {
    const of = id === "L1" ? alpha : beta;
    return Array.isArray(of) ? rosterOf(of) : of;
  });
}

const open = () => renderHome().unmount;

describe("Home new injuries", () => {
  it("counts injured starters the first time, naming where they start", () => {
    teams([starter("Ann", "O"), starter("Bo", "Q", "bench")]);
    renderHome();
    expect(
      screen.getByRole("link", { name: "1 of your starters in AL is injured" }),
    ).toHaveAttribute("href", "/league");
  });

  it("names no league when the injured start in all of them", () => {
    teams([starter("Ann", "O")], [starter("Bo", "Q")]);
    renderHome();
    expect(
      screen.getByRole("link", { name: "2 of your starters are injured" }),
    ).toBeInTheDocument();
  });

  it("says a new injury until Home is opened again", () => {
    teams([starter("Ann")], [starter("Ann")]);
    open()();
    teams([starter("Ann", "O")], [starter("Ann", "O")]);
    const again = renderHome();
    expect(
      screen.getByRole("link", { name: "Ann is out AL, BB" }),
    ).toHaveAttribute("href", "/league/sleeper/L1");
    again.unmount();
    renderHome();
    expect(
      screen.getByRole("link", { name: "No new injuries in your lineups" }),
    ).toBeInTheDocument();
  });

  it("keeps the news through React's double mount", () => {
    teams([starter("Ann")]);
    open()();
    teams([starter("Ann", "Q")]);
    render(
      <StrictMode>
        <MemoryRouter>
          <HomePage />
        </MemoryRouter>
      </StrictMode>,
    );
    expect(
      screen.getByRole("link", { name: "Ann is questionable AL" }),
    ).toBeInTheDocument();
  });

  it("shows three until asked for the rest", async () => {
    const five = ["Ann", "Bo", "Cal", "Di", "Ed"];
    teams(five.map((n) => starter(n)));
    open()();
    teams(five.map((n) => starter(n, "IR")));
    renderHome();
    expect(
      screen.getAllByRole("link", { name: /injured reserve/ }),
    ).toHaveLength(3);
    const more = screen.getByRole("button", { name: "and 2 more" });
    expect(more).toHaveAttribute("aria-expanded", "false");
    await userEvent.click(more);
    const rows = screen.getAllByRole("link", { name: /injured reserve/ });
    expect(rows).toHaveLength(5);
    expect(rows[3]).toHaveFocus();
    expect(screen.queryByRole("button", { name: /more/ })).toBeNull();
  });

  it("counts a newly read league apart, and claims no news only for the rest", () => {
    teams([starter("Ann")], { isError: true });
    open()();
    teams([starter("Ann")], [starter("Bo", "Q"), starter("Cy", "O")]);
    renderHome();
    expect(
      screen.getByRole("link", {
        name: "2 of your starters in BB are injured",
      }),
    ).toBeInTheDocument();
    expect(screen.getByText("No new injuries in AL")).toBeInTheDocument();
  });

  it("names the leagues it couldn't check, and claims only the rest", () => {
    teams([starter("Ann")], [starter("Bo")]);
    open()();
    teams([starter("Ann")], { isError: true });
    renderHome();
    expect(screen.getByText("No new injuries in AL")).toBeInTheDocument();
    expect(
      screen.getByText("Couldn't check injuries in BB."),
    ).toBeInTheDocument();
  });

  it("says only that it couldn't check when nothing was read", () => {
    teams({ isError: true }, { isError: true });
    renderHome();
    expect(
      screen.getByText("Couldn't check injuries in AL and BB."),
    ).toBeInTheDocument();
    expect(screen.queryByText(/injured|new injuries/)).not.toBeInTheDocument();
  });

  it("claims nothing while checking", () => {
    teams({ isPending: true });
    renderHome();
    expect(screen.getByText("Loading your injuries…")).toBeInTheDocument();
    expect(screen.queryByText(/injured|new injuries/)).not.toBeInTheDocument();
  });

  it("treats broken storage as a first visit", () => {
    localStorage.setItem("fft:injuriesSeen", "{nope");
    teams([starter("Ann")]);
    renderHome();
    expect(
      screen.getByText("None of your starters are injured"),
    ).toBeInTheDocument();
  });

  it("asks you to pick a team when none is picked anywhere", () => {
    teams(rosterOf([starter("Ann", "O")], false), rosterOf([], false));
    renderHome();
    expect(screen.getByText(/Pick your team in/)).toHaveTextContent(
      "Pick your team in Alpha League and Beta Bros to see your new injuries",
    );
    expect(
      screen.queryByText(/injured|new injuries in/),
    ).not.toBeInTheDocument();
  });
});

const moved = (fullName: string, count: number, age?: number) =>
  makeTrendingPlayer({
    player: makePlayer({ playerId: fullName, fullName, age }),
    activityCount: count,
    ownership: [unknownIn("L1", "Alpha League"), unknownIn("L2", "Beta Bros")],
  });

const today = (
  added: ReturnType<typeof moved>[],
  dropped: ReturnType<typeof moved>[],
  drop: Partial<TrendingSection> = {},
) =>
  useTrendingPlayers.mockReturnValue(
    read(
      makeData(makeSection("add", added), makeSection("drop", dropped, drop)),
    ),
  );

const moving = () => region(/on the move/i);

describe("Home your players on the move", () => {
  it("lists drops then adds, biggest first, on one scale, with age", () => {
    teams([starter("Ann"), starter("Bo", null, "bench")], [starter("Cal")]);
    today(
      [moved("Cal", 8000), moved("Ann", 2000, 24), moved("Zed", 99000)],
      [moved("Bo", 1000), moved("Ann", 4000, 24)],
    );
    renderHome();
    expect(names(moving())).toEqual(["Ann", "Bo", "Cal", "Ann"]);
    expect(moving()).toHaveTextContent("RB SF, age 24");
    expect(
      within(moving())
        .getAllByTestId("heat")
        .map((bar) => bar.style.width),
    ).toEqual(["50%", "12.5%", "100%", "25%"]);
    expect(
      within(moving()).getByRole("button", { name: /Cal/ }),
    ).toHaveTextContent("yours in Beta Bros");
    expect(moving()).not.toHaveTextContent("None of your players");
  });

  it("follows the league filter", async () => {
    teams([starter("Ann")], [starter("Cal")]);
    today([moved("Ann", 2000), moved("Cal", 1000)], []);
    renderHome();
    await choose("Beta Bros");
    expect(names(moving())).toEqual(["Cal"]);
  });

  it("shows five of a list until asked for all", async () => {
    const six = ["Ann", "Bo", "Cal", "Di", "Ed", "Fay"];
    teams(six.map((n) => starter(n)));
    today(
      six.map((n, i) => moved(n, 9000 - i)),
      [],
    );
    renderHome();
    expect(names(moving())).toHaveLength(5);
    await userEvent.click(
      within(moving()).getByRole("button", { name: "Show all 6" }),
    );
    expect(names(moving())).toHaveLength(6);
  });

  it("says when none of yours are moving", () => {
    teams([starter("Ann")]);
    today([moved("Zed", 10)], []);
    renderHome();
    expect(moving()).toHaveTextContent(
      "None of your players are among Sleeper's 100 most added or dropped today.",
    );
  });

  it.each<[string, Partial<TrendingSection>, boolean]>([
    ["a list is stale", { isStale: true }, true],
    ["a list is partial", { isPartial: true }, true],
    ["a league has no team picked", {}, false],
  ])("only says it found none when %s", (_, drop, picked) => {
    teams([starter("Ann")], picked ? [] : rosterOf([], false));
    today([moved("Zed", 10)], [], drop);
    renderHome();
    expect(moving()).toHaveTextContent(
      "We found none of your players on the move, but couldn't check everything.",
    );
  });

  it("names a list it couldn't check and shows the other", () => {
    teams([starter("Ann")]);
    today([moved("Ann", 10)], [], { isUnavailable: true });
    renderHome();
    expect(moving()).toHaveTextContent("Couldn't check Sleeper's drops.");
    expect(names(moving())).toEqual(["Ann"]);
  });

  it("never says none when a team couldn't be read", () => {
    teams([starter("Ann")], { isError: true });
    renderHome();
    expect(moving()).toHaveTextContent("Couldn't check your team in BB.");
    expect(moving()).not.toHaveTextContent("None of your players");
  });

  it("links the leagues with no team picked", () => {
    teams([starter("Ann")], rosterOf([], false));
    renderHome();
    expect(
      within(moving()).getByRole("link", { name: "Beta Bros" }),
    ).toHaveAttribute("href", "/league/sleeper/L2");
  });

  it("leaves the section out when no team is picked anywhere", () => {
    teams(rosterOf([], false), rosterOf([], false));
    renderHome();
    expect(
      screen.queryByRole("region", { name: /on the move/i }),
    ).not.toBeInTheDocument();
    expect(screen.getAllByText(/Pick your team in/)).toHaveLength(1);
  });
});
