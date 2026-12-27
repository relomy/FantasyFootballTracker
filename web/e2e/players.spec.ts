import {
  expect,
  expectLayout,
  expectWaiverTag,
  isPhone,
  test,
} from "./support";
import { configuredLeagues } from "../src/mock/fixtures/leagues.ts";

test.describe("Players", () => {
  test("searches, shows each league's state per result, and clears", async ({
    page,
    theme,
  }) => {
    await page.goto("/player");
    await expect(
      page.getByRole("heading", { level: 1, name: "Players" }),
    ).toBeVisible();
    await expectLayout(page, theme);

    const search = page.getByRole("searchbox", { name: "Search players" });
    await search.fill("brooks");
    const result = page
      .getByRole("list", { name: "Search results" })
      .getByRole("listitem");
    await expect(result).toHaveCount(1);
    await expect(result).toContainText("WR LAR, Questionable");
    await expect(result).toContainText("Maple Street Dynasty: Thu");
    await expect(result).toContainText("Office Gridiron: Add");
    await expect(result).toContainText("Harbor League: Taken");
    await expectLayout(page, theme);

    await page.getByRole("button", { name: "Clear search" }).click();
    await expect(search).toHaveValue("");

    await search.fill("zzzz");
    await expect(page.getByText("No player matches “zzzz”.")).toBeVisible();
    await page.getByRole("button", { name: "Clear search" }).click();
    await expect(search).toHaveValue("");
  });

  test("shows recents and the hint under an empty box", async ({
    page,
    theme,
  }) => {
    await page.goto("/player?playerId=m-202");
    await expect(
      page.getByRole("heading", { level: 2, name: "Theo Vance" }),
    ).toBeVisible();
    await page.goto("/player");
    const recent = page
      .getByRole("list", { name: "Recent players" })
      .getByRole("listitem");
    await expect(recent).toContainText("Maple Street Dynasty: Yours");
    await expect(recent).toContainText("Harbor League: Unknown");
    await expect(recent).toContainText("Office Gridiron: No slot");
    await expect(
      page.getByText("Search any NFL player to see where you can get them."),
    ).toBeVisible();
    await expectLayout(page, theme);
  });

  test("scrolls the league columns when there are more than three", async ({
    page,
    theme,
  }) => {
    // The mock configures three leagues; two more join them.
    const extra = ["Fourth Down Club", "Gridiron Guild"].map((name, i) => ({
      provider: "sleeper",
      leagueId: `extra-${i}`,
      name,
      season: 2026,
    }));
    await page.route("**/api/leagues", (route) =>
      route.fulfill({ json: [...configuredLeagues, ...extra] }),
    );
    await page.route("**/api/leagues/*/extra-*/roster", (route) =>
      route.fulfill({ json: { leagueId: "extra", teams: [] } }),
    );
    await page.setViewportSize({ width: 360, height: 800 });
    await page.goto("/player?q=brooks");
    const list = page.getByRole("list", { name: "Search results" });
    await expect(list).toContainText("Gridiron Guild: Unknown");
    await expectLayout(page, theme);

    // The names stay put while the columns, headings included, move under them.
    const name = list.getByText("Jalen Brooks");
    const heading = page.getByText("GG", { exact: true });
    const before = [await name.boundingBox(), await heading.boundingBox()];
    await heading.evaluate((el) => el.scrollIntoView({ inline: "end" }));
    await expect(heading).toBeInViewport({ ratio: 1 });
    expect((await name.boundingBox())?.x).toBe(before[0]?.x);
    expect((await heading.boundingBox())?.x).toBeLessThan(before[1]?.x ?? 0);
  });
});

test.describe("Player detail", () => {
  test("opens from a search result with injury, waiver and league rows", async ({
    page,
    theme,
  }) => {
    await page.goto("/player");
    await page
      .getByRole("searchbox", { name: "Search players" })
      .fill("brooks");
    await page
      .getByRole("list", { name: "Search results" })
      .getByRole("link", { name: /Jalen Brooks/ })
      .click();

    await expect(page).toHaveURL(/playerId=m-301/);
    await expect(
      page.getByRole("heading", { level: 2, name: "Jalen Brooks" }),
    ).toBeVisible();
    await expect(page.getByRole("definition").first()).toHaveText(
      "Questionable",
    );
    await expect(page.getByText("Available in 2 of 3")).toBeVisible();
    const rows = page
      .locator("section", { hasText: "In your leagues" })
      .last()
      .getByRole("listitem");
    const maple = rows.filter({ hasText: "Maple Street Dynasty" });
    await expectWaiverTag(maple, "W · Thu");
    await expect(rows.filter({ hasText: "Harbor League" })).toContainText(
      "Harbor Hawks",
    );
    await expect(rows.filter({ hasText: "Office Gridiron" })).toContainText(
      "Free agent",
    );
    await expectLayout(page, theme);

    // An available league links to that league.
    await maple.getByRole("link").click();
    await expect(page).toHaveURL(/\/league\/sleeper\/mock-sl-1$/);
  });

  test("names owned, unknown and no-roster-slot leagues", async ({
    page,
    theme,
  }) => {
    await page.goto("/player?playerId=m-202");

    await expect(
      page.getByRole("heading", { level: 2, name: "Theo Vance" }),
    ).toBeVisible();
    await expect(
      page.getByText("On your roster in 1 · Not available in any league"),
    ).toBeVisible();
    const rows = page
      .locator("section", { hasText: "In your leagues" })
      .last()
      .getByRole("listitem");
    await expect(
      rows.filter({ hasText: "Maple Street Dynasty" }),
    ).toContainText("On your roster");
    await expect(rows.filter({ hasText: "Harbor League" })).toContainText(
      "Unknown · incomplete roster",
    );
    await expect(rows.filter({ hasText: "Office Gridiron" })).toContainText(
      "No roster slot",
    );
    await expectLayout(page, theme);
  });

  test("goes back to search on a phone; keeps results beside it on a desktop", async ({
    page,
  }) => {
    await page.goto("/player?q=ar&playerId=m-304");
    await expect(
      page.getByRole("heading", { level: 2, name: "Darius Cole" }),
    ).toBeVisible();
    const results = page.getByRole("list", { name: "Search results" });

    if (isPhone(page)) {
      await expect(results).not.toBeVisible();
      await page.getByRole("button", { name: "Back to search" }).click();
      await expect(page).not.toHaveURL(/playerId=/);
      await expect(results).toBeVisible();
    } else {
      await results.getByRole("link", { name: /Marcus Reed/ }).click();
      await expect(
        page.getByRole("heading", { level: 2, name: "Marcus Reed" }),
      ).toBeVisible();
    }
  });
});

test.describe("Players when the search fails", () => {
  test.use({ allowApiErrors: true });

  test("says so, never that nothing matches", async ({ page, theme }) => {
    await page.route("**/api/players/suggest*", (route) =>
      route.fulfill({ status: 500, json: { title: "boom", status: 500 } }),
    );
    await page.goto("/player?q=brooks");
    await expect(page.getByText("Couldn't search players.")).toBeVisible({
      timeout: 15_000,
    });
    await expect(page.getByText(/No player matches/)).toHaveCount(0);
    await expectLayout(page, theme);
  });
});
