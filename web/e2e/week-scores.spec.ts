// Scores in This week: shown for the ESPN league, kept through a failed Refresh, absent for Sleeper.
import type { Locator, Page } from "@playwright/test";
import { expect, expectNoHorizontalOverflow, test } from "./support";

async function openWeek(page: Page, league: string): Promise<Locator> {
  await page.goto(`/league/${league}`);
  const around = page.getByRole("region", { name: "Around the league" });
  await around.getByRole("button", { name: "This week", exact: true }).click();
  await expect(around).toContainText("Week 9");
  return around;
}

test.describe("Scores in This week", () => {
  test.use({ viewport: { width: 360, height: 780 } });

  test("show both teams' scores and keep them when Refresh fails", async ({
    page,
  }) => {
    const around = await openWeek(page, "espn/mock-espn-1");
    await expect(around.getByText("87.46")).toBeVisible();
    await expect(around.getByText("102.10")).toBeVisible();
    await expect(around).toContainText("Week 9 · Scores from");
    await expectNoHorizontalOverflow(page);

    await page.route("**/api/leagues/espn/*/matchup**", (route) =>
      route.abort(),
    );
    const row = around.getByRole("button", { name: /M\. Reed/ });
    await row.click();
    await around.getByRole("button", { name: "Refresh" }).click();
    await expect(
      around.getByText("Couldn't refresh the scores."),
    ).toBeVisible();
    await expect(around.getByText("87.46")).toBeVisible();
    await expect(row).toHaveAttribute("aria-expanded", "true");
    await expectNoHorizontalOverflow(page);
  });

  test("leave a Sleeper league without scores or Refresh", async ({ page }) => {
    const around = await openWeek(page, "sleeper/mock-sl-1");
    await expect(around.getByText("Week 9", { exact: true })).toBeVisible();
    await expect(around.getByRole("button", { name: "Refresh" })).toHaveCount(
      0,
    );
  });
});
