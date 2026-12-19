import {
  expect,
  expectInjuryBadge,
  expectLayout,
  expectWaiverTag,
  isPhone,
  test,
} from "./support";
import { waiverRanks } from "../src/mock/fixtures/waiverRanks";
import type { WaiverRanks } from "../src/types/dtos";

test.describe("Market", () => {
  test("splits trending adds into worth a look, on the move and rostered", async ({
    page,
    theme,
  }) => {
    await page.goto("/trending");

    await expect(
      page.getByRole("heading", { level: 1, name: "Market" }),
    ).toBeVisible();
    const worth = page.getByRole("region", { name: "Worth a look" });
    await expect(worth.getByRole("heading")).toHaveText("Worth a look · 3");
    const brooks = worth
      .getByRole("listitem")
      .filter({ hasText: "Jalen Brooks" });
    await expectInjuryBadge(brooks, "Questionable", "Q");
    await expectWaiverTag(brooks, "W · Thu");
    await expect(brooks).toContainText("+18k");
    // Rostered by my team in one league: the chip says so; another team's does not.
    const cole = worth.getByRole("listitem").filter({ hasText: "Darius Cole" });
    await expect(cole.getByText("Yours: on your team")).toHaveCount(1);
    await expect(brooks.getByText("Yours: on your team")).toHaveCount(0);
    await expect(
      page.getByRole("region", { name: "On the move" }).getByRole("listitem"),
    ).toHaveText([/Theo Vance/, /Kai Mercer/]);
    await expectLayout(page, theme);

    const rostered = page.getByRole("button", {
      name: "Rostered in every league (1)",
    });
    await rostered.click();
    await expect(rostered).toHaveAttribute("aria-expanded", "true");
    await expectInjuryBadge(
      page.getByRole("region", { name: "Rostered in every league" }),
      "Out",
      "O",
    );
    await expectLayout(page, theme);
  });

  test("direction, lookback, league chips and filters change the list", async ({
    page,
    theme,
  }) => {
    await page.goto("/trending");
    const worth = page.getByRole("region", { name: "Worth a look" });

    await page.getByRole("button", { name: "7d" }).click();
    await expect(page.getByRole("button", { name: "7d" })).toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(page.getByText(/over the last 7 days/)).toBeVisible();

    await page.getByRole("textbox", { name: "Find a player" }).fill("cole");
    await expect(worth.getByRole("listitem")).toHaveText([/Darius Cole/]);
    await page.getByRole("textbox", { name: "Find a player" }).fill("");

    await page.getByRole("combobox", { name: "Position" }).click();
    await page.getByRole("option", { name: "RB" }).click();
    await expect(worth).toContainText("Nothing worth a look right now.");
    await page.getByRole("combobox", { name: "Position" }).click();
    await page.getByRole("option", { name: "All positions" }).click();

    // A league chip shows its code on a phone and its full name on a desktop.
    await page
      .getByRole("button", {
        name: isPhone(page) ? "MSD" : "Maple Street Dynasty",
      })
      .click();
    await expect(
      page.getByText("Trending up and available in Maple Street Dynasty."),
    ).toBeVisible();
    await expect(worth.getByRole("listitem")).toHaveText([
      /Jalen Brooks/,
      /Nolan Price/,
    ]);

    await page.getByRole("button", { name: "Falling" }).click();
    const onRoster = page.getByRole("region", { name: "On your roster" });
    await expectInjuryBadge(onRoster, "Injured reserve", "IR");
    await expect(onRoster.getByRole("listitem")).toHaveText([/Owen Fischer/]);
    await expectLayout(page, theme);

    await page.getByRole("button", { name: "All leagues" }).click();
    await expect(
      page.getByRole("region", { name: "Being dropped" }).getByRole("listitem"),
    ).toHaveText([/Owen Fischer/, /Dante Morrow/]);
  });

  test("Waiver ranks lists every position with its league chips", async ({
    page,
    theme,
  }) => {
    await page.goto("/trending");
    await page.getByRole("button", { name: "Waiver ranks" }).click();

    await expect(
      page.getByText(
        "Week 9 waiver ranks from FantasyPros, seen through your leagues.",
      ),
    ).toBeVisible();
    const pike = page.getByRole("list", { name: "Jonah Pike by league" });
    await expectWaiverTag(pike, "W · Thu");
    await expect(
      page.getByRole("list", { name: "Theo Vance by league" }),
    ).toContainText("Unknown");
    await expect(page.getByRole("heading", { level: 2 })).toHaveText([
      "QB",
      "RB",
      "WR",
      "TE",
      "DST",
    ]);
    await expect(page.getByRole("region", { name: "TE" })).toContainText(
      "TE waiver ranks unavailable right now",
    );
    await expect(page.getByRole("region", { name: "DST" })).toContainText(
      "Week 9 DST rankings aren't out yet",
    );
    const rb = page.getByRole("region", { name: "RB" });
    await expect(rb.getByText("Top 4 of 12")).toBeVisible();
    await rb.getByRole("button", { name: "Expert note" }).click();
    await expect(
      rb.getByText("Invented note: a mock back with a bigger role."),
    ).toBeVisible();
    await rb
      .getByRole("button", { name: "Rostered in every league (1)" })
      .click();
    await expect(
      page.getByRole("list", { name: "Marcus Reed by league" }),
    ).toHaveText(/Rostered.*Rostered.*Rostered/);
    await expect(page.getByText("not matched", { exact: true })).toBeVisible();
    await expect(
      page.getByRole("list", { name: "Remy Offbook by league" }),
    ).toHaveText(/Unknown.*Unknown.*Unknown/);
    await expect(
      page.getByRole("link", { name: "FantasyPros" }).first(),
    ).toHaveAttribute("href", /fantasypros\.com/);
    await expectLayout(page, theme);

    // The jump bar brings a position into view and stays on screen.
    const bar = page.getByRole("navigation", { name: "Position" });
    await bar.getByRole("button", { name: "DST" }).click();
    await expect(page.getByRole("region", { name: "DST" })).toBeInViewport();
    await expect(bar).toBeInViewport();

    await page.getByRole("button", { name: "Rising" }).click();
    await expect(
      page.getByRole("region", { name: "Worth a look" }),
    ).toBeVisible();
  });

  test("Waiver ranks switches to the FFBs panel and back", async ({
    page,
    theme,
  }) => {
    await page.goto("/trending");
    await page.getByRole("button", { name: "Waiver ranks" }).click();
    const panel = page.getByRole("group", { name: "Expert panel" });
    await expect(panel.getByRole("button", { name: "FPros" })).toHaveAttribute(
      "aria-pressed",
      "true",
    );

    await panel.getByRole("button", { name: "FFBs" }).click();

    await expect(
      page.getByText(
        "Week 9 waiver ranks from The Fantasy Footballers, seen through your leagues.",
      ),
    ).toBeVisible();
    const rb = page.getByRole("region", { name: "RB" });
    await expect(rb.getByRole("listitem").first()).toContainText(
      /RB1.*Theo Vance/,
    );
    await expect(rb.getByText("Remy Offbook")).toBeVisible();
    await expect(page.getByRole("link", { name: "FantasyPros" })).toHaveCount(
      0,
    );
    await expect(page.getByRole("button", { name: "Expert note" })).toHaveCount(
      0,
    );
    await expectLayout(page, theme);

    await panel.getByRole("button", { name: "FPros" }).click();
    await expect(page.getByText("Jonah Pike").first()).toBeVisible();
  });

  // The mock answers "ready"; these two answers are swapped in at the network.
  test("Waiver ranks marks stale ranks and says when none are out", async ({
    page,
    theme,
  }) => {
    const stale = structuredClone(waiverRanks);
    stale.isStale = true;
    for (const r of stale.positions)
      if (r.state === "ready") r.isStale = r.position === "RB";
    let answer: WaiverRanks = stale;
    await page.route("**/api/waiver-ranks?*", (route) =>
      route.fulfill({ json: answer }),
    );
    await page.goto("/trending");
    await page.getByRole("button", { name: "Waiver ranks" }).click();

    await expect(
      page.getByText(/^The latest refresh failed for RB\./),
    ).toBeVisible();
    await expect(
      page.getByText("Stale: the latest RB refresh failed."),
    ).toBeVisible();
    await expectLayout(page, theme);

    answer = { panel: "fantasyPros", state: "notPublished", week: 9 };
    await page.reload();
    await page.getByRole("button", { name: "Waiver ranks" }).click();
    await expect(
      page.getByText("Week 9 rankings aren't out yet"),
    ).toBeVisible();
    await expectLayout(page, theme);
  });
});
