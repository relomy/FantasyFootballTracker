import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen } from "@testing-library/react";
import * as api from "@/lib/apiClient";
import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import { LEAGUES, ownership, player, renderPlayers } from "./testData";

vi.mock("@/lib/apiClient");
const mocked = vi.mocked(api);

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  mocked.getLeagues.mockResolvedValue(LEAGUES);
  mocked.getOwnership.mockImplementation(async (id) => ownership(id, {}));
});

describe("Player detail bye week", () => {
  it.each(["readFailed", "teamUnmatched"] as const)(
    "says it couldn't check, with the %s reason label",
    async (reason) => {
      mocked.getPlayer.mockResolvedValue(
        player("p1", {
          injuryStatus: "Q",
          byeWeek: { state: "unknown", reason },
        }),
      );
      renderPlayers("/player?playerId=p1");
      expect(
        await screen.findByText(`Couldn't check: ${BYE_REASON_LABEL[reason]}`),
      ).toBeVisible();
      expect(screen.queryByText(/^Bye \d/)).toBeNull();
      // The first field is the injury; the recents list names it too.
      expect(screen.getAllByRole("definition")[0]).toHaveTextContent(
        "Questionable",
      );
    },
  );

  it("shows Bye N for a known week", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("p1", { byeWeek: { state: "known", value: 9 } }),
    );
    renderPlayers("/player?playerId=p1");
    expect(await screen.findByText("Bye 9")).toBeInTheDocument();
  });

  it("shows nothing for a player with no bye week", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("p1", { byeWeek: { state: "known", value: null } }),
    );
    renderPlayers("/player?playerId=p1");
    await screen.findByText("Age");
    expect(screen.queryByText(/^Bye/)).toBeNull();
  });
});
