import {
  expect,
  expectInjuryBadge,
  expectLayout,
  expectWaiverTag,
  isPhone,
  test,
} from "./support";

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
    await expectInjuryBadge(result, "Questionable", "Q");
    await expectWaiverTag(result, "W · Thu");
    await expect(result).toContainText("Free agent");
    await expect(result).toContainText("Harbor Hawks");
    await expectLayout(page, theme);

    await page.getByRole("button", { name: "Clear search" }).click();
    await expect(search).toHaveValue("");

    await search.fill("zzzz");
    await expect(page.getByText("No players match “zzzz”")).toBeVisible();
    await page.getByRole("button", { name: "Clear search" }).last().click();
    await expect(search).toHaveValue("");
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
    const rows = page.getByRole("main").getByRole("listitem");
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
    const rows = page.getByRole("main").getByRole("listitem");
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
