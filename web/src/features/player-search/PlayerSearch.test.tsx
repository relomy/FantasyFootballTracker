import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import * as api from "@/lib/apiClient";
import { closestOrThrow, parentOrThrow } from "@/test/dom";
import {
  LEAGUES,
  owned,
  ownership,
  player,
  renderPlayers,
  roster,
  trending,
} from "./testData";

vi.mock("@/lib/apiClient");
const mocked = vi.mocked(api);

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  mocked.getLeagues.mockResolvedValue(LEAGUES);
  mocked.getTrendingPlayers.mockResolvedValue(trending([], []));
  mocked.suggestPlayers.mockResolvedValue([]);
  mocked.getOwnership.mockImplementation(async (id) => ownership(id, {}));
  mocked.getPlayer.mockImplementation(async (id) => player(id));
  // Every league has these two teams; none is owned-by-me unless a test says so.
  mocked.getRosters.mockImplementation(async (_provider, leagueId) =>
    roster(leagueId, ["t-mine", "t-other"]),
  );
});

/** In L3 the server marks the owning team "t" owned-by-me, so it is the Viewing-as team. */
function mineInL3() {
  mocked.getRosters.mockImplementation(async (_p, leagueId) =>
    roster(leagueId, ["t", "t-other"], leagueId === "L3" ? "t" : undefined),
  );
}

const remember = (...players: { playerId: string; fullName: string }[]) =>
  localStorage.setItem("fft:recentPlayers", JSON.stringify(players));

const rowOf = async (name: string) =>
  closestOrThrow(await screen.findByText(name), "li");

/** What a row says for one league, read as a screen reader would: after the league's name. */
const cell = (row: HTMLElement, league: string) =>
  parentOrThrow(within(row).getByText(`${league}:`));

const HINT = "Search any NFL player to see where you can get them.";

async function search(text: string) {
  await userEvent.type(screen.getByRole("searchbox"), text);
}

describe("Players: empty search", () => {
  it("shows only the hint when there are no recents", async () => {
    renderPlayers();
    expect(await screen.findByText(HINT)).toBeInTheDocument();
    expect(screen.queryByText("Recent")).not.toBeInTheDocument();
    expect(screen.queryByText("Worth a look")).not.toBeInTheDocument();
    expect(screen.queryByText("Being dropped")).not.toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: /clear recent/i }),
    ).not.toBeInTheDocument();
  });

  it("lists recents with a column per league, and clears them", async () => {
    remember({ playerId: "r1", fullName: "Remembered One" });
    renderPlayers();
    const row = await rowOf("Remembered One");
    await waitFor(() =>
      expect(cell(row, "Alpha League")).toHaveTextContent("Add"),
    );
    expect(screen.getByText("Recent")).toBeInTheDocument();
    expect(screen.getByText(HINT)).toBeInTheDocument();
    await userEvent.click(
      screen.getByRole("button", { name: "Clear recent players" }),
    );
    expect(screen.queryByText("Remembered One")).not.toBeInTheDocument();
  });

  it("names a recent's injury from the current catalog, not the stored copy", async () => {
    remember({ playerId: "r1", fullName: "Remembered One" });
    mocked.getPlayer.mockResolvedValue(player("r1", { injuryStatus: "D" }));
    renderPlayers();
    expect(await screen.findByText("Doubtful")).toBeInTheDocument();
  });

  it("asks for a player on the desktop side when none is chosen", async () => {
    renderPlayers();
    expect(
      await screen.findByText("Choose a player to see them here."),
    ).toBeInTheDocument();
  });
});

describe("Players: result columns", () => {
  beforeEach(() => {
    mocked.suggestPlayers.mockResolvedValue([
      player("s1", { fullName: "Jaylen Waddle", injuryStatus: "Q" }),
    ]);
  });

  it("says Add, Taken or Yours per league", async () => {
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, { L2: owned("Gridiron Gang"), L3: owned("Me FC", true) }),
    );
    mineInL3();
    renderPlayers();
    await search("jay");
    const row = await rowOf("Jaylen Waddle");
    await waitFor(() =>
      expect(cell(row, "Gamma Gang")).toHaveTextContent("Yours"),
    );
    expect(cell(row, "Alpha League")).toHaveTextContent("Add");
    expect(cell(row, "Beta Squad")).toHaveTextContent("Taken");
    expect(row).toHaveTextContent("WR SF, Questionable");
    expect(screen.getByText("1 match")).toBeInTheDocument();
  });

  it("says Taken, not Yours, in a league with no picked team", async () => {
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, { L1: owned("Somebody", true) }),
    );
    renderPlayers();
    await search("jay");
    const row = await rowOf("Jaylen Waddle");
    await waitFor(() =>
      expect(cell(row, "Alpha League")).toHaveTextContent("Taken"),
    );
  });

  it("says the waiver day, Claim without one, No slot, and dashed Unknown", async () => {
    const clears = new Date(Date.now() + 2 * 24 * 60 * 60 * 1000);
    const day = clears.toLocaleDateString("en-US", { weekday: "short" });
    mocked.suggestPlayers.mockResolvedValue([
      player("s1", { fullName: "Jaylen Waddle" }),
      player("s2", { fullName: "Jay Other" }),
    ]);
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(
        id,
        id === "s1"
          ? {
              L1: {
                leagueAvailability: {
                  state: "onWaivers",
                  waiverClearsAt: clears.toISOString(),
                },
              },
              L2: { leagueAvailability: { state: "onWaivers" } },
              L3: { leagueAvailability: { state: "noRosterSlot" } },
            }
          : {
              L1: {
                leagueAvailability: {
                  state: "unknown",
                  reason: "incompleteRoster",
                },
              },
            },
      ),
    );
    renderPlayers();
    await search("jay");
    const row = await rowOf("Jaylen Waddle");
    await waitFor(() =>
      expect(cell(row, "Alpha League")).toHaveTextContent(day),
    );
    expect(cell(row, "Beta Squad")).toHaveTextContent("Claim");
    expect(cell(row, "Gamma Gang")).toHaveTextContent("No slot");
    const unknown = cell(await rowOf("Jay Other"), "Alpha League");
    expect(unknown).toHaveTextContent("Unknown");
    expect(unknown).toHaveClass("border-dashed", "border-unchecked");
  });

  it("says Unknown when the ownership read fails", async () => {
    mocked.getOwnership.mockRejectedValue(new Error("boom"));
    renderPlayers();
    await search("jay");
    const row = await rowOf("Jaylen Waddle");
    await waitFor(() =>
      expect(cell(row, "Alpha League")).toHaveClass("border-dashed"),
    );
    expect(cell(row, "Alpha League")).toHaveTextContent("Unknown");
  });

  it("holds a placeholder while ownership loads", async () => {
    mocked.getOwnership.mockReturnValue(new Promise(() => {}));
    renderPlayers();
    await search("jay");
    const row = await rowOf("Jaylen Waddle");
    await waitFor(() =>
      expect(cell(row, "Alpha League")).toHaveTextContent("Checking"),
    );
  });

  it("never says Taken for an owned player before the rosters load", async () => {
    mocked.getRosters.mockReturnValue(new Promise(() => {}));
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, { L1: owned("Somebody") }),
    );
    renderPlayers();
    await search("jay");
    const row = await rowOf("Jaylen Waddle");
    await waitFor(() =>
      expect(cell(row, "Beta Squad")).toHaveTextContent("Add"),
    );
    expect(cell(row, "Alpha League")).toHaveTextContent("Checking");
  });

  it("says when the leagues themselves fail to load", async () => {
    mocked.getLeagues.mockRejectedValue(new Error("boom"));
    renderPlayers();
    expect(
      await screen.findByText("Couldn't load your leagues."),
    ).toBeInTheDocument();
  });

  it("remembers a result once it is opened", async () => {
    renderPlayers();
    await search("jay");
    await userEvent.click(await screen.findByText("Jaylen Waddle"));
    expect(localStorage.getItem("fft:recentPlayers")).toContain("s1");
    await userEvent.click(
      screen.getByRole("button", { name: /clear search/i }),
    );
    expect(await screen.findByText("Recent")).toBeInTheDocument();
  });
});

describe("Players: deep link", () => {
  it("remembers a player opened straight from a link", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("s9", { fullName: "Linked Larry" }),
    );
    renderPlayers("/player?playerId=s9");
    await waitFor(() =>
      expect(localStorage.getItem("fft:recentPlayers")).toContain("s9"),
    );
    // The open list updates too, not just storage (#158 moved this off setState in an effect).
    const recent = closestOrThrow(await screen.findByText("Recent"), "section");
    expect(within(recent).getByText("Linked Larry")).toBeInTheDocument();
  });
});

describe("Players: no results", () => {
  it("explains what to try", async () => {
    renderPlayers();
    await search("zzzz");
    expect(await screen.findByText(/no player matches/i)).toBeInTheDocument();
    expect(screen.getByText(/last name/i)).toBeInTheDocument();
  });

  it("says a failed search failed, never that nothing matches", async () => {
    mocked.suggestPlayers.mockRejectedValue(new Error("boom"));
    renderPlayers();
    await search("zzzz");
    expect(
      await screen.findByText("Couldn't search players."),
    ).toBeInTheDocument();
    expect(screen.queryByText(/no player matches/i)).not.toBeInTheDocument();

    mocked.suggestPlayers.mockResolvedValue([player("s1")]);
    await userEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByText("Player s1")).toBeInTheDocument();
  });
});

describe("Players: detail", () => {
  it("shows enrichment and where the player is available across your leagues", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("p1", {
        injuryStatus: "Q", // the API sends the code; the page spells it out
        byeWeek: { state: "known", value: 9 },
        age: 24,
        yearsExperience: 0,
      }),
    );
    mocked.getOwnership.mockResolvedValue(
      ownership("p1", { L2: owned("Gridiron Gang"), L3: owned("Me FC", true) }),
    );
    mineInL3();
    renderPlayers("/player?playerId=p1");
    expect(await screen.findByText("Bye week 9")).toBeInTheDocument();
    expect(screen.getAllByRole("definition")[0]).toHaveTextContent(
      "Questionable",
    );
    expect(screen.getByText("24")).toBeInTheDocument();
    expect(screen.getByText("Rookie")).toBeInTheDocument();
    expect(await screen.findByText(/available in 1 of 3/i)).toBeInTheDocument();
    expect(await screen.findByText("On your roster")).toBeInTheDocument();
    expect(screen.getByText("Gridiron Gang")).toBeInTheDocument();
  });
});

describe("Players: detail per-league status", () => {
  it("shows waivers and no roster slot, leaving no-slot leagues out of the count", async () => {
    mocked.getOwnership.mockResolvedValue(
      ownership("k1", {
        L1: { leagueAvailability: { state: "onWaivers" } },
        L2: { leagueAvailability: { state: "noRosterSlot" } },
      }),
    );
    renderPlayers("/player?playerId=k1");
    const panel = within(await detail());
    expect(await panel.findByText("No roster slot")).toBeInTheDocument();
    expect(panel.getByText("W")).toBeInTheDocument();
    expect(panel.getByText("On waivers, clear time unknown")).toHaveClass(
      "sr-only",
    );
    expect(panel.getByText("Free agent")).toBeInTheDocument();
    expect(panel.getByText(/available in 2 of 2/i)).toBeInTheDocument();
  });
});

const resultRow = () => rowOf("Jaylen Waddle");
const detail = async () =>
  closestOrThrow(await screen.findByText("In your leagues"), "section");

const columnSays = async (text: string) => {
  const row = await resultRow();
  await waitFor(() =>
    expect(cell(row, "Alpha League")).toHaveTextContent(text),
  );
};

// "Yours" names the Viewing-as team, not the entry's own ownedByMe flag.
describe("Players: 'Yours' follows Viewing as", () => {
  beforeEach(() => {
    mocked.suggestPlayers.mockResolvedValue([
      player("s1", { fullName: "Jaylen Waddle" }),
    ]);
    // Owned in L1 by t-mine, which the server also marks owned-by-me.
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, {
        L1: { ...owned("Mine FC", true), teamId: "t-mine" },
      }),
    );
    mocked.getRosters.mockImplementation(async (_p, leagueId) =>
      roster(leagueId, ["t-mine", "t-other"], "t-mine"),
    );
  });

  it("moves Yours in results and detail when Viewing as switches team", async () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-mine");
    const first = renderPlayers("/player?q=jay&playerId=s1");
    await columnSays("Yours");
    expect(
      await within(await detail()).findByText("On your roster"),
    ).toBeInTheDocument();
    first.unmount();

    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-other");
    renderPlayers("/player?q=jay&playerId=s1");
    await columnSays("Taken");
    const panel = await detail();
    expect(await within(panel).findByText("Mine FC")).toBeInTheDocument();
    expect(within(panel).queryByText("On your roster")).not.toBeInTheDocument();
  });

  it("never guesses Yours when the roster fails, even if the server marks owned-by-me", async () => {
    mocked.getRosters.mockRejectedValue(new Error("boom"));
    renderPlayers("/player?q=jay&playerId=s1");
    await columnSays("Taken");
    const panel = await detail();
    expect(await within(panel).findByText("Mine FC")).toBeInTheDocument();
    expect(within(panel).queryByText("On your roster")).not.toBeInTheDocument();
  });
});
