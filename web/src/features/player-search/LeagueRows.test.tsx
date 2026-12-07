import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import type { RosterSlot } from "@/types/dtos";
import { LeagueRows } from "./LeagueRows";

const league = {
  provider: "espn",
  leagueId: "E1",
  name: "League",
  season: 2026,
};

const ownedRow = (slot?: RosterSlot) => (
  <LeagueRows
    rows={[
      {
        league,
        state: {
          provider: "espn",
          leagueId: "E1",
          state: "owned",
          team: "Synthetic FC",
          slot,
        },
      },
    ]}
    meta={{}}
    loading={false}
  />
);

describe("LeagueRows", () => {
  it("names an Unknown's reason in the row", () => {
    render(
      <LeagueRows
        rows={[
          {
            league,
            state: {
              provider: "espn",
              leagueId: "E1",
              state: "unknown",
              reason: "waiverStatusUnavailable",
            },
          },
        ]}
        meta={{}}
        loading={false}
      />,
    );
    expect(screen.getByText("Unknown · waiver status")).toBeVisible();
  });

  it.each([
    ["starter", "Starter"],
    ["bench", "Bench"],
    ["reserve", "IR"],
  ] as const)("shows %s as %s after the team name", (slot, label) => {
    render(ownedRow(slot));
    expect(screen.getByText("Synthetic FC")).toBeVisible();
    expect(screen.getByText(label)).toBeVisible();
  });

  it("shows no slot label for an unknown slot", () => {
    render(ownedRow("unknown"));
    expect(screen.queryByText(/Starter|Bench|IR/)).toBeNull();
  });
});
