import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { LeagueRows } from "./LeagueRows";

const league = {
  provider: "espn",
  leagueId: "E1",
  name: "League",
  season: 2026,
};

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
});
