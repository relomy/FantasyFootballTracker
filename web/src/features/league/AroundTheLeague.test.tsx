import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes, useNavigate } from "react-router-dom";
import * as api from "@/lib/apiClient";
import LeaguePage from "@/pages/LeaguePage";
import { closestOrThrow } from "@/test/dom";
import { renderWithProviders } from "@/test/renderWithProviders";
import type {
  ActivityEntry,
  RosterPlayer,
  TeamWithPlayers,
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

const team = (
  teamId: string,
  name: string,
  wins: number,
  players: RosterPlayer[],
): TeamWithPlayers => ({
  team: {
    teamId,
    name,
    owner: "o",
    ownedByMe: teamId === "t1",
    wins,
    losses: 14 - wins,
    pointsFor: wins * 100,
  },
  players,
});

const teams = () => [
  team("t1", "Mine", 5, [
    player("a", "Al Fine", { injuryStatus: { state: "known", value: "IR" } }),
  ]),
  team("t2", "Rivals", 8, [
    player("b", "Bo Sore", { injuryStatus: { state: "known", value: "Q" } }),
    player("c", "Cy Spare", { slot: "bench" }),
  ]),
];

/** The browser's Back button. */
function Back() {
  const navigate = useNavigate();
  return <button onClick={() => void navigate(-1)}>Browser back</button>;
}

function show(route = "/league/sleeper/L1") {
  return renderWithProviders(
    <Routes>
      <Route
        path="league/:provider/:leagueId"
        element={
          <>
            <LeaguePage />
            <Back />
          </>
        }
      />
    </Routes>,
    route,
  );
}

const region = (name: string) => screen.findByRole("region", { name });
const around = () => region("Around the league");
const openTab = async (name: string) =>
  userEvent.click(
    within(await around()).getByRole("button", { name, pressed: false }),
  );
const standing = async (name: RegExp) =>
  within(await around()).findByRole("button", { name });
const click = (name: string) =>
  userEvent.click(screen.getByRole("button", { name }));

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  window.scrollTo = vi.fn();
  vi.mocked(api.getLeagues).mockResolvedValue([]);
  vi.mocked(api.getLeague).mockResolvedValue({
    leagueId: "L1",
    name: "Alpha League",
    season: 2025,
    platform: "sleeper",
    sport: "nfl",
  });
  vi.mocked(api.getRosters).mockResolvedValue({
    leagueId: "L1",
    teams: teams(),
  });
  vi.mocked(api.getActivity).mockResolvedValue([]);
  vi.mocked(api.getTrendingPlayers).mockRejectedValue(new Error("down"));
  vi.mocked(api.getMatchup).mockResolvedValue({
    week: 16,
    opponent: team("t2", "Rivals", 8, []).team,
    starters: [{ ...player("b", "Bo Sore"), injuryStatus: null }],
  });
});

describe("viewing another team", () => {
  it("shows it worded for them, and Back returns to yours", async () => {
    show();
    await userEvent.click(await standing(/Rivals/));

    const bar = screen.getByText("Viewing", { exact: false });
    expect(bar).toHaveTextContent("Viewing Rivals, 8–6");
    expect(closestOrThrow(bar, "div")).toHaveFocus();
    const lineup = await region("Injuries in their lineup");
    expect(lineup).toHaveTextContent("Healthy on their bench: Spare");
    expect(await region("Their team")).not.toHaveTextContent("Not your team?");
    expect(
      screen.queryByRole("region", { name: "Others are dropping" }),
    ).toBeNull();
    expect(localStorage.getItem("fft-viewing-as:sleeper:L1")).toBeNull();

    await click("Browser back");
    expect(await region("Your team")).toHaveTextContent("Al Fine");
  });

  it("goes back to yours from the bar or your own row", async () => {
    show();
    await userEvent.click(await standing(/Rivals/));
    await click("Your team");
    expect(await region("Your team")).toBeInTheDocument();

    await userEvent.click(await standing(/Rivals/));
    await userEvent.click(await standing(/Mine/));
    expect(await region("Your team")).toBeInTheDocument();
  });

  it("shows your team for a team the URL names that isn't there", async () => {
    show("/league/sleeper/L1?team=gone");
    expect(await region("Your team")).toHaveTextContent("Al Fine");
    expect(screen.queryByText("Viewing", { exact: false })).toBeNull();
  });

  it.each([
    [{ byeThisWeek: { state: "known", value: true } }, "Byes in their lineup"],
    [{}, "No injuries in their lineup"],
    [
      { injuryStatus: { state: "unknown", reason: "readFailed" } },
      "Couldn't check all of their lineup",
    ],
    [
      {
        injuryStatus: { state: "known", value: "O" },
        byeThisWeek: { state: "known", value: true },
      },
      "Injuries and byes in their lineup",
    ],
  ] as const)("titles their lineup for %j", async (extra, title) => {
    vi.mocked(api.getRosters).mockResolvedValue({
      leagueId: "L1",
      teams: [
        team("t1", "Mine", 5, []),
        team("t2", "Rivals", 8, [player("b", "Bo", extra)]),
      ],
    });
    show("/league/sleeper/L1?team=t2");
    expect(await region(title)).toBeInTheDocument();
  });
});

describe("this week", () => {
  it("sets your starters beside the opponent's, with the week", async () => {
    show();
    await openTab("This week");
    const section = await around();
    expect(await within(section).findByText("Week 16")).toBeInTheDocument();
    const row = within(section).getByRole("listitem");
    expect(row).toHaveTextContent("A. FineIR WRB. Sore");
  });

  it("keeps showing your matchup while viewing another team", async () => {
    show("/league/sleeper/L1?team=t2");
    await openTab("This week");
    await within(await around()).findByText("Week 16");
    expect(api.getMatchup).toHaveBeenCalledWith(
      "sleeper",
      "L1",
      "t1",
      expect.anything(),
    );
  });

  it("says there is no opponent", async () => {
    vi.mocked(api.getMatchup).mockResolvedValue({
      week: null,
      opponent: null,
      starters: [],
    });
    show();
    await openTab("This week");
    expect(await around()).toHaveTextContent("No opponent this week.");
  });

  it("says the read failed and tries again", async () => {
    vi.mocked(api.getMatchup).mockRejectedValue(new Error("boom"));
    show();
    await openTab("This week");
    const section = await around();
    await within(section).findByText("Couldn't load this week's opponent.");
    await userEvent.click(
      within(section).getByRole("button", { name: "Try again" }),
    );
    expect(api.getMatchup).toHaveBeenCalledTimes(2);
  });

  it("asks you to pick a team and takes you to the list", async () => {
    vi.mocked(api.getRosters).mockResolvedValue({
      leagueId: "L1",
      teams: [team("t2", "Rivals", 8, []), team("t3", "Others", 3, [])],
    });
    show();
    await openTab("This week");
    await click("Pick your team");
    expect(
      screen.getByRole("heading", { name: "Which team is yours?" }),
    ).toHaveFocus();
  });
});

const moved = (
  id: string,
  extra: Partial<ActivityEntry> = {},
): ActivityEntry => ({
  id,
  at: "2026-11-03T15:00:00Z",
  type: "waiverClaim",
  status: "complete",
  moves: [
    {
      kind: "add",
      teamId: "t1",
      teamName: "Mine",
      player: { ...player(id, id), injuryStatus: null },
    },
  ],
  ...extra,
});

const moves = async (entries: ActivityEntry[]) => {
  vi.mocked(api.getActivity).mockResolvedValue(entries);
  show();
  await openTab("Moves");
  return around();
};

describe("moves", () => {
  it("shows adds, drops, bids, pending and commissioner moves", async () => {
    const section = await moves([
      moved("Ann", { bidAmount: 0, status: "pending" }),
      moved("Ben", { type: "commissioner" }),
    ]);
    const [claim, fix] = await within(section).findAllByRole("listitem");
    expect(claim).toHaveTextContent("Mine (you)Pending$0 bid+ AnnNo drop");
    expect(fix).toHaveTextContent("Mine (you)Commissioner+ BenNo drop");
  });

  it("shows a trade as what each team got, picks included", async () => {
    const section = await moves([
      moved("Cal", {
        type: "trade",
        picks: [{ season: 2027, round: 2, fromTeamId: "t1", toTeamId: "t2" }],
      }),
    ]);
    expect(await within(section).findByText("Trade")).toBeInTheDocument();
    expect(
      within(section).getByRole("group", { name: "Rivals got" }),
    ).toHaveTextContent("2027 round 2 pick");
    expect(
      within(section).getByRole("group", { name: "Mine got" }),
    ).toHaveTextContent("Cal");
  });

  it("shows 8 until asked for the rest", async () => {
    const section = await moves(
      Array.from({ length: 10 }, (_, i) => moved(`p${i}`)),
    );
    expect(await within(section).findAllByRole("listitem")).toHaveLength(8);
    await userEvent.click(
      within(section).getByRole("button", { name: "Show all 10" }),
    );
    expect(within(section).getAllByRole("listitem")).toHaveLength(10);
  });

  it("says there were none", async () => {
    expect(await moves([])).toHaveTextContent(
      "No moves in the last two weeks.",
    );
  });

  it("says a failed read, not that there were none", async () => {
    vi.mocked(api.getActivity).mockRejectedValue(new Error("boom"));
    show();
    await openTab("Moves");
    const section = await around();
    await within(section).findByText("Couldn't load recent moves.");
    expect(section).not.toHaveTextContent("No moves");
  });
});
