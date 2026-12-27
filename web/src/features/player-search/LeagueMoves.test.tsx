import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import * as api from "@/lib/apiClient";
import { LeagueMoves } from "./LeagueMoves";
import { buildLeagueMeta } from "@/lib/leagueMeta";
import { LEAGUES } from "./testData";
import type { ActivityEntry, ActivityMove } from "@/types/dtos";

vi.mock("@/lib/apiClient");
const mocked = vi.mocked(api);

const mv = (
  kind: "add" | "drop",
  playerId: string,
  teamName: string,
  teamId = teamName,
  fromTeamId: string | null = null,
): ActivityMove => ({
  kind,
  player: {
    playerId,
    fullName: `P ${playerId}`,
    position: "WR",
    nflTeam: "SF",
  },
  teamId,
  teamName,
  fromTeamId,
});

const entry = (id: string, over: Partial<ActivityEntry>): ActivityEntry => ({
  id,
  at: "2026-11-03T15:00:00Z",
  type: "freeAgentAdd",
  status: "complete",
  moves: [],
  ...over,
});

const byLeague = (feeds: Record<string, ActivityEntry[] | Error>): void => {
  mocked.getActivity.mockImplementation(async (_p, leagueId) => {
    const feed = feeds[leagueId] ?? [];
    if (feed instanceof Error) throw feed;
    return feed;
  });
};

function renderMoves(props: Partial<Parameters<typeof LeagueMoves>[0]> = {}) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <LeagueMoves
        playerId="p1"
        leagues={LEAGUES}
        meta={buildLeagueMeta(LEAGUES)}
        timeZone="UTC"
        {...props}
      />
    </QueryClientProvider>,
  );
}

const section = () =>
  screen.findByRole("region", { name: "Moves in your leagues, last 4 weeks" });

beforeEach(() => {
  vi.resetAllMocks();
});

describe("LeagueMoves", () => {
  it.each([
    ["leaguesPending", "Loading…"],
    [
      "leaguesFailed",
      "Couldn't load your leagues, so we couldn't check for moves.",
    ],
  ])("never says there are no moves when %s", async (flag, text) => {
    renderMoves({ leagues: [], [flag]: true });
    expect(await screen.findByText(text)).toBeInTheDocument();
    expect(screen.queryByText(/No moves/)).not.toBeInTheDocument();
  });

  it("asks each configured league for four weeks of activity", async () => {
    byLeague({});
    renderMoves();
    await screen.findByText("No moves in the last 4 weeks.");
    expect(mocked.getActivity.mock.calls.map((c) => c.slice(0, 3))).toEqual([
      ["sleeper", "L1", 4],
      ["sleeper", "L2", 4],
      ["yahoo", "L3", 4],
    ]);
  });

  it("lists this player's moves across leagues, newest first, with league names", async () => {
    byLeague({
      L1: [
        entry("a", {
          at: "2026-10-30T12:00:00Z",
          type: "waiverClaim",
          bidAmount: 12,
          moves: [mv("add", "p1", "Team One")],
        }),
        entry("noise", { moves: [mv("add", "p2", "Team One")] }),
      ],
      L2: [
        entry("b", {
          at: "2026-11-05T12:00:00Z",
          type: "drop",
          moves: [mv("drop", "p1", "Team Two")],
        }),
      ],
    });
    renderMoves();
    const items = await within(await section()).findAllByRole("listitem");
    expect(items.map((li) => li.textContent)).toEqual([
      "BSBeta Squad dropped by Team Two, Nov 5",
      "ALAlpha League added by Team One, Oct 30, $12 bid",
    ]);
  });

  it("reads a trade as from one team to another", async () => {
    byLeague({
      L1: [
        entry("t", {
          type: "trade",
          moves: [
            mv("add", "p1", "Two", "t2", "t1"),
            mv("add", "p9", "One", "t1", "t2"),
          ],
        }),
      ],
    });
    renderMoves();
    expect(
      await screen.findByText(/traded from One to Two/),
    ).toBeInTheDocument();
  });

  it("says so when no league has a move for the player", async () => {
    byLeague({ L1: [entry("noise", { moves: [mv("add", "p2", "T")] })] });
    renderMoves();
    expect(
      await screen.findByText("No moves in the last 4 weeks."),
    ).toBeInTheDocument();
  });

  it("shows a failed league as unavailable while the others still render", async () => {
    byLeague({
      L1: new Error("502"),
      L2: [entry("b", { moves: [mv("add", "p1", "Team Two")] })],
    });
    renderMoves();
    expect(
      await screen.findByText("Couldn't load moves from Alpha League"),
    ).toBeInTheDocument();
    expect(screen.getByText(/added by Team Two/)).toBeInTheDocument();
    expect(
      screen.queryByText("No moves in the last 4 weeks."),
    ).not.toBeInTheDocument();
  });

  it("never reads all-failed leagues as no activity", async () => {
    byLeague({
      L1: new Error("x"),
      L2: new Error("x"),
      L3: new Error("x"),
    });
    renderMoves();
    expect(
      await screen.findByText("Couldn't load moves from Gamma Gang"),
    ).toBeInTheDocument();
    expect(
      screen.queryByText("No moves in the last 4 weeks."),
    ).not.toBeInTheDocument();
  });

  it("shows loading until the leagues answer", async () => {
    mocked.getActivity.mockReturnValue(new Promise(() => undefined));
    renderMoves();
    expect(await screen.findByText("Loading…")).toBeInTheDocument();
  });
});
