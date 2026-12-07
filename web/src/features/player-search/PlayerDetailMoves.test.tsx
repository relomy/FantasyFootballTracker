import { beforeEach, expect, it, vi } from "vitest";
import { screen } from "@testing-library/react";
import * as api from "@/lib/apiClient";
import { LEAGUES, ownership, player, renderPlayers } from "./testData";

vi.mock("@/lib/apiClient");
const mocked = vi.mocked(api);

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  mocked.getLeagues.mockResolvedValue(LEAGUES);
  mocked.getPlayer.mockImplementation(async (id) => player(id));
  mocked.getOwnership.mockImplementation(async (id) => ownership(id, {}));
  mocked.getRosters.mockResolvedValue({ leagueId: "L1", teams: [] });
});

it("the player detail lists the player's recent moves", async () => {
  mocked.getActivity.mockImplementation(async (_p, leagueId) =>
    leagueId === "L2"
      ? [
          {
            id: "a",
            at: "2026-11-03T15:00:00Z",
            type: "freeAgentAdd",
            status: "complete",
            moves: [
              {
                kind: "add",
                player: player("p1"),
                teamId: "t",
                teamName: "Synthetic FC",
              },
            ],
          },
        ]
      : [],
  );
  renderPlayers("/player?playerId=p1");
  expect(
    await screen.findByText(/Beta Squad · Added by Synthetic FC/),
  ).toBeInTheDocument();
});
