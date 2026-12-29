import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import {
  focusManager,
  onlineManager,
  QueryClient,
  QueryClientProvider,
} from "@tanstack/react-query";
import * as api from "@/lib/apiClient";
import { renderWithProviders } from "@/test/renderWithProviders";
import type { Matchup, MatchupScores, TeamWithPlayers } from "@/types/dtos";
import { WeekTab } from "./WeekTab";

vi.mock("@/lib/apiClient");

const mine: TeamWithPlayers = {
  team: { teamId: "t1", name: "Mine", owner: "o", ownedByMe: true },
  players: [
    {
      playerId: "a",
      fullName: "Al Fine",
      position: "WR",
      nflTeam: "SF",
      slot: "starter",
    },
  ],
};

const matchup = (scores?: MatchupScores | null): Matchup => ({
  week: 16,
  opponent: { teamId: "t2", name: "Rivals", owner: "r", ownedByMe: false },
  starters: [
    { playerId: "b", fullName: "Bo Sore", position: "WR", nflTeam: "KC" },
  ],
  scores,
});

const answer = (scores?: MatchupScores | null) =>
  vi.mocked(api.getMatchup).mockResolvedValue(matchup(scores));

const tab = (
  <WeekTab provider="espn" leagueId="L1" mine={mine} onPickTeam={vi.fn()} />
);

const show = () => renderWithProviders(tab);

const refresh = () => screen.findByRole("button", { name: "Refresh" });
const header = (team: string) =>
  screen.getByRole("heading", { name: team }).parentElement;

beforeEach(() => vi.resetAllMocks());

describe("This week's scores", () => {
  it("puts each score under its team, with when they were read", async () => {
    answer({ yours: 101.5, theirs: 88 });
    show();
    await refresh();

    expect(header("Mine")).toHaveTextContent("Mine101.50");
    expect(header("Rivals")).toHaveTextContent("Rivals88.00");
    expect(
      screen.getByText(/^Week 16 · Scores from \d{1,2}:\d\d/),
    ).toBeInTheDocument();
  });

  it("says there is no score yet rather than 0", async () => {
    answer({ yours: null, theirs: 0 });
    show();
    await refresh();

    const yours = within(header("Mine") as HTMLElement);
    expect(yours.getByText("–")).toHaveAttribute("aria-hidden", "true");
    expect(yours.getByText("No score yet")).toHaveClass("sr-only");
    expect(header("Rivals")).toHaveTextContent("0.00");
  });

  it.each([null, undefined])(
    "shows no score, time or Refresh where none are offered (%s)",
    async (scores) => {
      answer(scores);
      show();

      expect(await screen.findByText("Week 16")).toBeInTheDocument();
      expect(header("Mine")).not.toHaveTextContent("–");
      expect(screen.queryByText(/Scores from/)).toBeNull();
      expect(screen.queryByRole("button", { name: "Refresh" })).toBeNull();
    },
  );

  it("keeps the lineups and reports a failed Refresh, then recovers", async () => {
    answer({ yours: 10, theirs: 20 });
    show();
    const button = await refresh();
    vi.mocked(api.getMatchup).mockRejectedValue(new Error("down"));
    await userEvent.click(button);

    expect(
      await screen.findByText("Couldn't refresh the scores."),
    ).toBeInTheDocument();
    expect(header("Mine")).toHaveTextContent("10.00");
    expect(screen.getByRole("listitem")).toHaveTextContent("B. Sore");

    answer({ yours: 30, theirs: 20 });
    await userEvent.click(screen.getByRole("button", { name: "Try again" }));
    await vi.waitFor(() => expect(header("Mine")).toHaveTextContent("30.00"));
    expect(screen.queryByText("Couldn't refresh the scores.")).toBeNull();
  });

  it("is not read again on focus or reconnect", async () => {
    answer({ yours: 10, theirs: 20 });
    const client = new QueryClient();
    render(<QueryClientProvider client={client}>{tab}</QueryClientProvider>);
    await refresh();
    // Stale, so that only the query's own options hold it back.
    await client.invalidateQueries({ refetchType: "none" });

    focusManager.setFocused(false);
    focusManager.setFocused(true);
    onlineManager.setOnline(false);
    onlineManager.setOnline(true);
    focusManager.setFocused(undefined);

    expect(api.getMatchup).toHaveBeenCalledTimes(1);
  });
});
