import { describe, expect, it } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { RecentActivity } from "./RecentActivity";
import { closestOrThrow } from "@/test/dom";
import type { ActivityEntry, ActivityMove, Player } from "@/types/dtos";

const player = (id: string, name: string): Player => ({
  playerId: id,
  fullName: name,
  position: "WR",
  nflTeam: "SF",
});

const move = (
  kind: "add" | "drop",
  id: string,
  name: string,
  teamId = "t1",
  teamName = "Team One",
  fromTeamId: string | null = null,
): ActivityMove => ({
  kind,
  player: player(id, name),
  teamId,
  teamName,
  fromTeamId,
});

const entry = (
  id: string,
  over: Partial<ActivityEntry> = {},
): ActivityEntry => ({
  id,
  at: "2026-11-03T15:42:00Z",
  type: "waiverClaim",
  status: "complete",
  moves: [move("add", `p-${id}`, `Added ${id}`)],
  ...over,
});

const NOW = new Date("2026-11-03T20:00:00Z");

const renderPanel = (
  entries: ActivityEntry[] | undefined,
  viewingTeamId: string | null = null,
  error: string | null = null,
) =>
  render(
    <RecentActivity
      entries={entries}
      error={error}
      viewingTeamId={viewingTeamId}
      timeZone="UTC"
      now={NOW}
    />,
  );

const panel = () => screen.getByRole("region", { name: "Recent activity" });

/** The row whose text includes `text`. */
const rowOf = (text: string) =>
  closestOrThrow(within(panel()).getByText(text), "li");

describe("RecentActivity", () => {
  it("shows a claim's time, type label, team, added and dropped players and bid", () => {
    renderPanel([
      entry("a", {
        bidAmount: 17,
        moves: [
          move("add", "p1", "Sam Added"),
          move("drop", "p2", "Dee Dropped"),
        ],
      }),
    ]);
    const row = within(panel()).getByRole("listitem");
    expect(within(row).getByText("3:42 PM")).toBeInTheDocument();
    expect(within(row).getByText("Waiver")).toBeInTheDocument();
    expect(within(row).getByText("Team One")).toBeInTheDocument();
    expect(within(row).getByText("Sam Added")).toBeInTheDocument();
    expect(within(row).getByText("Dee Dropped")).toBeInTheDocument();
    expect(within(row).getByText("$17")).toBeInTheDocument();
  });

  it("groups rows under Today, Yesterday and dated day headings, newest first", () => {
    renderPanel([
      entry("a", { at: "2026-11-03T15:42:00Z" }),
      entry("b", { at: "2026-11-03T09:00:00Z" }),
      entry("c", { at: "2026-11-02T23:30:00Z" }),
      entry("d", { at: "2026-10-27T12:00:00Z" }),
    ]);
    const headings = within(panel()).getAllByRole("heading", { level: 3 });
    expect(headings.map((h) => h.textContent)).toEqual([
      "Today",
      "Yesterday",
      "Tue Oct 27",
    ]);
    const todayRows = within(
      closestOrThrow(within(panel()).getByText("Today"), "section"),
    ).getAllByRole("listitem");
    expect(todayRows).toHaveLength(2);
    expect(todayRows[0]).toHaveTextContent("Added a");
  });

  it("decides the day in the viewer's time zone", () => {
    render(
      <RecentActivity
        entries={[entry("a", { at: "2026-11-03T03:00:00Z" })]}
        error={null}
        viewingTeamId={null}
        timeZone="America/Los_Angeles"
        now={NOW}
      />,
    );
    expect(
      within(panel()).getByRole("heading", { level: 3 }),
    ).toHaveTextContent("Yesterday");
  });

  it("labels each type", () => {
    renderPanel([
      entry("a", { type: "freeAgentAdd" }),
      entry("b", { type: "drop" }),
      entry("c", { type: "commissioner" }),
    ]);
    const labels = within(panel())
      .getAllByRole("listitem")
      .map((li) => within(li).getByTestId("activity-type").textContent);
    expect(labels).toEqual(["Free agent", "Drop", "Commissioner"]);
  });

  it("marks a pending move as Pending and leaves a complete one unmarked", () => {
    renderPanel([entry("a", { status: "pending" }), entry("b")]);
    expect(within(rowOf("Added a")).getByText("Pending")).toBeInTheDocument();
    expect(
      within(rowOf("Added b")).queryByText("Pending"),
    ).not.toBeInTheDocument();
  });

  it("marks the Viewing as team's rows (you) and no one else's", () => {
    renderPanel(
      [
        entry("a"),
        entry("b", { moves: [move("add", "p2", "Other", "t2", "Team Two")] }),
      ],
      "t1",
    );
    expect(within(rowOf("Added a")).getByText("(you)")).toBeInTheDocument();
    expect(within(rowOf("Other")).queryByText("(you)")).not.toBeInTheDocument();
  });

  it("marks no row (you) when no team is being viewed", () => {
    renderPanel([entry("a")], null);
    expect(screen.queryByText("(you)")).not.toBeInTheDocument();
  });

  it("shows a trade's incoming players and picks for each side", () => {
    renderPanel([
      entry("t", {
        type: "trade",
        moves: [
          move("add", "p1", "Gets One", "t1", "Team One", "t2"),
          move("add", "p2", "Gets Two", "t2", "Team Two", "t1"),
        ],
        picks: [{ season: 2027, round: 2, fromTeamId: "t1", toTeamId: "t2" }],
      }),
    ]);
    const row = within(panel()).getByRole("listitem");
    expect(within(row).getByText("Trade")).toBeInTheDocument();
    const sideOne = within(row).getByRole("group", { name: "Team One" });
    expect(within(sideOne).getByText("Gets One")).toBeInTheDocument();
    const sideTwo = within(row).getByRole("group", { name: "Team Two" });
    expect(within(sideTwo).getByText("Gets Two")).toBeInTheDocument();
    expect(within(sideTwo).getByText("2027 round 2 pick")).toBeInTheDocument();
    expect(within(sideOne).queryByText(/pick/)).not.toBeInTheDocument();
  });

  it("names the team that only received picks from the roster names", () => {
    render(
      <RecentActivity
        entries={[
          entry("t", {
            type: "trade",
            moves: [],
            picks: [
              { season: 2027, round: 1, fromTeamId: "t1", toTeamId: "t2" },
            ],
          }),
        ]}
        error={null}
        viewingTeamId="t2"
        teamNames={{ t2: "Team Two" }}
        timeZone="UTC"
      />,
    );
    const side = within(panel()).getByRole("group", { name: "Team Two" });
    expect(within(side).getByText("2027 round 1 pick")).toBeInTheDocument();
    expect(within(side).getByText("(you)")).toBeInTheDocument();
  });

  it("shows the latest 8 and expands to the rest with Show all", async () => {
    const many = Array.from({ length: 10 }, (_, i) => entry(`e${i}`));
    renderPanel(many);
    expect(within(panel()).getAllByRole("listitem")).toHaveLength(8);
    await userEvent.click(screen.getByRole("button", { name: "Show all 10" }));
    expect(within(panel()).getAllByRole("listitem")).toHaveLength(10);
    expect(screen.queryByRole("button", { name: /show all/i })).toBeNull();
  });

  it("offers no Show all for 8 or fewer rows", () => {
    renderPanel(Array.from({ length: 8 }, (_, i) => entry(`e${i}`)));
    expect(screen.queryByRole("button", { name: /show all/i })).toBeNull();
  });

  it("says nothing happened when the feed is empty", () => {
    renderPanel([]);
    expect(
      within(panel()).getByText("No moves in the last two weeks."),
    ).toBeInTheDocument();
  });

  it("says the feed could not be loaded, not that it is empty, on an error", () => {
    renderPanel(undefined, null, "Provider unavailable");
    expect(within(panel()).getByRole("alert")).toHaveTextContent(
      "Couldn't load recent activity: Provider unavailable",
    );
    expect(screen.queryByText(/no moves/i)).not.toBeInTheDocument();
  });

  it("says it is loading before the feed arrives", () => {
    renderPanel(undefined);
    expect(within(panel()).getByText("Loading…")).toBeInTheDocument();
  });
});
